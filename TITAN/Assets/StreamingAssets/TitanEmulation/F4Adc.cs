using System;
using Antmicro.Renode.Core;
using Antmicro.Renode.Logging;
using Antmicro.Renode.Peripherals.Bus;
using Antmicro.Renode.Peripherals.Timers;
using Antmicro.Renode.Time;

namespace Antmicro.Renode.Peripherals.Titan
{
    /// <summary>
    /// STM32F4 ADC1 with software-started injected conversions (RM0090, chapter 13). Renode's own F4 model takes a fixed
    /// 100 µs per conversion and has no way to set input voltages; this one uses the configured sampling times.
    /// </summary>
    public sealed class F4Adc : IDoubleWordPeripheral, IKnownSize
    {
        private const int ChannelCount = 19;
        private const int ConversionCycles = 12;
        private const double ReferenceVoltage = 3.3;
        private const uint InjectedEnd = 1u << 2;
        private const uint InjectedInterruptEnable = 1u << 7;
        private const uint Scan = 1u << 8;
        private const uint PowerOn = 1u << 0;
        private const uint InjectedStart = 1u << 22;
        private static readonly int[] SamplingCycles = { 3, 15, 28, 56, 84, 112, 144, 480 };

        private readonly IMachine machine;
        private readonly LimitTimer conversionTimer;
        private readonly double[] voltages = new double[ChannelCount];
        private readonly uint[] injectedData = new uint[4];

        private uint status;
        private uint control1;
        private uint control2;
        private uint sampling1;
        private uint sampling2;
        private uint injectedSequence;
        private uint commonControl;

        /// <param name="frequency">APB2 clock, Hz.</param>
        public F4Adc(IMachine machine, ulong frequency)
        {
            this.machine = machine;
            Interrupt = new GPIO();
            conversionTimer = new LimitTimer(
                machine.ClockSource, frequency, this, "conversion", 1UL << 50, Direction.Ascending,
                workMode: WorkMode.OneShot, eventEnabled: true, autoUpdate: true);
            conversionTimer.LimitReached += FinishInjectedConversions;
            Reset();
        }

        public GPIO Interrupt { get; }

        public long Size => 0x400;

        private int InjectedCount => (control1 & Scan) != 0 ? (int)((injectedSequence >> 20) & 3) + 1 : 1;

        public void SetVoltage(int channel, double volts)
        {
            voltages[channel] = volts;
        }

        public void Reset()
        {
            conversionTimer.Reset();
            status = control1 = control2 = sampling1 = sampling2 = injectedSequence = commonControl = 0;
            Array.Clear(injectedData, 0, injectedData.Length);
            RefreshInterrupt();
        }

        public uint ReadDoubleWord(long offset)
        {
            switch(offset)
            {
            case 0x00: return status;
            case 0x04: return control1;
            case 0x08: return control2;
            case 0x0C: return sampling1;
            case 0x10: return sampling2;
            case 0x38: return injectedSequence;
            case 0x3C:
            case 0x40:
            case 0x44:
            case 0x48: return injectedData[(offset - 0x3C) / 4];
            case 0x304: return commonControl;
            default:
                this.LogUnhandledRead(offset);
                return 0;
            }
        }

        public void WriteDoubleWord(long offset, uint value)
        {
            switch(offset)
            {
            case 0x00:
                status &= value;
                RefreshInterrupt();
                break;
            case 0x04:
                WarnAboutUnsupported("CR1", value, Scan | InjectedInterruptEnable);
                control1 = value;
                RefreshInterrupt();
                break;
            case 0x08:
                WarnAboutUnsupported("CR2", value, PowerOn | InjectedStart);
                control2 = value & ~InjectedStart;
                if((value & InjectedStart) != 0)
                {
                    StartInjectedConversions();
                }
                break;
            case 0x0C:
                sampling1 = value;
                break;
            case 0x10:
                sampling2 = value;
                break;
            case 0x38:
                injectedSequence = value;
                break;
            case 0x304:
                commonControl = value;
                break;
            default:
                this.LogUnhandledWrite(offset, value);
                break;
            }
        }

        /// <summary>The sequence is right-aligned: with fewer than four conversions it starts at a later JSQ field.</summary>
        private int InjectedChannel(int position)
        {
            var field = 4 - ((int)((injectedSequence >> 20) & 3) + 1) + position;
            return (int)(injectedSequence >> (field * 5)) & 0x1F;
        }

        private void StartInjectedConversions()
        {
            if((control2 & PowerOn) == 0)
            {
                this.Log(LogLevel.Error, "Conversion started while the ADC is off.");
                return;
            }

            var adcCycles = 0;
            for(var i = 0; i < InjectedCount; i++)
            {
                adcCycles += SamplingCyclesOf(InjectedChannel(i)) + ConversionCycles;
            }

            var prescaler = 2UL * (((commonControl >> 16) & 3) + 1);
            VirtualTime.Nanoseconds(machine);
            conversionTimer.Limit = (ulong)adcCycles * prescaler;
            conversionTimer.ResetValue();
            conversionTimer.Enabled = true;
        }

        private int SamplingCyclesOf(int channel)
        {
            var bits = channel < 10 ? sampling2 >> (channel * 3) : sampling1 >> ((channel - 10) * 3);
            return SamplingCycles[bits & 7];
        }

        private void FinishInjectedConversions()
        {
            for(var i = 0; i < InjectedCount; i++)
            {
                var channel = InjectedChannel(i);
                var volts = channel < ChannelCount ? voltages[channel] : 0.0;
                injectedData[i] = (uint)Math.Max(0.0, Math.Min(4095.0, Math.Floor(volts / ReferenceVoltage * 4096.0)));
            }
            status |= InjectedEnd;
            RefreshInterrupt();
        }

        private void RefreshInterrupt()
        {
            Interrupt.Set((status & InjectedEnd) != 0 && (control1 & InjectedInterruptEnable) != 0);
        }

        private void WarnAboutUnsupported(string register, uint value, uint supported)
        {
            if((value & ~supported) != 0)
            {
                this.Log(LogLevel.Error, "{0}: bits 0x{1:X} are not modelled.", register, value & ~supported);
            }
        }
    }
}
