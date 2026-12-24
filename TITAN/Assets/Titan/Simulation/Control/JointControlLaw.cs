using System;

namespace Titan.Simulation.Control
{
    /// <summary>
    /// Cascaded joint controller: motion profile → position P → velocity PI → current → voltage.
    /// This is a line-by-line port of Firmware/src/joint_controller.c in the same single precision,
    /// so a machine without Renode shows the same behaviour as the emulated microcontroller.
    /// </summary>
    public sealed class JointControlLaw
    {
        private const float Pi = 3.14159265358979f;

        // Tracking observer with both poles at 250 rad/s.
        private const float ObserverBandwidth = 250.0f;

        private const float MaxDuty = 0.98f;
        private const float CurrentTrimGain = 0.3f;
        private const float CurrentTrimLimit = 0.25f;
        private const float SpeedReferenceMargin = 1.25f;
        private const float MinBusVoltage = 12.0f;
        private const float OverCurrentFactor = 1.3f;
        private const float StallError = 0.0872665f;
        private const float AtTargetError = 0.00872665f;
        private const float StallTime = 0.25f;
        private const float RecoveryTime = 1.0f;
        private const int FaultSamples = 3;

        private readonly float _period;
        private readonly float _observerAngleGain;
        private readonly float _observerSpeedGain;

        private float _inertia;
        private float _torquePerAmp;
        private float _backEmf;
        private float _resistance;
        private float _maxCurrent;
        private float _maxAcceleration;
        private float _bandwidth;
        private float _maxTemperature;

        private JointTargetMode _mode;
        private float _targetAngle;
        private float _targetSpeed;

        private bool _configured;
        private bool _enabled;
        private bool _wasActive;
        private bool _observerPrimed;
        private float _angle;
        private float _speed;
        private float _profileAngle;
        private float _profileSpeed;
        private float _integral;
        private float _currentReference;
        private float _voltageTrim;
        private float _supplyVoltage;
        private float _stallLevel;
        private bool _torqueLimited;
        private bool _stalled;
        private bool _atTarget;
        private int _encoderErrors;
        private int _overCurrentSamples;
        private JointFaults _faults;

        public JointControlLaw(double period)
        {
            _period = (float)period;
            float pole = (float)Math.Exp(-ObserverBandwidth * _period);
            _observerAngleGain = 1.0f - pole * pole;
            _observerSpeedGain = (1.0f - pole) * (1.0f - pole) / _period;
        }

        public float Angle => _angle;

        public float Speed => _speed;

        public float CurrentReference => _currentReference;

        public JointFaults Faults => _faults;

        public JointStatusFlags Flags =>
            (_configured ? JointStatusFlags.Configured : 0)
            | (_enabled && _faults == 0 ? JointStatusFlags.Enabled : 0)
            | (_torqueLimited ? JointStatusFlags.TorqueLimited : 0)
            | (_stalled ? JointStatusFlags.Stalled : 0)
            | (_atTarget ? JointStatusFlags.AtTarget : 0);

        public void Configure(JointControllerConfig config)
        {
            _inertia = (float)config.Inertia;
            _torquePerAmp = (float)config.TorquePerAmp;
            _backEmf = (float)config.BackEmfPerSpeed;
            _resistance = (float)config.WindingResistance;
            _maxCurrent = (float)config.MaxCurrent;
            _maxAcceleration = (float)config.MaxAcceleration;
            _bandwidth = (float)config.Bandwidth;
            _maxTemperature = (float)config.MaxTemperature;
            _configured = true;
        }

        public void SetTarget(in JointTarget target)
        {
            _mode = target.Mode;
            _targetAngle = (float)target.Angle;
            _targetSpeed = (float)target.Speed;
        }

        public void SetEnabled(bool enabled) => _enabled = enabled;

        public void ClearFaults() => _faults = JointFaults.None;

        /// <summary>Runs one control period. Returns false when the bridge must be off.</summary>
        public bool Step(float measuredAngle, bool encoderOk, float current, float busVoltage, float temperature, out float duty)
        {
            UpdateObserver(measuredAngle, encoderOk);
            CheckFaults(encoderOk, current, busVoltage, temperature);

            bool active = _configured && _enabled && _faults == JointFaults.None;
            if (!active || !_wasActive)
            {
                // Also runs on the first active period, so the profile always starts from the measured angle.
                SynchroniseWithJoint(busVoltage);
            }

            _wasActive = active;
            if (!active)
            {
                duty = 0.0f;
                return false;
            }

            float profileAcceleration = AdvanceProfile();
            float currentDemand = RunSpeedLoop(profileAcceleration);
            duty = RunCurrentLoop(currentDemand, current, busVoltage);
            UpdateMotionStatus();
            return true;
        }

        private void UpdateObserver(float measuredAngle, bool encoderOk)
        {
            if (!encoderOk)
            {
                return;
            }

            if (!_observerPrimed)
            {
                _angle = measuredAngle;
                _speed = 0.0f;
                _observerPrimed = true;
                return;
            }

            float predicted = _angle + _period * _speed;
            float error = WrapToPi(measuredAngle - predicted);
            _angle = predicted + _observerAngleGain * error;
            _speed += _observerSpeedGain * error;
        }

        private void CheckFaults(bool encoderOk, float current, float busVoltage, float temperature)
        {
            _encoderErrors = encoderOk ? 0 : _encoderErrors + 1;
            if (_encoderErrors >= FaultSamples)
            {
                _faults |= JointFaults.Encoder;
            }

            if (!_configured)
            {
                return;
            }

            _overCurrentSamples = Math.Abs(current) > OverCurrentFactor * _maxCurrent ? _overCurrentSamples + 1 : 0;
            if (_overCurrentSamples >= FaultSamples)
            {
                _faults |= JointFaults.OverCurrent;
            }

            if (temperature > _maxTemperature)
            {
                _faults |= JointFaults.OverTemperature;
            }

            if (_enabled && busVoltage < MinBusVoltage)
            {
                _faults |= JointFaults.UnderVoltage;
            }
        }

        private void SynchroniseWithJoint(float busVoltage)
        {
            // Taken while the bridge is off, so neither the load nor the ripple of the motor disturbs it.
            _supplyVoltage = busVoltage;
            _profileAngle = _angle;
            _profileSpeed = _speed;
            _integral = 0.0f;
            _currentReference = 0.0f;
            _voltageTrim = 0.0f;
            _stallLevel = 0.0f;
            _torqueLimited = false;
            _stalled = false;
            _atTarget = false;
        }

        /// <summary>
        /// The speed at which the supply can still push the full current through the winding. A faster profile would leave the joint
        /// behind, and that looks like a load that is too heavy. At least half of the voltage goes to speed, whatever the winding needs.
        /// </summary>
        private float HighestProfileSpeed()
        {
            float supply = MaxDuty * _supplyVoltage;
            return Math.Max(supply - _resistance * _maxCurrent, 0.5f * supply) / _backEmf;
        }

        private float AdvanceProfile()
        {
            float step = _maxAcceleration * _period;
            float desired = Clamp(_targetSpeed, HighestProfileSpeed());
            if (_mode == JointTargetMode.Position)
            {
                float remaining = _targetAngle - _profileAngle;
                float distance = Math.Abs(remaining);
                if (distance <= step * _period && Math.Abs(_profileSpeed) <= 2.0f * step)
                {
                    _profileAngle = _targetAngle;
                    _profileSpeed = 0.0f;
                    return 0.0f;
                }

                float stoppingSpeed = (float)Math.Sqrt(2.0f * _maxAcceleration * distance);
                desired = Math.Min(desired, stoppingSpeed);
                if (remaining < 0.0f)
                {
                    desired = -desired;
                }
            }

            float change = Clamp(desired - _profileSpeed, step);
            _profileSpeed += change;
            _profileAngle += _profileSpeed * _period;
            return change / _period;
        }

        private float RunSpeedLoop(float profileAcceleration)
        {
            float speedReference = _profileSpeed;
            if (_mode == JointTargetMode.Position)
            {
                speedReference += 0.5f * _bandwidth * (_profileAngle - _angle);
                speedReference = Clamp(speedReference, SpeedReferenceMargin * _targetSpeed);
            }
            else
            {
                _profileAngle = _angle;
            }

            float speedError = speedReference - _speed;
            float acceleration = profileAcceleration + 3.0f * _bandwidth * speedError + _integral;
            float demand = acceleration * _inertia / _torquePerAmp;
            float limited = Clamp(demand, _maxCurrent);
            _torqueLimited = limited != demand;

            // Anti-windup: stop integrating while the output is limited, unless that would bring it back.
            if (!_torqueLimited || speedError * demand < 0.0f)
            {
                _integral += _bandwidth * _bandwidth * speedError * _period;
            }

            return limited;
        }

        private float RunCurrentLoop(float currentDemand, float measuredCurrent, float busVoltage)
        {
            // The measurement belongs to the previous period, so compare it with the previous demand.
            float trimLimit = CurrentTrimLimit * busVoltage;
            _voltageTrim = Clamp(_voltageTrim + CurrentTrimGain * _resistance * (_currentReference - measuredCurrent), trimLimit);
            _currentReference = currentDemand;

            float voltage = _resistance * currentDemand + _backEmf * _speed + _voltageTrim;
            return Clamp(voltage / busVoltage, MaxDuty);
        }

        private void UpdateMotionStatus()
        {
            if (_mode != JointTargetMode.Position)
            {
                _stallLevel = 0.0f;
                _stalled = false;
                _atTarget = Math.Abs(_targetSpeed - _speed) < 0.05f * Math.Abs(_targetSpeed) + 0.02f;
                return;
            }

            // The level fills in StallTime while the joint is behind and drains in RecoveryTime while it is not. The flag
            // flips only at the ends, so an overloaded arm that swings past its target stays reported as stalled.
            float followingError = Math.Abs(_profileAngle - _angle);
            _stallLevel += followingError > StallError ? _period / StallTime : -_period / RecoveryTime;
            if (_stallLevel >= 1.0f)
            {
                _stallLevel = 1.0f;
                _stalled = true;
            }
            else if (_stallLevel <= 0.0f)
            {
                _stallLevel = 0.0f;
                _stalled = false;
            }

            _atTarget = _profileAngle == _targetAngle && followingError < AtTargetError;
        }

        private static float Clamp(float value, float limit) =>
            value > limit ? limit : value < -limit ? -limit : value;

        private static float WrapToPi(float angle)
        {
            while (angle > Pi)
            {
                angle -= 2.0f * Pi;
            }

            while (angle < -Pi)
            {
                angle += 2.0f * Pi;
            }

            return angle;
        }
    }
}
