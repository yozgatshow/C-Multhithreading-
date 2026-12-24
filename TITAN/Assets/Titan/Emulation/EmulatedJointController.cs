using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Titan.Emulation.Bridge;
using Titan.Emulation.Renode;
using Titan.Emulation.Serial;
using Titan.Simulation.Control;
using Titan.Simulation.Electrical;
using Titan.Simulation.Sensors;

namespace Titan.Emulation
{
    /// <summary>
    /// The joint controller as compiled ARM code on an emulated STM32F429ZI. It has the same interface as the C# controller,
    /// but every command travels as a serial frame and every measurement through an emulated peripheral.
    /// </summary>
    public sealed class EmulatedJointController : IJointController, IDisposable
    {
        public const string ScriptName = "titan_joint.resc";

        /// <summary>The firmware stops the motor after 0.5 s without a valid frame.</summary>
        private const double KeepAliveInterval = 0.1;

        /// <summary>Simulated time within which the firmware has to boot or to answer a command.</summary>
        private const double AnswerTimeout = 0.25;

        private const int LineCapacity = 1024;

        private readonly LockStepServer _server;
        private readonly RenodeProcess _process;
        private readonly EmulatedStep _step = new EmulatedStep();
        private readonly SerialLine _toMcu = new SerialLine(McuProtocol.BaudRate, LineCapacity);
        private readonly SerialLine _fromMcu = new SerialLine(McuProtocol.BaudRate, LineCapacity);
        private readonly SerialFrameParser _parser = new SerialFrameParser();
        private readonly byte[] _frame = new byte[McuProtocol.MaxFrame];
        private readonly byte[] _received = new byte[LineCapacity];
        private readonly byte[] _sent = new byte[LineCapacity];

        private McuTelemetry _telemetry;
        private int _unacknowledged;
        private double _sinceProgress;
        private double _sinceKeepAlive;

        private EmulatedJointController(LockStepServer server, RenodeProcess process)
        {
            _server = server;
            _process = process;
        }

        /// <summary>Null until the firmware has booted and introduced itself.</summary>
        public McuIdentity Identity { get; private set; }

        /// <summary>Last telemetry frame, up to 14 ms old: it is sent every 10 ms and takes 4 ms on the line.</summary>
        public ref readonly McuTelemetry Telemetry => ref _telemetry;

        /// <summary>Raw result of the last step.</summary>
        public EmulatedStep LastStep => _step;

        /// <summary>Last lines of Renode's log.</summary>
        public string EmulatorLog => _process.RecentOutput;

        public JointControllerStatus Status => new JointControllerStatus
        {
            Flags = _telemetry.Status,
            Faults = _telemetry.Faults,
            EstimatedAngle = _telemetry.Angle,
            EstimatedVelocity = _telemetry.Speed,
            CurrentReference = _telemetry.CurrentReference,
            MeasuredCurrent = _telemetry.Current,
        };

        /// <summary>
        /// Starts Renode and waits until it has connected. Takes a few seconds; the caller's thread is not blocked.
        /// </summary>
        /// <param name="emulationFolder">Folder with the Renode script, the peripheral models and the firmware image.</param>
        /// <param name="stepSeconds">Length of one simulation step.</param>
        public static async Task<EmulatedJointController> StartAsync(
            RenodeInstallation installation, string emulationFolder, double stepSeconds, CancellationToken cancellation = default)
        {
            var startTimeout = TimeSpan.FromSeconds(60);
            string script = Path.Combine(emulationFolder, ScriptName);
            if (!File.Exists(script))
            {
                throw new EmulationException($"\"{script}\" is missing.");
            }

            var server = new LockStepServer(stepSeconds);
            RenodeProcess process = null;
            try
            {
                process = RenodeProcess.Start(installation, script, server.Port, server.Token);
                await AcceptOrExitAsync(server, process, startTimeout, cancellation).ConfigureAwait(false);
                return new EmulatedJointController(server, process);
            }
            catch
            {
                server.Dispose();
                process?.Dispose();
                throw;
            }
        }

        public void Reset()
        {
            _server.Reset();
            _toMcu.Clear();
            _fromMcu.Clear();
            _parser.Reset();
            _telemetry = default;
            _unacknowledged = 0;
            _sinceProgress = 0.0;
            _sinceKeepAlive = 0.0;
            Identity = null;
        }

        public void Configure(JointControllerConfig config) => SendCommand(McuProtocol.WriteConfigure(_frame, config));

        public void SetTarget(in JointTarget target) => SendCommand(McuProtocol.WriteSetTarget(_frame, target));

        public void SetEnabled(bool enabled) => SendCommand(McuProtocol.WriteSetEnabled(_frame, enabled));

        public void ClearFaults() => SendCommand(McuProtocol.WriteClearFaults(_frame));

        public BridgeDrive Step(in JointSignals signals, double deltaTime)
        {
            // Commands wait on the host until the firmware has booted; before that nobody listens to the UART.
            int count = Identity != null ? _toMcu.Transfer(deltaTime, _sent, 0) : 0;
            _server.Exchange(signals, _sent, count, _step);
            if (_step.BoardFault)
            {
                throw new EmulationException("The firmware switched the bridge on with a wrong board setup:\n" + _process.RecentOutput);
            }

            _fromMcu.Enqueue(_step.UartData, 0, _step.UartCount);
            count = _fromMcu.Transfer(deltaTime, _received, 0);
            for (int i = 0; i < count; i++)
            {
                if (_parser.Push(_received[i]))
                {
                    HandleFrame();
                }
            }

            KeepAlive(deltaTime);
            CheckProgress(deltaTime);
            return new BridgeDrive(_step.BridgeEnabled, _step.Duty);
        }

        /// <summary>Closes the connection, which ends the Renode process.</summary>
        public void Dispose()
        {
            _server.Dispose();
            _process.Dispose();
        }

        private static async Task AcceptOrExitAsync(
            LockStepServer server, RenodeProcess process, TimeSpan timeout, CancellationToken cancellation)
        {
            const int PollMilliseconds = 100;
            using (var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            {
                Task accept = server.AcceptAsync(timeout, stop.Token);
                while (!accept.IsCompleted)
                {
                    if (process.HasExited)
                    {
                        stop.Cancel();
                        throw new EmulationException("Renode exited during start-up:\n" + process.RecentOutput);
                    }

                    await Task.WhenAny(accept, Task.Delay(PollMilliseconds, CancellationToken.None)).ConfigureAwait(false);
                }

                try
                {
                    await accept.ConfigureAwait(false);
                }
                catch (EmulationException exception)
                {
                    throw new EmulationException(exception.Message + "\n" + process.RecentOutput, exception);
                }
            }
        }

        private void SendCommand(int length)
        {
            _toMcu.Enqueue(_frame, 0, length);
            _unacknowledged++;
        }

        private void HandleFrame()
        {
            switch (_parser.Type)
            {
                case McuFrameType.Hello when Identity == null && McuProtocol.TryReadHello(_parser.Payload, _parser.Length, out McuIdentity identity):
                    if (identity.ProtocolVersion != McuProtocol.Version)
                    {
                        throw new EmulationException(
                            $"The firmware speaks protocol {identity.ProtocolVersion}, TITAN speaks {McuProtocol.Version}. Rebuild the firmware.");
                    }

                    Identity = identity;
                    _sinceProgress = 0.0;
                    break;

                case McuFrameType.Telemetry:
                    if (McuProtocol.TryReadTelemetry(_parser.Payload, _parser.Length, out McuTelemetry telemetry))
                    {
                        _telemetry = telemetry;
                    }

                    break;

                case McuFrameType.Acknowledge when _parser.Length == 2:
                    var result = (McuCommandResult)_parser.Payload[1];
                    if (result != McuCommandResult.Ok)
                    {
                        throw new EmulationException($"The firmware rejected {(McuFrameType)_parser.Payload[0]}: {result}.");
                    }

                    _unacknowledged--;
                    _sinceProgress = 0.0;
                    break;
            }
        }

        private void KeepAlive(double deltaTime)
        {
            _sinceKeepAlive += deltaTime;
            if (Identity != null && _sinceKeepAlive >= KeepAliveInterval)
            {
                _sinceKeepAlive = 0.0;
                _toMcu.Enqueue(_frame, 0, McuProtocol.WritePing(_frame));
            }
        }

        private void CheckProgress(double deltaTime)
        {
            if (Identity != null && _unacknowledged == 0)
            {
                _sinceProgress = 0.0;
                return;
            }

            _sinceProgress += deltaTime;
            if (_sinceProgress > AnswerTimeout)
            {
                throw new EmulationException(
                    (Identity == null ? "The firmware does not boot:\n" : "The firmware does not answer commands:\n") + _process.RecentOutput);
            }
        }
    }
}
