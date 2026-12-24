using System;
using Titan.Core;
using Titan.Simulation.Control;
using Titan.Simulation.Electrical;
using Titan.Simulation.Mechanics;

namespace Titan.Simulation.Design
{
    /// <summary>
    /// One immutable set of rig parameters and everything that follows from it: bodies, motor, gearbox and controller settings.
    /// The physics rig, the closed-form model, the panel and the tests all start from here.
    /// </summary>
    public sealed class ArmDesign
    {
        /// <summary>Cross-section of the beam, m.</summary>
        public const double BeamHeight = 0.04;

        public const double BeamDepth = 0.03;

        /// <summary>Axial length of the steel payload disc, m.</summary>
        public const double PayloadThickness = 0.04;

        private const double SteelDensity = 7850.0;

        private static readonly int ParameterCount = Enum.GetValues(typeof(ArmParameter)).Length;

        private readonly double[] _values;

        private ArmDesign(double[] values)
        {
            _values = values;
        }

        /// <summary>The design of the V0.1 specification: 0.5 m, 1 kg, 2 kg payload, 20 N·m motor, horizontal target.</summary>
        public static ArmDesign Default { get; } = CreateDefault();

        /// <summary>Value in the unit of <see cref="ArmParameterInfo"/>, for the panel and for files.</summary>
        public double this[ArmParameter parameter] => _values[(int)parameter];

        public double ArmLength => this[ArmParameter.ArmLength];

        public double ArmMass => this[ArmParameter.ArmMass];

        public double PayloadMass => this[ArmParameter.PayloadMass];

        /// <summary>Peak torque of the motor at its own shaft, N·m. With a 1:1 gearbox this is the output torque.</summary>
        public double MotorTorque => this[ArmParameter.MotorTorque];

        public double GearRatio => this[ArmParameter.GearRatio];

        public double JointDamping => this[ArmParameter.JointDamping];

        /// <summary>Angle at which the arm is released, rad.</summary>
        public double StartAngle => Units.DegreesToRadians(this[ArmParameter.StartAngle]);

        /// <summary>rad</summary>
        public double TargetAngle => Units.DegreesToRadians(this[ArmParameter.TargetAngle]);

        /// <summary>rad/s</summary>
        public double TargetSpeed => Units.DegreesToRadians(this[ArmParameter.TargetSpeed]);

        public JointTarget Target => JointTarget.Position(TargetAngle, TargetSpeed);

        /// <summary>Radius of a solid steel disc of the payload's mass, m. Zero without a payload.</summary>
        public double PayloadRadius => Math.Sqrt(PayloadMass / (SteelDensity * Math.PI * PayloadThickness));

        /// <summary>
        /// Estimate for the rotor of a servo motor of this size, kg·m². For motors of similar shape torque grows with the cube
        /// and inertia with the fifth power of the size, hence the exponent 5/3. The factor fits a 1 N·m servo of 5·10⁻⁵ kg·m².
        /// </summary>
        public double RotorInertia => 5e-5 * Math.Pow(MotorTorque, 5.0 / 3.0);

        /// <summary>The beam, with the rotor inertia seen through the gearbox added about the joint axis.</summary>
        public MassProperties ArmBody =>
            MassProperties.Box(ArmMass, ArmLength, BeamHeight, BeamDepth, 0.5 * ArmLength)
                .WithExtraInertiaZ(CreateGear().ReflectInertia(RotorInertia));

        /// <summary>Only valid with a payload.</summary>
        public MassProperties PayloadBody => MassProperties.CylinderAlongZ(PayloadMass, PayloadRadius, PayloadThickness);

        /// <summary>Copy with one value changed. Values outside the allowed range are moved to its nearest end.</summary>
        public ArmDesign With(ArmParameter parameter, double value)
        {
            var values = (double[])_values.Clone();
            values[(int)parameter] = ArmParameterInfo.Of(parameter).Clamp(value);
            return new ArmDesign(values);
        }

        /// <summary>Closed-form model of the same mechanism.</summary>
        public SingleAxisArm CreateArm() =>
            new SingleAxisArm(
                ArmLength, ArmMass, PayloadMass, BeamHeight, PayloadRadius, CreateGear().ReflectInertia(RotorInertia));

        public GearedMotor CreateDrive() =>
            new GearedMotor(DcMotorSpecification.FromPeakTorque(MotorTorque, RotorInertia), CreateGear(), JointDamping);

        public JointControllerConfig CreateControllerConfig()
        {
            SingleAxisArm arm = CreateArm();
            return JointControllerConfig.ForDrive(CreateDrive(), arm.Inertia, arm.HorizontalGravityTorque);
        }

        private static ArmDesign CreateDefault()
        {
            var values = new double[ParameterCount];
            for (int i = 0; i < ParameterCount; i++)
            {
                values[i] = ArmParameterInfo.Of((ArmParameter)i).Default;
            }

            return new ArmDesign(values);
        }

        private GearReduction CreateGear() => GearReduction.Planetary(GearRatio);
    }
}
