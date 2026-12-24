using System.Globalization;
using System.IO;

namespace Titan.Simulation.Session
{
    /// <summary>Writes recorded telemetry as CSV with SI units in the header and a culture-independent decimal point.</summary>
    public static class TelemetryCsv
    {
        public const string Header =
            "time_s,angle_rad,velocity_rad_s,target_angle_rad,joint_torque_Nm,drive_torque_Nm,gravity_torque_Nm,"
            + "current_A,voltage_V,duty,electrical_power_W,winding_temperature_C,"
            + "estimated_angle_rad,estimated_velocity_rad_s,measured_current_A,bridge_enabled,status,faults";

        public static void Write(TelemetryRecorder recorder, TextWriter writer)
        {
            writer.WriteLine(Header);
            for (int i = 0; i < recorder.Count; i++)
            {
                ref readonly TelemetrySample s = ref recorder[i];
                writer.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0:0.######},{1:R},{2:R},{3:R},{4:R},{5:R},{6:R},{7:R},{8:R},{9:R},{10:R},{11:R},{12:R},{13:R},{14:R},{15},{16},{17}",
                    s.Time, s.Angle, s.Velocity, s.TargetAngle, s.JointTorque, s.DriveTorque, s.GravityTorque,
                    s.Current, s.Voltage, s.Duty, s.ElectricalPower, s.WindingTemperature,
                    s.EstimatedAngle, s.EstimatedVelocity, s.MeasuredCurrent,
                    s.BridgeEnabled ? 1 : 0, (int)s.Status, (int)s.Faults));
            }
        }
    }
}
