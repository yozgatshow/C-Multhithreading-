using Titan.Core;
using Titan.Presentation;
using Titan.Simulation.Design;
using Titan.Simulation.Electrical;
using Titan.Simulation.Mechanics;
using Titan.Simulation.Session;
using UnityEngine.UIElements;

namespace Titan.Runtime
{
    /// <summary>
    /// The numbers on the right. Results of the simulation, values from formulas and estimates of the controller stand in groups of their
    /// own, because they come from different sources and may disagree.
    /// </summary>
    internal sealed class ReadoutPanel
    {
        private static readonly UiText[] ConditionTexts =
        {
            UiText.ConditionReady, UiText.ConditionMoving, UiText.ConditionHolding, UiText.ConditionOverloaded, UiText.ConditionFault,
        };

        private readonly LocalisedTexts _texts;
        private readonly VisualElement _conditionLamp;
        private readonly Label _condition;

        private readonly Label _angle;
        private readonly Label _velocity;
        private readonly Label _jointTorque;
        private readonly Label _current;
        private readonly Label _voltage;
        private readonly Label _electricalPower;
        private readonly Label _windingTemperature;

        private readonly Label _torqueNeededLevel;
        private readonly Label _torqueNeeded;
        private readonly Label _torqueAvailable;
        private readonly Label _noLoadSpeed;
        private readonly Label _centreOfMassDistance;
        private readonly Label _inertia;

        private readonly Label _estimatedAngle;
        private readonly Label _estimatedVelocity;
        private readonly Label _measuredCurrent;

        private string _lampClass;

        public ReadoutPanel(VisualElement root, LocalisedTexts texts)
        {
            _texts = texts;
            _conditionLamp = root.Q("condition-lamp");
            _condition = root.Q<Label>("condition");

            _angle = root.Q<Label>("angle");
            _velocity = root.Q<Label>("velocity");
            _jointTorque = root.Q<Label>("joint-torque");
            _current = root.Q<Label>("current");
            _voltage = root.Q<Label>("voltage");
            _electricalPower = root.Q<Label>("electrical-power");
            _windingTemperature = root.Q<Label>("winding-temperature");

            _torqueNeededLevel = root.Q<Label>("torque-needed-level");
            _torqueNeeded = root.Q<Label>("torque-needed");
            _torqueAvailable = root.Q<Label>("torque-available");
            _noLoadSpeed = root.Q<Label>("no-load-speed");
            _centreOfMassDistance = root.Q<Label>("centre-of-mass-distance");
            _inertia = root.Q<Label>("inertia");

            _estimatedAngle = root.Q<Label>("estimated-angle");
            _estimatedVelocity = root.Q<Label>("estimated-velocity");
            _measuredCurrent = root.Q<Label>("measured-current");
        }

        /// <summary>Values that only change with the design.</summary>
        public void ShowDesign(ArmDesign design)
        {
            SingleAxisArm arm = design.CreateArm();
            GearedMotor drive = design.CreateDrive();
            _torqueNeededLevel.text = NumberText.Of(arm.HorizontalGravityTorque, 4);
            _torqueAvailable.text = NumberText.Of(drive.PeakJointTorque, 2);
            _noLoadSpeed.text = NumberText.Of(Units.RadiansToDegrees(drive.NoLoadJointSpeed), 1);
            _centreOfMassDistance.text = NumberText.Of(arm.CentreOfMassDistance, 3);
            _inertia.text = NumberText.Of(arm.Inertia, 4);
        }

        public void ShowSample(in TelemetrySample sample)
        {
            JointCondition condition = JointConditions.Of(sample);
            _condition.text = _texts[ConditionTexts[(int)condition]];
            ShowLamp("condition__lamp--" + condition.ToString().ToLowerInvariant());

            _angle.text = NumberText.Of(Units.RadiansToDegrees(sample.Angle), 2);
            _velocity.text = NumberText.Of(Units.RadiansToDegrees(sample.Velocity), 1);
            _jointTorque.text = NumberText.Of(sample.JointTorque, 3);
            _current.text = NumberText.Of(sample.Current, 2);
            _voltage.text = NumberText.Of(sample.Voltage, 2);
            _electricalPower.text = NumberText.Of(sample.ElectricalPower, 1);
            _windingTemperature.text = NumberText.Of(sample.WindingTemperature, 1);

            _torqueNeeded.text = NumberText.Of(sample.GravityTorque, 4);

            _estimatedAngle.text = NumberText.Of(Units.RadiansToDegrees(sample.EstimatedAngle), 2);
            _estimatedVelocity.text = NumberText.Of(Units.RadiansToDegrees(sample.EstimatedVelocity), 1);
            _measuredCurrent.text = NumberText.Of(sample.MeasuredCurrent, 2);
        }

        private void ShowLamp(string className)
        {
            if (className == _lampClass)
            {
                return;
            }

            _conditionLamp.RemoveFromClassList(_lampClass);
            _conditionLamp.AddToClassList(className);
            _lampClass = className;
        }
    }
}
