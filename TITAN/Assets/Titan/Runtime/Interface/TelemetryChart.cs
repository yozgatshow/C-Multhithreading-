using System;
using System.Globalization;
using Titan.Presentation;
using Titan.Simulation.Session;
using UnityEngine;
using UnityEngine.UIElements;

namespace Titan.Runtime
{
    /// <summary>Takes one value out of a sample, in the unit of the chart.</summary>
    internal delegate double SampleReader(in TelemetrySample sample);

    /// <summary>
    /// The last ten seconds of a signal, together with the value it should have. Pointing at the chart shows the numbers of that moment.
    /// Colours come from the style sheet: lines from their entry in the legend, the grid from the plot.
    /// </summary>
    internal sealed class TelemetryChart : VisualElement
    {
        /// <summary>Length of the time axis, s.</summary>
        private const double TimeSpan = 10.0;

        /// <summary>Distance between two labels of the time axis, s.</summary>
        private const double TimeStep = 2.0;

        private const int MaxIntervals = 5;
        private const float SignalWidth = 2f;
        private const float ReferenceWidth = 1.5f;
        private const float DotRadius = 4f;

        private readonly TelemetryRecorder _recorder;
        private readonly SampleReader _signal;
        private readonly SampleReader _reference;
        private readonly double _smallestSpan;
        private readonly string _unit;
        private readonly int _decimals;

        private readonly VisualElement _signalKey;
        private readonly VisualElement _referenceKey;
        private readonly Label _signalValue;
        private readonly Label _referenceValue;
        private readonly Label _pointedTimeText;
        private readonly VisualElement _plot;
        private readonly Label[] _valueTicks = new Label[MaxIntervals + 1];
        private readonly Label[] _timeTicks = new Label[(int)(TimeSpan / TimeStep) + 1];

        private ChartScale _scale;
        private double _start;
        private long _firstTimeTick = -1;
        private float _pointer = float.NaN;

        /// <param name="unit">Follows the number directly, so it brings its own space if it needs one.</param>
        /// <param name="smallestSpan">The value axis never shows less than this, so that a resting signal looks at rest.</param>
        public TelemetryChart(
            TelemetryRecorder recorder,
            UiText signalName,
            SampleReader signal,
            UiText referenceName,
            SampleReader reference,
            string unit,
            int decimals,
            double smallestSpan)
        {
            _recorder = recorder;
            _signal = signal;
            _reference = reference;
            _unit = unit;
            _decimals = decimals;
            _smallestSpan = smallestSpan;
            AddToClassList("chart");

            var legend = new VisualElement();
            legend.AddToClassList("chart__legend");
            (_signalKey, _signalValue) = AddLegendEntry(legend, signalName, "chart__key--signal", false);
            (_referenceKey, _referenceValue) = AddLegendEntry(legend, referenceName, "chart__key--reference", true);
            _pointedTimeText = new Label();
            _pointedTimeText.AddToClassList("chart__time");
            legend.Add(_pointedTimeText);
            Add(legend);

            _plot = new VisualElement();
            _plot.AddToClassList("chart__plot");
            _plot.generateVisualContent += context => Draw(context.painter2D);
            _plot.RegisterCallback<GeometryChangedEvent>(_ => FitTimeAxis());
            _plot.RegisterCallback<PointerMoveEvent>(e => Point(e.localPosition.x));
            _plot.RegisterCallback<PointerLeaveEvent>(_ => Point(float.NaN));
            AddTicks(_valueTicks, "chart__tick--value");
            AddTicks(_timeTicks, "chart__tick--time");
            Add(_plot);
        }

        private float Width => _plot.contentRect.width;

        private float Height => _plot.contentRect.height;

        /// <summary>Moves the chart on to the newest sample. Fast enough for every frame.</summary>
        public void Redraw(in TelemetrySample latest)
        {
            _start = Math.Max(0.0, latest.Time - TimeSpan);
            FitValueAxis(latest);
            FitTimeAxis();
            _plot.MarkDirtyRepaint();
        }

        /// <summary>Updates the numbers in the legend: those under the pointer, otherwise the newest ones.</summary>
        public void ShowValues(in TelemetrySample latest)
        {
            int pointed = FindPointedSample();
            ref readonly TelemetrySample shown = ref latest;
            if (pointed >= 0)
            {
                shown = ref _recorder[pointed];
            }

            _signalValue.text = $"{NumberText.Of(_signal(shown), _decimals)}{_unit}";
            _referenceValue.text = $"{NumberText.Of(_reference(shown), _decimals)}{_unit}";
            _pointedTimeText.text = pointed >= 0 ? $"{NumberText.Of(shown.Time, 2)} s" : string.Empty;
        }

        private static (VisualElement Key, Label Value) AddLegendEntry(VisualElement legend, UiText text, string keyClass, bool isDashed)
        {
            var key = new VisualElement();
            key.AddToClassList("chart__key");
            key.AddToClassList(keyClass);
            key.generateVisualContent += context =>
            {
                Painter2D painter = context.painter2D;
                PreparePen(painter, key, isDashed);
                float middle = 0.5f * key.contentRect.height;
                painter.BeginPath();
                painter.MoveTo(new Vector2(0f, middle));
                painter.LineTo(new Vector2(key.contentRect.width, middle));
                painter.Stroke();
            };
            var name = new Label(LocalisedTexts.NameOf(text));
            name.AddToClassList("chart__name");
            var value = new Label();
            value.AddToClassList("chart__value");
            legend.Add(key);
            legend.Add(name);
            legend.Add(value);
            return (key, value);
        }

        private static void PreparePen(Painter2D painter, VisualElement key, bool isDashed)
        {
            painter.strokeColor = key.resolvedStyle.color;
            painter.lineWidth = isDashed ? ReferenceWidth : SignalWidth;
            painter.SetDashPattern(isDashed ? 5f : 0f, isDashed ? 3f : 0f);
        }

        private void AddTicks(Label[] ticks, string className)
        {
            for (int i = 0; i < ticks.Length; i++)
            {
                ticks[i] = new Label { pickingMode = PickingMode.Ignore };
                ticks[i].AddToClassList("chart__tick");
                ticks[i].AddToClassList(className);
                _plot.Add(ticks[i]);
            }
        }

        private void FitValueAxis(in TelemetrySample latest)
        {
            double lowest = Math.Min(_signal(latest), _reference(latest));
            double highest = Math.Max(_signal(latest), _reference(latest));
            for (int i = 0; i < _recorder.Count; i++)
            {
                ref readonly TelemetrySample sample = ref _recorder[i];
                double signal = _signal(sample);
                double reference = _reference(sample);
                lowest = Math.Min(lowest, Math.Min(signal, reference));
                highest = Math.Max(highest, Math.Max(signal, reference));
            }

            ChartScale scale = ChartScale.Cover(lowest, highest, _smallestSpan, MaxIntervals);
            if (scale.Minimum == _scale.Minimum && scale.Step == _scale.Step && scale.Intervals == _scale.Intervals)
            {
                return;
            }

            _scale = scale;
            for (int i = 0; i < _valueTicks.Length; i++)
            {
                bool isUsed = i <= scale.Intervals;
                _valueTicks[i].style.display = isUsed ? DisplayStyle.Flex : DisplayStyle.None;
                if (isUsed)
                {
                    _valueTicks[i].text = scale.Label(i);
                    _valueTicks[i].style.top = Length.Percent(100f * (1f - (float)scale.Position(scale.Tick(i))));
                }
            }
        }

        private void FitTimeAxis()
        {
            // The labels are placed in pixels. Before the first layout there are none, and the size of the plot is not a number.
            if (!(Width > 0f))
            {
                return;
            }

            var first = (long)Math.Ceiling(_start / TimeStep - 1e-9);
            for (int i = 0; i < _timeTicks.Length; i++)
            {
                double time = (first + i) * TimeStep;
                Label tick = _timeTicks[i];
                tick.visible = time <= _start + TimeSpan + 1e-9;
                tick.style.translate = new Translate(GetX(time), 0f);
                if (first != _firstTimeTick)
                {
                    tick.text = time.ToString("0 s", CultureInfo.InvariantCulture);
                }
            }

            _firstTimeTick = first;
        }

        private void Draw(Painter2D painter)
        {
            DrawGrid(painter);
            if (_recorder.Count == 0)
            {
                return;
            }

            DrawLine(painter, _reference, _referenceKey, true);
            DrawLine(painter, _signal, _signalKey, false);
            DrawDot(painter, _recorder.Count - 1);

            int pointed = FindPointedSample();
            if (pointed >= 0)
            {
                painter.strokeColor = _referenceKey.resolvedStyle.color;
                painter.lineWidth = 1f;
                float x = GetX(_recorder[pointed].Time);
                painter.BeginPath();
                painter.MoveTo(new Vector2(x, 0f));
                painter.LineTo(new Vector2(x, Height));
                painter.Stroke();
                DrawDot(painter, pointed);
            }
        }

        private void DrawGrid(Painter2D painter)
        {
            painter.strokeColor = _plot.resolvedStyle.color;
            painter.lineWidth = 1f;
            painter.SetDashPattern(0f, 0f);
            for (int i = 0; i <= _scale.Intervals; i++)
            {
                float y = GetY(_scale.Tick(i));
                painter.BeginPath();
                painter.MoveTo(new Vector2(0f, y));
                painter.LineTo(new Vector2(Width, y));
                painter.Stroke();
            }
        }

        private void DrawLine(Painter2D painter, SampleReader read, VisualElement key, bool isDashed)
        {
            PreparePen(painter, key, isDashed);
            painter.BeginPath();
            for (int i = 0; i < _recorder.Count; i++)
            {
                ref readonly TelemetrySample sample = ref _recorder[i];
                var point = new Vector2(GetX(sample.Time), GetY(read(sample)));
                if (i == 0)
                {
                    painter.MoveTo(point);
                }
                else
                {
                    painter.LineTo(point);
                }
            }

            painter.Stroke();
            painter.SetDashPattern(0f, 0f);
        }

        /// <summary>Marks the signal at one sample. A rim in the colour of the background sets the dot apart from the lines.</summary>
        private void DrawDot(Painter2D painter, int index)
        {
            ref readonly TelemetrySample sample = ref _recorder[index];
            var centre = new Vector2(GetX(sample.Time), GetY(_signal(sample)));
            FillCircle(painter, centre, DotRadius + 2f, _plot.resolvedStyle.backgroundColor);
            FillCircle(painter, centre, DotRadius, _signalKey.resolvedStyle.color);
        }

        private static void FillCircle(Painter2D painter, Vector2 centre, float radius, Color color)
        {
            painter.fillColor = color;
            painter.BeginPath();
            painter.Arc(centre, radius, 0f, 360f);
            painter.Fill();
        }

        private void Point(float x)
        {
            _pointer = x;
            _plot.MarkDirtyRepaint();
        }

        /// <summary>Index of the sample under the pointer, or −1.</summary>
        private int FindPointedSample()
        {
            if (float.IsNaN(_pointer) || _recorder.Count == 0)
            {
                return -1;
            }

            // The samples are evenly spaced, so the index follows from the time.
            double time = _start + _pointer / Width * TimeSpan;
            double first = _recorder[0].Time;
            double last = _recorder[_recorder.Count - 1].Time;
            double position = last > first ? (time - first) / (last - first) : 0.0;
            return (int)Math.Round(Math.Max(0.0, Math.Min(1.0, position)) * (_recorder.Count - 1));
        }

        private float GetX(double time) => (float)((time - _start) / TimeSpan) * Width;

        private float GetY(double value) => (1f - (float)_scale.Position(value)) * Height;
    }
}
