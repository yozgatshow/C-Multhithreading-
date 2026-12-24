using System;
using Titan.Presentation;
using Titan.Simulation.Design;
using UnityEngine.UIElements;

namespace Titan.Runtime
{
    /// <summary>One value of the design: its name, a field for exact numbers, the unit and a slider.</summary>
    internal sealed class ParameterRow : VisualElement
    {
        private readonly ArmParameter _parameter;
        private readonly Func<ArmParameter, double, double> _change;
        private readonly DoubleField _field;
        private readonly Slider _slider;

        /// <param name="change">Applies a new value and returns the one that was accepted.</param>
        public ParameterRow(ArmParameter parameter, Func<ArmParameter, double, double> change)
        {
            _parameter = parameter;
            _change = change;
            ArmParameterInfo info = ArmParameterInfo.Of(parameter);

            var name = new Label(LocalisedTexts.NameOf((UiText)Enum.Parse(typeof(UiText), parameter.ToString())));
            name.AddToClassList("parameter__name");
            _field = new DoubleField { isDelayed = true, formatString = "0.###" };
            _field.AddToClassList("parameter__field");
            _field.RegisterValueChangedCallback(e => Change(e.newValue));
            var unit = new Label(info.Unit);
            unit.AddToClassList("parameter__unit");

            var head = new VisualElement();
            head.AddToClassList("parameter__head");
            head.Add(name);
            head.Add(_field);
            head.Add(unit);

            _slider = new Slider((float)info.Minimum, (float)info.Maximum);
            _slider.AddToClassList("parameter__slider");
            _slider.RegisterValueChangedCallback(e => Change(Math.Round(Math.Round(e.newValue / info.Step) * info.Step, 6)));

            AddToClassList("parameter");
            Add(head);
            Add(_slider);
        }

        public void Show(ArmDesign design) => Show(design[_parameter]);

        private void Change(double value)
        {
            // Somebody may type 0/0. Then the field goes back to the last valid number.
            Show(double.IsNaN(value) ? _slider.value : _change(_parameter, value));
        }

        private void Show(double value)
        {
            _field.SetValueWithoutNotify(value);
            _slider.SetValueWithoutNotify((float)value);
        }
    }
}
