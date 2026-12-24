using System;
using Antmicro.Renode.Core;
using Antmicro.Renode.Logging;
using Antmicro.Renode.Peripherals.Bus;
using Antmicro.Renode.Peripherals.Timers;
using Antmicro.Renode.Time;

namespace Antmicro.Renode.Peripherals.Titan
{
    /// <summary>
    /// STM32F4 up-counting timer with PWM outputs (RM0090, chapters 17 to 20). Differs from Renode's STM32_Timer in two ways:
    /// the period is ARR + 1 as on the real chip, and PWM is reported as an average duty instead of single edges.
    /// A 20 kHz bridge would otherwise need tens of thousands of edge events per emulated second.
    /// </summary>
    public sealed class F4Timer : IDoubleWordPeripheral, IKnownSize
    {
        private const int ChannelCount = 4;
        private const uint CounterEnable = 1u << 0;
        private const uint ReloadPreload = 1u << 7;
        private const uint UpdateFlag = 1u << 0;
        private const uint MainOutputEnable = 1u << 15;

        private readonly IMachine machine;
        private readonly double nanosecondsPerTick;
        private readonly LimitTimer updateTimer;
        private readonly Channel[] channels = new Channel[ChannelCount];

        private uint control;
        private uint interruptEnable;
        private uint captureCompareMode1;
        private uint captureCompareMode2;
        private uint captureCompareEnable;
        private uint breakAndDeadTime;
        private uint prescaler;
        private uint reload;
        private uint repetition;
        private uint activePrescaler;
        private uint activeReload;
        private bool updatePending;
        private double counterStart;

        /// <param name="frequency">Timer kernel clock, Hz.</param>
        public F4Timer(IMachine machine, ulong frequency)
        {
            this.machine = machine;
            nanosecondsPerTick = 1e9 / frequency;
            UpdateInterrupt = new GPIO();
            updateTimer = new LimitTimer(
                machine.ClockSource, frequency, this, "update", 1UL << 50, Direction.Ascending, eventEnabled: true, autoUpdate: true);
            updateTimer.LimitReached += OnUpdateEvent;
            Reset();
        }

        public GPIO UpdateInterrupt { get; }

        public long Size => 0x400;

        private bool Running => (control & CounterEnable) != 0;

        private ulong TicksPerPeriod => (activePrescaler + 1UL) * (activeReload + 1UL);

        private double PeriodNanoseconds => TicksPerPeriod * nanosecondsPerTick;

        public void Reset()
        {
            updateTimer.Reset();
            control = interruptEnable = captureCompareMode1 = captureCompareMode2 = captureCompareEnable = 0;
            breakAndDeadTime = prescaler = repetition = activePrescaler = 0;
            reload = activeReload = 0xFFFF;
            updatePending = false;
            UpdateInterrupt.Unset();
            for(var i = 0; i < ChannelCount; i++)
            {
                channels[i].Compare = 0;
            }
            RefreshOutputs();
        }

        /// <summary>Average duty (0..1) of a channel since the previous call.</summary>
        public double TakeAverageDuty(int channel)
        {
            return channels[channel].TakeAverage(VirtualTime.Nanoseconds(machine));
        }

        public uint ReadDoubleWord(long offset)
        {
            switch(offset)
            {
            case 0x00: return control;
            case 0x0C: return interruptEnable;
            case 0x10: return updatePending ? UpdateFlag : 0;
            case 0x18: return captureCompareMode1;
            case 0x1C: return captureCompareMode2;
            case 0x20: return captureCompareEnable;
            case 0x24: return CounterValue();
            case 0x28: return prescaler;
            case 0x2C: return reload;
            case 0x30: return repetition;
            case 0x34:
            case 0x38:
            case 0x3C:
            case 0x40: return channels[(offset - 0x34) / 4].Compare;
            case 0x44: return breakAndDeadTime;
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
                WarnAboutUnsupported("CR1", value, CounterEnable | ReloadPreload);
                WriteControl(value);
                break;
            case 0x0C:
                WarnAboutUnsupported("DIER", value, UpdateFlag);
                interruptEnable = value;
                RestartUpdateTimer();
                break;
            case 0x10:
                updatePending &= (value & UpdateFlag) != 0;
                RefreshInterrupt();
                break;
            case 0x14:
                WarnAboutUnsupported("EGR", value, 1u);
                if((value & 1u) != 0)
                {
                    activePrescaler = prescaler;
                    activeReload = reload;
                    RestartCounter();
                    OnUpdateEvent();
                }
                break;
            case 0x18:
                captureCompareMode1 = value;
                RefreshOutputs();
                break;
            case 0x1C:
                captureCompareMode2 = value;
                RefreshOutputs();
                break;
            case 0x20:
                WarnAboutUnsupported("CCER", value, 0x1111u);
                captureCompareEnable = value;
                RefreshOutputs();
                break;
            case 0x28:
                prescaler = value & 0xFFFF;
                break;
            case 0x2C:
                reload = value;
                if(Running)
                {
                    this.Log(LogLevel.Error, "Changing ARR while the counter runs is not modelled.");
                }
                break;
            case 0x30:
                repetition = value & 0xFF;
                break;
            case 0x34:
            case 0x38:
            case 0x3C:
            case 0x40:
                WriteCompare((int)(offset - 0x34) / 4, value);
                break;
            case 0x44:
                WarnAboutUnsupported("BDTR", value, MainOutputEnable);
                breakAndDeadTime = value;
                RefreshOutputs();
                break;
            default:
                this.LogUnhandledWrite(offset, value);
                break;
            }
        }

        private void WriteControl(uint value)
        {
            var wasRunning = Running;
            control = value;
            if(Running && !wasRunning)
            {
                // Without preload a new ARR counts at once; with preload it needs the update event of EGR.
                if((control & ReloadPreload) == 0)
                {
                    activeReload = reload;
                }
                RestartCounter();
            }
            else if(!Running)
            {
                RestartUpdateTimer();
                RefreshOutputs();
            }
        }

        private void RestartCounter()
        {
            counterStart = VirtualTime.Nanoseconds(machine);
            RestartUpdateTimer();
            RefreshOutputs();
        }

        private void RestartUpdateTimer()
        {
            // The scheduler only needs to know about update events that raise an interrupt.
            VirtualTime.Nanoseconds(machine);
            updateTimer.Enabled = false;
            if(Running && (interruptEnable & UpdateFlag) != 0)
            {
                updateTimer.Limit = TicksPerPeriod * (repetition + 1UL);
                updateTimer.ResetValue();
                updateTimer.Enabled = true;
            }
        }

        private void OnUpdateEvent()
        {
            updatePending = true;
            RefreshInterrupt();
        }

        private void RefreshInterrupt()
        {
            UpdateInterrupt.Set(updatePending && (interruptEnable & UpdateFlag) != 0);
        }

        private uint CounterValue()
        {
            if(!Running)
            {
                return 0;
            }
            var periods = (VirtualTime.Nanoseconds(machine) - counterStart) / PeriodNanoseconds;
            return (uint)((periods - Math.Floor(periods)) * (activeReload + 1.0));
        }

        private void WriteCompare(int index, uint value)
        {
            channels[index].Compare = value;
            var now = VirtualTime.Nanoseconds(machine);
            var preload = (ModeBits(index) & (1u << 3)) != 0;
            if(preload && Running)
            {
                var completePeriods = Math.Floor((now - counterStart) / PeriodNanoseconds);
                channels[index].Schedule(now, counterStart + (completePeriods + 1.0) * PeriodNanoseconds, OutputDuty(index));
            }
            else
            {
                channels[index].Set(now, OutputDuty(index));
            }
        }

        private void RefreshOutputs()
        {
            var now = VirtualTime.Nanoseconds(machine);
            for(var i = 0; i < ChannelCount; i++)
            {
                channels[i].Set(now, OutputDuty(i));
            }
        }

        private uint ModeBits(int index)
        {
            var register = index < 2 ? captureCompareMode1 : captureCompareMode2;
            return (register >> (index % 2 * 8)) & 0xFF;
        }

        private double OutputDuty(int index)
        {
            var connected = (captureCompareEnable & (1u << (index * 4))) != 0;
            if(!Running || !connected || (breakAndDeadTime & MainOutputEnable) == 0)
            {
                return 0.0;
            }

            var duty = Math.Min(1.0, channels[index].Compare / (activeReload + 1.0));
            switch((ModeBits(index) >> 4) & 7)
            {
            case 6: return duty;
            case 7: return 1.0 - duty;
            default:
                this.Log(LogLevel.Error, "The output compare mode of channel {0} is not modelled.", index + 1);
                return 0.0;
            }
        }

        private void WarnAboutUnsupported(string register, uint value, uint supported)
        {
            if((value & ~supported) != 0)
            {
                this.Log(LogLevel.Error, "{0}: bits 0x{1:X} are not modelled.", register, value & ~supported);
            }
        }

        /// <summary>Integrates a piecewise constant duty over time.</summary>
        private struct Channel
        {
            public uint Compare;

            private double duty;
            private double integral;
            private double windowStart;
            private double integratedUntil;
            private bool hasPending;
            private double pendingDuty;
            private double pendingTime;

            public void Set(double now, double newDuty)
            {
                Integrate(now);
                hasPending = false;
                duty = newDuty;
            }

            public void Schedule(double now, double time, double newDuty)
            {
                Integrate(now);
                hasPending = true;
                pendingTime = time;
                pendingDuty = newDuty;
            }

            public double TakeAverage(double now)
            {
                Integrate(now);
                var average = now > windowStart ? integral / (now - windowStart) : duty;
                integral = 0.0;
                windowStart = now;
                return average;
            }

            private void Integrate(double now)
            {
                if(hasPending && now >= pendingTime)
                {
                    integral += duty * (pendingTime - integratedUntil);
                    integratedUntil = pendingTime;
                    duty = pendingDuty;
                    hasPending = false;
                }
                integral += duty * (now - integratedUntil);
                integratedUntil = now;
            }
        }
    }

    internal static class VirtualTime
    {
        /// <summary>
        /// Virtual time as the running code sees it. The scheduler only learns about executed instructions when a block of them
        /// ends, so a peripheral that needs the exact moment of a register access has to ask the CPU first.
        /// </summary>
        public static double Nanoseconds(IMachine machine)
        {
            if(machine.SystemBus.TryGetCurrentCPU(out var cpu))
            {
                cpu.SyncTime();
            }
            return machine.ElapsedVirtualTime.TimeElapsed.Ticks;
        }
    }
}
