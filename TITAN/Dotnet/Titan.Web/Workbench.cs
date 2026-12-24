using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices.JavaScript;
using Titan.Core;
using Titan.Geometry.Models;
using Titan.Presentation;
using Titan.Simulation.Control;
using Titan.Simulation.Design;
using Titan.Simulation.Mechanics;
using Titan.Simulation.Session;

namespace Titan.Web
{
    /// <summary>
    /// Everything the page can ask for. It passes frame times, taps and gestures in and reads the state back; it calculates nothing about
    /// the experiment itself. Parameters, readings and texts are called by their names in <see cref="ArmParameter"/> and
    /// <see cref="UiText"/>. Coordinates are right-handed: X right, Y up, Z towards the viewer.
    /// </summary>
    internal static partial class Workbench
    {
        /// <summary>Values of one sample in <see cref="ReadSamples"/>: time, angle, target, joint torque, needed torque.</summary>
        private const int SampleWidth = 5;

        // Nothing covers the picture on the phone, unlike the one of the desktop version, so the whole circle of the arm fits into it.
        private static readonly OrbitPose HomeView = new OrbitPose(new Vector3(0.24f, 1.18f, 0.05f), 24f, 12f, 2.0f);
        private static readonly OrbitPose FrontView = new OrbitPose(new Vector3(0.20f, 1.20f, 0f), 0f, 0f, 2.0f);
        private static readonly OrbitPose SideView = new OrbitPose(new Vector3(0f, 1.17f, 0f), 90f, 0f, 2.0f);
        private static readonly OrbitPose TopView = new OrbitPose(new Vector3(0.20f, 1.10f, 0f), 0f, 90f, 2.0f);

        private static readonly ArmDesign[] Presets =
        {
            ArmPresets.StrongMotor, ArmPresets.WeakMotor, ArmPresets.GearedMotor, ArmPresets.Lift,
        };

        // Starts with the experiment in which the most happens.
        private static readonly WorkbenchSession Session = new WorkbenchSession(
            design => new RigidArmPlant(design.CreateArm()),
            new LocalJointController(JointSimulation.DefaultTimeStep),
            ArmPresets.Lift);

        private static readonly OrbitView Camera =
            new OrbitView(HomeView, LaboratoryModel.ViewerLowerCorner, LaboratoryModel.ViewerUpperCorner);

        private static readonly Dictionary<UiText, Reading> Readings = new Dictionary<UiText, Reading>
        {
            [UiText.Angle] = new Reading("°", 2, () => Units.RadiansToDegrees(Latest.Angle)),
            [UiText.Velocity] = new Reading("°/s", 1, () => Units.RadiansToDegrees(Latest.Velocity)),
            [UiText.JointTorque] = new Reading("N·m", 3, () => Latest.JointTorque),
            [UiText.Current] = new Reading("A", 2, () => Latest.Current),
            [UiText.Voltage] = new Reading("V", 2, () => Latest.Voltage),
            [UiText.ElectricalPower] = new Reading("W", 1, () => Latest.ElectricalPower),
            [UiText.WindingTemperature] = new Reading("°C", 1, () => Latest.WindingTemperature),

            [UiText.TorqueNeeded] = new Reading("N·m", 4, () => Latest.GravityTorque),
            [UiText.TorqueNeededLevel] = new Reading("N·m", 4, () => Session.Design.CreateArm().HorizontalGravityTorque),
            [UiText.TorqueAvailable] = new Reading("N·m", 2, () => Session.Design.CreateDrive().PeakJointTorque),
            [UiText.NoLoadSpeed] =
                new Reading("°/s", 1, () => Units.RadiansToDegrees(Session.Design.CreateDrive().NoLoadJointSpeed)),
            [UiText.CentreOfMassDistance] = new Reading("m", 3, () => Session.Design.CreateArm().CentreOfMassDistance),
            [UiText.Inertia] = new Reading("kg·m²", 4, () => Session.Design.CreateArm().Inertia),

            [UiText.EstimatedAngle] = new Reading("°", 2, () => Units.RadiansToDegrees(Latest.EstimatedAngle)),
            [UiText.EstimatedVelocity] = new Reading("°/s", 1, () => Units.RadiansToDegrees(Latest.EstimatedVelocity)),
            [UiText.MeasuredCurrent] = new Reading("A", 2, () => Latest.MeasuredCurrent),
        };

        private static TelemetrySample Latest => Session.Simulation.Latest;

        // ---------- Experiment ----------

        /// <summary>Runs experiment and camera for one frame.</summary>
        [JSExport]
        internal static void Advance(double seconds)
        {
            Session.Advance(seconds);
            Camera.Update((float)seconds);
        }

        [JSExport]
        internal static void LoadPreset(int preset) => Session.LoadDesign(Presets[preset]);

        /// <summary>Changes a value and returns the one that was accepted.</summary>
        [JSExport]
        internal static double SetParameter(string parameter, double value)
        {
            ArmParameter changed = Enum.Parse<ArmParameter>(parameter);
            Session.SetParameter(changed, value);
            return Session.Design[changed];
        }

        [JSExport]
        internal static void Play() => Session.Clock.Play();

        [JSExport]
        internal static void Pause() => Session.Clock.Pause();

        /// <summary>One recorded sample further, as with the step key of the desktop version.</summary>
        [JSExport]
        internal static void Step() => Session.Clock.RequestSteps(Session.Recorder.Decimation);

        [JSExport]
        internal static void Reset() => Session.Reset();

        [JSExport]
        internal static void SetSpeed(double speed) => Session.Clock.Speed = speed;

        // ---------- State ----------

        [JSExport]
        internal static bool IsPlaying() => Session.Clock.IsPlaying;

        [JSExport]
        internal static bool IsFallingBehind() => Session.Clock.IsFallingBehind;

        /// <summary>Simulated time, s.</summary>
        [JSExport]
        internal static double GetTime() => Latest.Time;

        /// <summary>A name from <see cref="JointCondition"/>.</summary>
        [JSExport]
        internal static string GetCondition() => JointConditions.Of(Session.Simulation.Latest).ToString();

        /// <summary>Which preset the design is equal to, or −1 once a value differs.</summary>
        [JSExport]
        internal static int GetPreset() => Array.FindIndex(Presets, preset => IsSame(preset, Session.Design));

        /// <summary>Torque needed to hold the arm level and torque available at the joint, N·m, for the current design.</summary>
        [JSExport]
        internal static double[] GetTorques() => TorquesOf(Session.Design);

        [JSExport]
        internal static double[] GetPresetTorques(int preset) => TorquesOf(Presets[preset]);

        [JSExport]
        internal static string FormatNumber(double value, int decimals) => NumberText.Of(value, decimals);

        [JSExport]
        internal static double GetParameter(string parameter) => Session.Design[Enum.Parse<ArmParameter>(parameter)];

        /// <summary>Lower limit, upper limit and smallest change.</summary>
        [JSExport]
        internal static double[] GetParameterRange(string parameter)
        {
            ArmParameterInfo info = ArmParameterInfo.Of(Enum.Parse<ArmParameter>(parameter));
            return new[] { info.Minimum, info.Maximum, info.Step };
        }

        [JSExport]
        internal static string GetParameterText(string parameter)
        {
            ArmParameter shown = Enum.Parse<ArmParameter>(parameter);
            return Session.Design[shown].ToString("0.###", CultureInfo.InvariantCulture);
        }

        [JSExport]
        internal static string GetParameterUnit(string parameter) => ArmParameterInfo.Of(Enum.Parse<ArmParameter>(parameter)).Unit;

        [JSExport]
        internal static string GetReading(string reading) => Readings[Enum.Parse<UiText>(reading)].Text;

        [JSExport]
        internal static string GetReadingUnit(string reading) => Readings[Enum.Parse<UiText>(reading)].Unit;

        [JSExport]
        internal static string GetText(string text, string language) =>
            Translations.Of(Enum.Parse<UiText>(text), Enum.Parse<Language>(language));

        // ---------- Charts ----------

        /// <summary>Changes whenever the recording does.</summary>
        [JSExport]
        internal static double GetRecordingVersion() => Session.Recorder.Version;

        /// <summary>
        /// The recorded samples, oldest first, <see cref="SampleWidth"/> values each. Angles are in degrees. Before the first recorded
        /// one it is the state at the start, so there is always something to show.
        /// </summary>
        [JSExport]
        internal static double[] ReadSamples()
        {
            TelemetryRecorder recorder = Session.Recorder;
            int count = Math.Max(1, recorder.Count);
            var values = new double[count * SampleWidth];
            for (int i = 0; i < count; i++)
            {
                TelemetrySample sample = recorder.Count > 0 ? recorder[i] : Latest;
                int first = i * SampleWidth;
                values[first] = sample.Time;
                values[first + 1] = Units.RadiansToDegrees(sample.Angle);
                values[first + 2] = Units.RadiansToDegrees(sample.TargetAngle);
                values[first + 3] = sample.JointTorque;
                values[first + 4] = sample.GravityTorque;
            }

            return values;
        }

        /// <summary>Round axis that covers the values: minimum, tick distance and number of intervals.</summary>
        [JSExport]
        internal static double[] FitAxis(double lowest, double highest, double smallestSpan, int maxIntervals)
        {
            ChartScale scale = ChartScale.Cover(lowest, highest, smallestSpan, maxIntervals);
            return new[] { scale.Minimum, scale.Step, scale.Intervals };
        }

        // ---------- Laboratory ----------

        /// <summary>A model by name, packed by <see cref="ModelBytes"/>. Beam and payload follow the design.</summary>
        [JSExport]
        internal static byte[] GetModel(string name) => ModelBytes.Of(CreateModel(name));

        /// <summary>Where a model stands, m. The parts of the arm have their origin at the joint, the payload at the end of the arm.</summary>
        [JSExport]
        internal static double[] GetModelPosition(string name)
        {
            switch (name)
            {
                case "TestStand":
                    return ToPage(LaboratoryModel.JointPosition);
                case "Board":
                    return ToPage(LaboratoryModel.BoardPosition);
                case "Led0":
                case "Led1":
                case "Led2":
                    return ToPage(LaboratoryModel.BoardPosition + NucleoBoardModel.LedPosition(name[3] - '0'));
                default:
                    return ToPage(Vector3.Zero);
            }
        }

        /// <summary>Centres of the ceiling luminaires, three values each.</summary>
        [JSExport]
        internal static double[] GetLuminaires()
        {
            var values = new List<double>();
            foreach (Vector3 position in LaboratoryModel.LuminairePositions)
            {
                values.AddRange(ToPage(position));
            }

            return values.ToArray();
        }

        /// <summary>Joint angle, rad. Positive lifts the arm, as in Unity.</summary>
        [JSExport]
        internal static double GetAngle() => Latest.Angle;

        /// <summary>Distance of the centre of mass from the joint, m.</summary>
        [JSExport]
        internal static double GetCentreOfMassDistance() => Session.Design.CreateArm().CentreOfMassDistance;

        /// <summary>LEDs of the board, one bit each as in <see cref="BoardLeds"/>.</summary>
        [JSExport]
        internal static int GetLeds() => BoardLeds.Of(Latest);

        // ---------- Camera ----------

        /// <summary>Position, viewing direction and up direction of the camera.</summary>
        [JSExport]
        internal static double[] GetCamera()
        {
            var direction = new OrbitPose(Vector3.Zero, Camera.Yaw, Camera.Pitch, 0f);
            var values = new List<double>(9);
            values.AddRange(ToPage(Camera.Position));
            values.AddRange(ToPage(direction.Forward));
            values.AddRange(ToPage(direction.Up));
            return values.ToArray();
        }

        /// <summary>Distance of the camera from what it looks at, m.</summary>
        [JSExport]
        internal static double GetCameraDistance() => Camera.Distance;

        [JSExport]
        internal static void OrbitCamera(double yaw, double pitch) => Camera.Orbit((float)yaw, (float)pitch);

        [JSExport]
        internal static void PanCamera(double right, double up) => Camera.Pan((float)right, (float)up);

        [JSExport]
        internal static void MagnifyCamera(double factor) => Camera.Magnify((float)factor);

        /// <param name="view">One of the view names in <see cref="UiText"/>.</param>
        /// <param name="fieldOfView">Of the narrower side of the picture, rad. Decides from where the whole arm is visible.</param>
        [JSExport]
        internal static void ShowView(string view, double fieldOfView)
        {
            switch (Enum.Parse<UiText>(view))
            {
                case UiText.ViewFront:
                    Camera.MoveTo(FrontView);
                    break;
                case UiText.ViewSide:
                    Camera.MoveTo(SideView);
                    break;
                case UiText.ViewTop:
                    Camera.MoveTo(TopView);
                    break;
                case UiText.ViewFocus:
                    FocusArm(fieldOfView);
                    break;
                default:
                    Camera.MoveTo(HomeView);
                    break;
            }
        }

        private static void FocusArm(double fieldOfView)
        {
            double radius = 0.5 * (Session.Design.ArmLength + Session.Design.PayloadRadius);
            var middle = new Vector3((float)(radius * Math.Cos(Latest.Angle)), (float)(radius * Math.Sin(Latest.Angle)), 0f);
            Camera.Focus(LaboratoryModel.JointPosition + middle, (float)(1.4 * radius / Math.Sin(0.5 * fieldOfView)));
        }

        private static Model CreateModel(string name)
        {
            ArmDesign design = Session.Design;
            switch (name)
            {
                case "Room":
                    return LaboratoryModel.CreateRoom();
                case "Furniture":
                    return LaboratoryModel.CreateFurniture();
                case "TestStand":
                    return TestStandModel.Create();
                case "Board":
                    return NucleoBoardModel.Create();
                case "Led0":
                case "Led1":
                case "Led2":
                    return NucleoBoardModel.CreateLed();
                case "CentreOfMass":
                    return CentreOfMassMarkerModel.Create();
                case "Beam":
                    return ArmModel.CreateBeam((float)design.ArmLength, (float)ArmDesign.BeamHeight, (float)ArmDesign.BeamDepth);
                case "Payload":
                    return design.PayloadMass > 0.0
                        ? ArmModel.CreatePayload(
                            (float)design.PayloadRadius,
                            (float)ArmDesign.PayloadThickness,
                            design.PayloadMass.ToString("0.0 kg", CultureInfo.InvariantCulture))
                        : new Model();
                default:
                    throw new ArgumentOutOfRangeException(nameof(name), name, "No such model.");
            }
        }

        private static double[] TorquesOf(ArmDesign design) =>
            new[] { design.CreateArm().HorizontalGravityTorque, design.CreateDrive().PeakJointTorque };

        private static bool IsSame(ArmDesign one, ArmDesign other)
        {
            foreach (ArmParameter parameter in Enum.GetValues<ArmParameter>())
            {
                if (one[parameter] != other[parameter])
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The models are left-handed like Unity, the page draws right-handed.</summary>
        private static double[] ToPage(Vector3 vector) => new double[] { vector.X, vector.Y, -vector.Z };
    }
}
