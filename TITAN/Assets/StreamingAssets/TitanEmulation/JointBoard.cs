using System;
using System.Collections.Generic;
using System.Threading;
using Antmicro.Renode.Core;
using Antmicro.Renode.Exceptions;
using Antmicro.Renode.Logging;
using Antmicro.Renode.Peripherals.CPU;
using Antmicro.Renode.Peripherals.Timers;
using Antmicro.Renode.Peripherals.UART;
using Antmicro.Renode.Time;

namespace Antmicro.Renode.Peripherals.Titan
{
    /// <summary>
    /// The electronics around the microcontroller and the lock-step link to the simulation.
    /// <para>
    /// A virtual-time timer fires once per simulation step on the CPU's own thread. The handler reports what the firmware did
    /// during the step that just ended and then blocks until the host sends the next sensor values. While it blocks, virtual
    /// time stands still, so pausing the game pauses the microcontroller between two instructions.
    /// </para>
    /// </summary>
    public sealed class JointBoard : IGPIOReceiver
    {
        private const byte StepDone = 0x11;
        private const byte ResetDone = 0x12;
        private const int CurrentChannel = 3;
        private const int BusVoltageChannel = 10;
        private const int TemperatureChannel = 13;
        private const int BridgeEnableInput = 0;

        private readonly IMachine machine;
        private readonly F4Timer pwm;
        private readonly F4Adc adc;
        private readonly STM32_UART uart;
        private readonly BaseCPU cpu;
        private readonly Queue<byte> transmitted = new Queue<byte>();

        private HostLink link;
        private LimitTimer stepTimer;
        private bool bridgeEnabled;
        private bool wiringValid;
        private byte leds;
        private double shaftAngle;
        private double shaftVelocity;
        private double stepStart;
        private uint sequence;
        private bool stepActive;
        private bool resetRequested;
        private volatile bool resetFinished;

        public JointBoard(IMachine machine, F4Timer pwm, F4Adc adc, MagneticEncoder encoder, STM32_UART uart, BaseCPU cpu)
        {
            this.machine = machine;
            this.pwm = pwm;
            this.adc = adc;
            this.uart = uart;
            this.cpu = cpu;
            encoder.ShaftAngle = () => shaftAngle + shaftVelocity * (VirtualTime.Nanoseconds(machine) - stepStart) * 1e-9;
            uart.CharReceived += value => transmitted.Enqueue(value);
            machine.MachineReset += _ => resetFinished = true;
        }

        public void Reset()
        {
            bridgeEnabled = false;
            wiringValid = false;
            leds = 0;
            transmitted.Clear();
        }

        public void OnGPIO(int number, bool value)
        {
            if(number != BridgeEnableInput)
            {
                var mask = (byte)(1 << (number - 1));
                leds = (byte)(value ? leds | mask : leds & ~mask);
                return;
            }

            if(value && !bridgeEnabled)
            {
                wiringValid = CheckWiring();
            }
            bridgeEnabled = value;
        }

        /// <summary>Monitor command: joins the simulation whose port and token are in the environment.</summary>
        public void ConnectToHost()
        {
            var token = Environment.GetEnvironmentVariable("TITAN_BRIDGE_TOKEN");
            if(!int.TryParse(Environment.GetEnvironmentVariable("TITAN_BRIDGE_PORT"), out var port) || string.IsNullOrEmpty(token))
            {
                throw new RecoverableException("TITAN_BRIDGE_PORT and TITAN_BRIDGE_TOKEN must be set.");
            }

            try
            {
                link = HostLink.Connect(port, token);
            }
            catch(Exception exception)
            {
                // Without the simulation this process would sit in the background for ever.
                this.Log(LogLevel.Error, "Cannot reach TITAN: {0}", exception.Message);
                ExitProcess(1);
                return;
            }

            stepTimer = new LimitTimer(
                machine.ClockSource, 1000000, this, "step", link.StepMicroseconds, Direction.Ascending,
                enabled: true, eventEnabled: true);
            stepTimer.LimitReached += Synchronise;
        }

        private void Synchronise()
        {
            if(resetRequested)
            {
                if(!resetFinished)
                {
                    // The reset waits for the end of the scheduler quantum; let the CPU run up to it.
                    return;
                }
                resetRequested = false;
                link.BeginFrame(ResetDone);
                link.SendFrame();
            }
            else if(stepActive)
            {
                ReportStep();
            }

            stepActive = false;
            switch(link.Receive())
            {
            case HostRequest.Step:
                BeginStep();
                stepActive = true;
                break;
            case HostRequest.Reset:
                resetFinished = false;
                resetRequested = true;
                machine.RequestReset();
                break;
            default:
                Leave();
                break;
            }
        }

        private void BeginStep()
        {
            stepStart = VirtualTime.Nanoseconds(machine);
            var reader = link.Reader;
            sequence = reader.ReadUInt32();
            shaftAngle = reader.ReadDouble();
            shaftVelocity = reader.ReadDouble();
            adc.SetVoltage(CurrentChannel, reader.ReadSingle());
            adc.SetVoltage(BusVoltageChannel, reader.ReadSingle());
            adc.SetVoltage(TemperatureChannel, reader.ReadSingle());
            for(var remaining = reader.ReadUInt16(); remaining > 0; remaining--)
            {
                uart.WriteChar(reader.ReadByte());
            }
        }

        private void ReportStep()
        {
            var writer = link.BeginFrame(StepDone);
            writer.Write(sequence);
            writer.Write((ulong)machine.ElapsedVirtualTime.TimeElapsed.TotalMicroseconds);
            writer.Write((float)(pwm.TakeAverageDuty(0) - pwm.TakeAverageDuty(1)));
            writer.Write((byte)((bridgeEnabled && wiringValid ? 1 : 0) | (bridgeEnabled && !wiringValid ? 2 : 0)));
            writer.Write(leds);
            writer.Write((ulong)cpu.ExecutedInstructions);
            writer.Write((ushort)transmitted.Count);
            while(transmitted.Count > 0)
            {
                writer.Write(transmitted.Dequeue());
            }
            link.SendFrame();
        }

        /// <summary>The simulation is gone, so this process has no purpose any more.</summary>
        private void Leave()
        {
            this.Log(LogLevel.Info, "TITAN closed the connection.");
            stepTimer.Enabled = false;
            ExitProcess(0);
        }

        private static void ExitProcess(int code)
        {
            // Renode's exit handlers wait for the thread this is called from.
            new Thread(() => Environment.Exit(code)) { IsBackground = true }.Start();
        }

        /// <summary>
        /// Checks what a real board would need before the motor can turn. Renode gives every peripheral its clock and its pins
        /// for free; without this check, firmware that forgot to configure them would run here and fail on the bench.
        /// </summary>
        private bool CheckWiring()
        {
            var valid = true;
            void Require(bool condition, string description)
            {
                if(!condition)
                {
                    this.Log(LogLevel.Error, "Board check failed: {0}.", description);
                    valid = false;
                }
            }

            uint Read(ulong address) => machine.SystemBus.ReadDoubleWord(address);
            bool Alternate(ulong port, int pin, uint function) =>
                ((Read(port) >> (pin * 2)) & 3) == 2 && ((Read(port + (pin < 8 ? 0x20UL : 0x24UL)) >> (pin % 8 * 4)) & 0xF) == function;
            bool Analog(ulong port, int pin) => ((Read(port) >> (pin * 2)) & 3) == 3;

            const ulong PortA = 0x40020000, PortC = 0x40020800, PortD = 0x40020C00, PortE = 0x40021000, Rcc = 0x40023800;
            Require((Read(Rcc + 0x30) & 0x3F) == 0x3F, "the clocks of GPIOA to GPIOF are off");
            Require((Read(Rcc + 0x40) & 0x10040010) == 0x10040010, "the clock of PWR, USART3 or TIM6 is off");
            Require((Read(Rcc + 0x44) & 0x1101) == 0x1101, "the clock of TIM1, ADC1 or SPI1 is off");

            // The frequencies in nucleo_f429zi.repl are only right for this clock tree.
            var pll = Read(Rcc + 0x04);
            var source = (pll & (1u << 22)) != 0 ? 8.0 : 16.0;
            var core = source / (pll & 0x3F) * ((pll >> 6) & 0x1FF) / (((pll >> 16) & 3) * 2 + 2);
            var configuration = Read(Rcc + 0x08);
            Require(((configuration >> 2) & 3) == 2 && Math.Abs(core - 168.0) < 0.5, "the core does not run at 168 MHz");
            Require((configuration & 0xFCF0) == 0x9400, "the bus prescalers are not 1, 4 and 2");
            Require((Read(0x40023C00) & 0xF) >= 5, "the flash needs 5 wait states at 168 MHz");

            Require(Alternate(PortE, 9, 1) && Alternate(PortE, 11, 1), "PE9 and PE11 are not TIM1 outputs");
            Require(Alternate(PortA, 5, 5) && Alternate(PortA, 6, 5) && Alternate(PortA, 7, 5), "PA5, PA6 and PA7 are not SPI1");
            Require(Alternate(PortD, 8, 7) && Alternate(PortD, 9, 7), "PD8 and PD9 are not USART3");
            Require(Analog(PortA, 3) && Analog(PortC, 0) && Analog(PortC, 3), "PA3, PC0 and PC3 are not analog inputs");

            var spi = Read(0x40013000);
            Require((spi & 3) == 1 && ((spi >> 3) & 7) >= 3, "SPI1 is not in mode 1 at 10 MHz or less");
            var baudRate = 42e6 / Math.Max(1, Read(0x40004808) & 0xFFFF);
            Require(Math.Abs(baudRate / 115200.0 - 1.0) < 0.02, "USART3 does not run at 115200 baud");
            return valid;
        }
    }
}
