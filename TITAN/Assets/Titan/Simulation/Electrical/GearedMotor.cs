using System;
using Titan.Core;
using Titan.Simulation.Mechanics;
using Titan.Simulation.Thermal;

namespace Titan.Simulation.Electrical
{
    /// <summary>
    /// DC motor, H-bridge and gearbox driving one joint.
    /// <para>
    /// Winding inductance is neglected because its time constant (well under 1 ms) is shorter than the time step,
    /// so the current follows the voltage algebraically: i = (V − Ke·N·ω) / R, limited by the driver.
    /// </para>
    /// <para>
    /// Back-EMF and friction oppose motion like a damper. Evaluating them at the old speed would make a light arm with a
    /// strong motor unstable, so they are evaluated at the speed the joint is about to have (linearly implicit).
    /// </para>
    /// </summary>
    public sealed class GearedMotor
    {
        /// <summary>Speed below which Coulomb friction fades to zero, rad/s. Keeps the model smooth around standstill.</summary>
        private const double FrictionTransitionSpeed = 1e-3;

        private readonly WindingThermalModel _thermal;

        public GearedMotor(
            DcMotorSpecification motor,
            GearReduction gear,
            double viscousFriction = 0.0,
            double coulombFriction = 0.0,
            double busVoltage = 24.0,
            double ambientTemperature = 25.0)
        {
            Motor = motor ?? throw new ArgumentNullException(nameof(motor));
            Gear = gear ?? throw new ArgumentNullException(nameof(gear));
            ViscousFriction = Guard.NonNegative(viscousFriction, nameof(viscousFriction));
            CoulombFriction = Guard.NonNegative(coulombFriction, nameof(coulombFriction));
            BusVoltage = Guard.Positive(busVoltage, nameof(busVoltage));
            _thermal = new WindingThermalModel(motor, ambientTemperature);
        }

        public DcMotorSpecification Motor { get; }

        public GearReduction Gear { get; }

        /// <summary>Joint damping, N·m·s/rad.</summary>
        public double ViscousFriction { get; }

        /// <summary>Joint dry friction, N·m.</summary>
        public double CoulombFriction { get; }

        public double BusVoltage { get; }

        /// <summary>Largest torque available at a slowly moving joint after gearbox losses, N·m.</summary>
        public double PeakJointTorque => Motor.PeakTorque * Gear.Ratio * Gear.Efficiency;

        /// <summary>Joint speed at which the motor runs out of voltage, rad/s.</summary>
        public double NoLoadJointSpeed => Motor.NoLoadSpeed / Gear.Ratio;

        public double Current { get; private set; }

        public double Voltage { get; private set; }

        /// <summary>Motor torque multiplied by the ideal gear ratio, before friction, N·m.</summary>
        public double DriveTorque { get; private set; }

        /// <summary>Net torque passed to the mechanism, after friction and gearbox losses, N·m.</summary>
        public double JointTorque { get; private set; }

        /// <summary>Electrical power drawn from the bus, W. Negative while the motor brakes the load.</summary>
        public double ElectricalPower => Voltage * Current;

        /// <summary>Heat produced in the winding, W.</summary>
        public double CopperLoss { get; private set; }

        public double WindingTemperature => _thermal.Temperature;

        /// <summary>Computes the torque for one step from the bridge command and the present state of the mechanism.</summary>
        /// <param name="jointVelocity">Joint speed at the start of the step, rad/s.</param>
        /// <param name="gravityTorque">Torque needed to hold the pose, N·m.</param>
        /// <param name="inertia">Inertia about the joint axis, kg·m².</param>
        public double Step(in BridgeDrive drive, double jointVelocity, double gravityTorque, double inertia, double deltaTime)
        {
            double ratio = Gear.Ratio;
            double resistance = Motor.ResistanceAt(_thermal.Temperature);
            double torquePerAmp = ratio * Motor.TorqueConstant;
            double backEmfPerSpeed = ratio * Motor.TorqueConstant;

            // Dry friction and the torque-proportional gearbox loss, written as an equivalent damping coefficient.
            double dryFriction = CoulombFriction + (1.0 - Gear.Efficiency) * Math.Abs(DriveTorque);
            double damping = ViscousFriction + dryFriction / Math.Max(Math.Abs(jointVelocity), FrictionTransitionSpeed);

            double momentum = inertia * jointVelocity - gravityTorque * deltaTime;
            double nextVelocity;
            if (drive.Enabled)
            {
                Voltage = drive.Duty * BusVoltage;
                nextVelocity = (momentum + deltaTime * torquePerAmp * Voltage / resistance)
                    / (inertia + deltaTime * (damping + torquePerAmp * backEmfPerSpeed / resistance));
                Current = (Voltage - backEmfPerSpeed * nextVelocity) / resistance;

                if (Math.Abs(Current) > Motor.MaxCurrent)
                {
                    Current = Current > 0.0 ? Motor.MaxCurrent : -Motor.MaxCurrent;
                    nextVelocity = (momentum + deltaTime * torquePerAmp * Current) / (inertia + deltaTime * damping);

                    // A chopping driver lowers the average voltage to whatever keeps the current at the limit.
                    Voltage = Current * resistance + backEmfPerSpeed * nextVelocity;
                }
            }
            else
            {
                Current = 0.0;
                nextVelocity = momentum / (inertia + deltaTime * damping);
                Voltage = backEmfPerSpeed * nextVelocity;
            }

            DriveTorque = torquePerAmp * Current;
            JointTorque = DriveTorque - damping * nextVelocity;
            CopperLoss = Current * Current * resistance;
            _thermal.Step(CopperLoss, deltaTime);
            return JointTorque;
        }

        public void Reset()
        {
            Current = 0.0;
            Voltage = 0.0;
            DriveTorque = 0.0;
            JointTorque = 0.0;
            CopperLoss = 0.0;
            _thermal.Reset();
        }
    }
}
