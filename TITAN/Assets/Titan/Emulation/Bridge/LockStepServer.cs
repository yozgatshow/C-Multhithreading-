using System;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Titan.Core;
using Titan.Simulation.Sensors;

namespace Titan.Emulation.Bridge
{
    /// <summary>
    /// TITAN's end of the lock-step connection. It listens on the loopback interface only, on a port chosen by the system,
    /// and accepts exactly one client that knows the one-time token.
    /// </summary>
    public sealed class LockStepServer : IDisposable
    {
        private const int AnswerTimeoutMilliseconds = 5000;
        private const int HelloTimeoutMilliseconds = 2000;

        private readonly TcpListener _listener;
        private readonly byte[] _output = new byte[BridgeProtocol.MaxFrame];
        private readonly byte[] _input = new byte[BridgeProtocol.MaxFrame];
        private readonly uint _stepMicroseconds;
        private Socket _client;
        private uint _sequence;

        public LockStepServer(double stepSeconds)
        {
            double microseconds = Guard.Positive(stepSeconds, nameof(stepSeconds)) * 1e6;
            _stepMicroseconds = (uint)Math.Round(microseconds);
            if (_stepMicroseconds == 0 || Math.Abs(microseconds - _stepMicroseconds) > 1e-6)
            {
                throw new ArgumentOutOfRangeException(nameof(stepSeconds), stepSeconds, "The step must be a whole number of microseconds.");
            }

            Token = CreateToken();
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start(1);
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        }

        public int Port { get; }

        /// <summary>One-time password for the emulator. Handed over in its environment, which other users cannot read.</summary>
        public string Token { get; }

        /// <summary>Waits for the emulator. Clients that do not present the token are turned away.</summary>
        public Task AcceptAsync(TimeSpan timeout, CancellationToken cancellation) =>
            Task.Run(() => Accept(timeout, cancellation), cancellation);

        /// <summary>Restarts the microcontroller. Returns when its reset is complete.</summary>
        public void Reset()
        {
            Send(BridgeProtocol.Reset, BridgeProtocol.HeaderSize);
            Receive(BridgeProtocol.ResetDone);
        }

        /// <summary>
        /// Lets the microcontroller run for one step with the given signals and waits until it is done.
        /// </summary>
        public void Exchange(in JointSignals signals, byte[] uartData, int uartCount, EmulatedStep result)
        {
            _sequence++;
            var writer = new LittleEndianWriter(_output, BridgeProtocol.HeaderSize);
            writer.Write(_sequence);
            writer.Write(signals.ShaftAngle);
            writer.Write(signals.ShaftVelocity);
            writer.Write((float)signals.CurrentSenseVolts);
            writer.Write((float)signals.BusSenseVolts);
            writer.Write((float)signals.TemperatureSenseVolts);
            writer.Write((ushort)uartCount);
            for (int i = 0; i < uartCount; i++)
            {
                writer.Write(uartData[i]);
            }

            Send(BridgeProtocol.Step, writer.Position);

            LittleEndianReader reader = Receive(BridgeProtocol.StepDone);
            if (reader.ReadUInt32() != _sequence)
            {
                throw new EmulationException("The emulator answered out of order.");
            }

            result.VirtualMicroseconds = (long)reader.ReadUInt64();
            result.Duty = reader.ReadSingle();
            byte bridge = reader.ReadByte();
            result.BridgeEnabled = (bridge & BridgeProtocol.BridgeEnabledFlag) != 0;
            result.BoardFault = (bridge & BridgeProtocol.BoardFaultFlag) != 0;
            result.Leds = reader.ReadByte();
            result.ExecutedInstructions = (long)reader.ReadUInt64();
            result.UartCount = reader.ReadUInt16();
            Buffer.BlockCopy(_input, reader.Position, result.UartData, 0, result.UartCount);
        }

        /// <summary>Closing the connection makes the emulator process exit.</summary>
        public void Dispose()
        {
            _listener.Stop();
            _client?.Dispose();
        }

        private static string CreateToken()
        {
            var bytes = new byte[16];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create())
            {
                random.GetBytes(bytes);
            }

            return BitConverter.ToString(bytes).Replace("-", string.Empty);
        }

        private void Accept(TimeSpan timeout, CancellationToken cancellation)
        {
            const int PollMilliseconds = 50;
            DateTime deadline = DateTime.UtcNow + timeout;
            while (!cancellation.IsCancellationRequested)
            {
                if (DateTime.UtcNow > deadline)
                {
                    throw new EmulationException($"Renode did not connect within {timeout.TotalSeconds:0} s.");
                }

                if (!_listener.Pending())
                {
                    cancellation.WaitHandle.WaitOne(PollMilliseconds);
                    continue;
                }

                Socket candidate = _listener.AcceptSocket();
                candidate.NoDelay = true;
                candidate.ReceiveTimeout = HelloTimeoutMilliseconds;
                candidate.SendTimeout = AnswerTimeoutMilliseconds;
                _client = candidate;
                if (IsEmulator())
                {
                    _listener.Stop();
                    candidate.ReceiveTimeout = AnswerTimeoutMilliseconds;
                    var writer = new LittleEndianWriter(_output, BridgeProtocol.HeaderSize);
                    writer.Write(_stepMicroseconds);
                    Send(BridgeProtocol.Welcome, writer.Position);
                    return;
                }

                _client = null;
                candidate.Dispose();
            }

            cancellation.ThrowIfCancellationRequested();
        }

        private bool IsEmulator()
        {
            try
            {
                LittleEndianReader reader = Receive(BridgeProtocol.Hello);
                if (reader.ReadUInt32() != BridgeProtocol.Magic)
                {
                    return false;
                }

                int version = reader.ReadUInt16();
                var token = new byte[reader.ReadByte()];
                Buffer.BlockCopy(_input, reader.Position, token, 0, token.Length);
                return version == BridgeProtocol.Version
                    && CryptographicOperations.FixedTimeEquals(token, Encoding.ASCII.GetBytes(Token));
            }
            catch (EmulationException)
            {
                return false;
            }
        }

        private void Send(byte type, int length)
        {
            var header = new LittleEndianWriter(_output, 0);
            header.Write((uint)(length - sizeof(uint)));
            header.Write(type);
            try
            {
                // The socket is blocking, so Send returns only after the whole frame is queued.
                Connected().Send(_output, 0, length, SocketFlags.None);
            }
            catch (SocketException exception)
            {
                throw Lost(exception);
            }
        }

        private LittleEndianReader Receive(byte expectedType)
        {
            ReceiveExactly(sizeof(uint));
            uint length = new LittleEndianReader(_input, 0).ReadUInt32();
            if (length < 1 || length > BridgeProtocol.MaxFrame)
            {
                throw new EmulationException("The emulator sent a frame of an impossible size.");
            }

            ReceiveExactly((int)length);
            var reader = new LittleEndianReader(_input, 0);
            byte type = reader.ReadByte();
            if (type != expectedType)
            {
                throw new EmulationException($"The emulator sent message 0x{type:X2} instead of 0x{expectedType:X2}.");
            }

            return reader;
        }

        private void ReceiveExactly(int count)
        {
            try
            {
                Socket client = Connected();
                int received = 0;
                while (received < count)
                {
                    int chunk = client.Receive(_input, received, count - received, SocketFlags.None);
                    if (chunk == 0)
                    {
                        throw new EmulationException("Renode closed the connection.");
                    }

                    received += chunk;
                }
            }
            catch (SocketException exception)
            {
                throw Lost(exception);
            }
        }

        private Socket Connected() => _client ?? throw new EmulationException("The emulator is not connected.");

        private static EmulationException Lost(SocketException exception) =>
            new EmulationException(
                exception.SocketErrorCode == SocketError.TimedOut ? "Renode stopped answering." : "The connection to Renode broke.",
                exception);
    }
}
