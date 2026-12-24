namespace Titan.Simulation.Design
{
    /// <summary>Ready-made experiments for the test rig, all with the arm and payload of the reference design.</summary>
    public static class ArmPresets
    {
        /// <summary>12.2625 N·m of load on a 20 N·m motor, which holds it level.</summary>
        public static ArmDesign StrongMotor => ArmDesign.Default;

        /// <summary>The same load on a 10 N·m motor, which cannot.</summary>
        public static ArmDesign WeakMotor => ArmDesign.Default.With(ArmParameter.MotorTorque, 10.0);

        /// <summary>A motor of only 0.5 N·m that holds the load through a 40:1 gearbox.</summary>
        public static ArmDesign GearedMotor =>
            ArmDesign.Default.With(ArmParameter.MotorTorque, 0.5).With(ArmParameter.GearRatio, 40.0);

        /// <summary>From hanging straight down to 45° above the horizontal.</summary>
        public static ArmDesign Lift =>
            ArmDesign.Default.With(ArmParameter.StartAngle, -90.0).With(ArmParameter.TargetAngle, 45.0);
    }
}
