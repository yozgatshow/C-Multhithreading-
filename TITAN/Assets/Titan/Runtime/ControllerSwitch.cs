using System;
using System.IO;
using System.Threading;
using Titan.Emulation;
using Titan.Emulation.Renode;
using Titan.Simulation.Control;
using Titan.Simulation.Session;
using UnityEngine;

namespace Titan.Runtime
{
    internal enum ControllerState
    {
        /// <summary>The controller runs as a C# model in this process.</summary>
        Local,

        /// <summary>Renode is starting; the C# model still drives the joint.</summary>
        Starting,

        /// <summary>The firmware runs on the emulated STM32F429ZI.</summary>
        Emulated,

        RenodeMissing,
        Failed,
    }

    /// <summary>
    /// Chooses who drives the joint: the C# model or the firmware on the emulated microcontroller. Whatever goes wrong with the emulator,
    /// the C# model takes over and the experiment stays usable.
    /// </summary>
    internal sealed class ControllerSwitch : IDisposable
    {
        private readonly WorkbenchSession _session;
        private readonly IJointController _local;
        private EmulatedJointController _emulated;
        private CancellationTokenSource _start;

        /// <param name="local">The controller the session already uses.</param>
        public ControllerSwitch(WorkbenchSession session, IJointController local)
        {
            _session = session;
            _local = local;
        }

        public ControllerState State { get; private set; }

        /// <summary>Why the emulator stopped.</summary>
        public string Error { get; private set; }

        /// <summary>How the firmware introduced itself, or null as long as it has not booted.</summary>
        public string FirmwareName => _emulated?.Identity?.Name;

        /// <summary>The lamps on the board: LD1 bridge on, LD2 at target, LD3 stalled or faulty. One bit each, LD1 lowest.</summary>
        public int GetLeds(in TelemetrySample sample)
        {
            if (_emulated != null)
            {
                return _emulated.LastStep.Leds;
            }

            bool atTarget = (sample.Status & JointStatusFlags.AtTarget) != 0;
            bool isInTrouble = (sample.Status & JointStatusFlags.Stalled) != 0 || sample.Faults != JointFaults.None;
            return (sample.BridgeEnabled ? 1 : 0) | (atTarget ? 2 : 0) | (isInTrouble ? 4 : 0);
        }

        public void UseLocal() => ReplaceEmulator(ControllerState.Local);

        /// <summary>Starts Renode in the background, which takes a few seconds, and hands the joint over once it is ready.</summary>
        public async void UseEmulated()
        {
            if (State == ControllerState.Starting || State == ControllerState.Emulated)
            {
                return;
            }

            var start = new CancellationTokenSource();
            try
            {
                RenodeInstallation installation = RenodeInstallation.Find();
                if (installation == null)
                {
                    State = ControllerState.RenodeMissing;
                    return;
                }

                State = ControllerState.Starting;
                _start = start;
                EmulatedJointController controller = await EmulatedJointController.StartAsync(
                    installation,
                    Path.Combine(Application.streamingAssetsPath, "TitanEmulation"),
                    JointSimulation.DefaultTimeStep,
                    start.Token);
                if (start.IsCancellationRequested)
                {
                    controller.Dispose();
                    return;
                }

                _start = null;
                _emulated = controller;
                _session.UseController(controller);
                State = ControllerState.Emulated;
            }
            catch (Exception) when (start.IsCancellationRequested)
            {
                // The player went back to the C# model or left the scene.
            }
            catch (Exception exception)
            {
                Fail(exception);
            }
        }

        /// <summary>Hands the joint back to the C# model after an error.</summary>
        public void Fail(Exception exception)
        {
            Debug.LogException(exception);
            Error = exception.Message;
            ReplaceEmulator(ControllerState.Failed);
        }

        public void Dispose() => StopEmulator();

        private void ReplaceEmulator(ControllerState state)
        {
            if (_emulated != null)
            {
                _session.UseController(_local);
            }

            StopEmulator();
            State = state;
        }

        private void StopEmulator()
        {
            _start?.Cancel();
            _start = null;
            _emulated?.Dispose();
            _emulated = null;
        }
    }
}
