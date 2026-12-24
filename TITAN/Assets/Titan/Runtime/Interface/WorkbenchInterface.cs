using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Titan.Core;
using Titan.Presentation;
using Titan.Simulation.Design;
using Titan.Simulation.Session;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UIElements;

namespace Titan.Runtime
{
    /// <summary>
    /// Connects the panels and keys to the experiment. Input only calls the session, the controller switch and the camera; whatever is
    /// shown is read back from them, so the panels can never disagree with the simulation.
    /// </summary>
    internal sealed class WorkbenchInterface
    {
        /// <summary>Numbers that change faster cannot be read, s.</summary>
        private const float TextInterval = 0.1f;

        private const string LanguageKey = "titan.language";
        private const string SelectedClass = "segment--selected";

        private static readonly double[] Speeds = { 0.1, 0.25, 0.5, 1.0, 2.0, 4.0 };

        private readonly VisualElement _root;
        private readonly WorkbenchSession _session;
        private readonly ControllerSwitch _controllers;
        private readonly OrbitCamera _camera;
        private readonly RigView _rig;

        private readonly LocalisedTexts _texts;
        private readonly ReadoutPanel _readouts;
        private readonly List<ParameterRow> _parameters = new List<ParameterRow>();
        private readonly List<(double Speed, Button Button)> _speeds = new List<(double, Button)>();
        private readonly List<(Func<Keyboard, KeyControl> Key, Action Action)> _shortcuts =
            new List<(Func<Keyboard, KeyControl>, Action)>();

        private readonly TelemetryChart[] _charts;
        private readonly Label _playText;
        private readonly VisualElement _playIcon;
        private readonly VisualElement _pauseIcon;
        private readonly Button _step;
        private readonly Label _time;
        private readonly Label _fallingBehind;
        private readonly Label _controllerState;
        private readonly Label _message;

        private ArmDesign _shownDesign;
        private long _drawnVersion = -1;
        private float _untilTexts;
        private UiText? _messageText;
        private string _messageDetail;

        public WorkbenchInterface(
            VisualElement root, WorkbenchSession session, ControllerSwitch controllers, OrbitCamera camera, RigView rig)
        {
            _root = root;
            _session = session;
            _controllers = controllers;
            _camera = camera;
            _rig = rig;

            AddParameters("mechanics", ArmParameter.ArmLength, ArmParameter.ArmMass, ArmParameter.PayloadMass, ArmParameter.StartAngle);
            AddParameters("drive", ArmParameter.MotorTorque, ArmParameter.GearRatio, ArmParameter.JointDamping);
            AddParameters("motion", ArmParameter.TargetAngle, ArmParameter.TargetSpeed);
            AddSpeeds();
            _charts = new[] { CreateAngleChart(), CreateTorqueChart() };
            foreach (TelemetryChart chart in _charts)
            {
                root.Q("charts").Add(chart);
            }

            _playText = root.Q<Label>("play-text");
            _playIcon = root.Q("play-icon");
            _pauseIcon = root.Q("pause-icon");
            _step = root.Q<Button>("step");
            _time = root.Q<Label>("time");
            _fallingBehind = root.Q<Label>("falling-behind");
            _controllerState = root.Q<Label>("controller-state");
            _message = root.Q<Label>("message");
            TransportIcons.Attach(_playIcon, TransportIcons.DrawPlay);
            TransportIcons.Attach(_pauseIcon, TransportIcons.DrawPause);
            TransportIcons.Attach(root.Q("step-icon"), TransportIcons.DrawStep);
            TransportIcons.Attach(root.Q("reset-icon"), TransportIcons.DrawReset);

            BindButtons();

            // From here on the layout is complete and its texts can be translated.
            _texts = new LocalisedTexts(root);
            _readouts = new ReadoutPanel(root, _texts);
            Language systemLanguage = Application.systemLanguage == SystemLanguage.Turkish ? Language.Turkish : Language.English;
            _texts.Show((Language)PlayerPrefs.GetInt(LanguageKey, (int)systemLanguage));
            Update(0f);
        }

        public void Update(float deltaTime)
        {
            ReadShortcuts();

            ref readonly TelemetrySample latest = ref _session.Simulation.Latest;
            if (!ReferenceEquals(_shownDesign, _session.Design))
            {
                ShowDesign(_session.Design);
            }

            if (_drawnVersion != _session.Recorder.Version)
            {
                _drawnVersion = _session.Recorder.Version;
                foreach (TelemetryChart chart in _charts)
                {
                    chart.Redraw(latest);
                }
            }

            _untilTexts -= deltaTime;
            if (_untilTexts <= 0f)
            {
                _untilTexts = TextInterval;
                ShowState(latest);
            }
        }

        private void AddParameters(string group, params ArmParameter[] parameters)
        {
            foreach (ArmParameter parameter in parameters)
            {
                var row = new ParameterRow(parameter, ChangeParameter);
                _parameters.Add(row);
                _root.Q(group).Add(row);
            }
        }

        private double ChangeParameter(ArmParameter parameter, double value)
        {
            _session.SetParameter(parameter, value);
            return _session.Design[parameter];
        }

        private void AddSpeeds()
        {
            foreach (double speed in Speeds)
            {
                var button = new Button { text = speed.ToString("0.##×", CultureInfo.InvariantCulture), focusable = false };
                button.AddToClassList("segment");
                button.clicked += () => Do(() => _session.Clock.Speed = speed);
                _speeds.Add((speed, button));
                _root.Q("speeds").Add(button);
            }
        }

        private TelemetryChart CreateAngleChart()
        {
            var chart = new TelemetryChart(
                _session.Recorder,
                UiText.Angle,
                (in TelemetrySample sample) => Units.RadiansToDegrees(sample.Angle),
                UiText.Target,
                (in TelemetrySample sample) => Units.RadiansToDegrees(sample.TargetAngle),
                "°",
                2,
                10.0);
            chart.AddToClassList("chart--angle");
            return chart;
        }

        private TelemetryChart CreateTorqueChart()
        {
            var chart = new TelemetryChart(
                _session.Recorder,
                UiText.JointTorque,
                (in TelemetrySample sample) => sample.JointTorque,
                UiText.TorqueNeeded,
                (in TelemetrySample sample) => sample.GravityTorque,
                " N·m",
                3,
                5.0);
            chart.AddToClassList("chart--torque");
            return chart;
        }

        private void BindButtons()
        {
            Bind("preset-strong-motor", () => _session.LoadDesign(ArmPresets.StrongMotor));
            Bind("preset-weak-motor", () => _session.LoadDesign(ArmPresets.WeakMotor));
            Bind("preset-geared-motor", () => _session.LoadDesign(ArmPresets.GearedMotor));
            Bind("preset-lift", () => _session.LoadDesign(ArmPresets.Lift));
            Bind("controller-local", _controllers.UseLocal);
            Bind("controller-emulated", _controllers.UseEmulated);
            Bind("language-turkish", () => ChooseLanguage(Language.Turkish));
            Bind("language-english", () => ChooseLanguage(Language.English));
            Bind("save-csv", SaveCsv);
            Bind("centre-of-mass", () => _rig.ShowsCentreOfMass = !_rig.ShowsCentreOfMass);

            // The space bar is called differently in every language. The other keys are found by what is printed on them.
            Bind("play", TogglePlay, "Space", keyboard => keyboard.spaceKey);
            Bind("step", () => _session.Clock.RequestSteps(_session.Recorder.Decimation), ".");
            Bind("reset", _session.Reset, "R");
            Bind("view-home", _camera.ShowHome, "1");
            Bind("view-front", _camera.ShowFront, "2");
            Bind("view-side", _camera.ShowSide, "3");
            Bind("view-top", _camera.ShowTop, "4");
            Bind("view-focus", FocusArm, "F");
        }

        private void Bind(string name, Action action)
        {
            var button = _root.Q<Button>(name);

            // A focused button would react to the space bar as well.
            button.focusable = false;
            button.clicked += () => Do(action);
        }

        private void Bind(string name, Action action, string key) =>
            Bind(name, action, key, keyboard => keyboard.FindKeyOnCurrentKeyboardLayout(key));

        private void Bind(string name, Action action, string keyName, Func<Keyboard, KeyControl> key)
        {
            Bind(name, action);
            _shortcuts.Add((key, action));
            var hint = new Label(keyName) { pickingMode = PickingMode.Ignore };
            hint.AddToClassList("key");
            _root.Q(name).Add(hint);
        }

        private void ReadShortcuts()
        {
            Keyboard keyboard = Keyboard.current;
            bool isTyping = _root.focusController?.focusedElement is DoubleField;
            if (keyboard == null || !keyboard.anyKey.wasPressedThisFrame || isTyping)
            {
                return;
            }

            foreach ((Func<Keyboard, KeyControl> key, Action action) in _shortcuts)
            {
                if (key(keyboard)?.wasPressedThisFrame == true)
                {
                    Do(action);
                }
            }
        }

        /// <summary>Runs an action of the player and shows the result without waiting for the next update of the texts.</summary>
        private void Do(Action action)
        {
            action();
            _untilTexts = 0f;
        }

        private void TogglePlay()
        {
            if (_session.Clock.IsPlaying)
            {
                _session.Clock.Pause();
            }
            else
            {
                _session.Clock.Play();
            }
        }

        private void FocusArm()
        {
            (Vector3 centre, float radius) = _rig.GetArmBounds();
            _camera.Focus(centre, radius);
        }

        private void ChooseLanguage(Language language)
        {
            _texts.Show(language);
            PlayerPrefs.SetInt(LanguageKey, (int)language);
        }

        private void SaveCsv()
        {
            try
            {
                string folder = Path.Combine(Application.persistentDataPath, "Telemetry");
                Directory.CreateDirectory(folder);
                string time = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
                string path = Path.Combine(folder, $"titan_{time}.csv");
                using (var writer = new StreamWriter(path))
                {
                    TelemetryCsv.Write(_session.Recorder, writer);
                }

                ShowMessage(UiText.CsvSaved, path);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                ShowMessage(UiText.CsvFailed, exception.Message);
            }
        }

        private void ShowMessage(UiText text, string detail)
        {
            _messageText = text;
            _messageDetail = detail;
        }

        private void ShowDesign(ArmDesign design)
        {
            _shownDesign = design;
            foreach (ParameterRow parameter in _parameters)
            {
                parameter.Show(design);
            }

            _readouts.ShowDesign(design);
        }

        private void ShowState(in TelemetrySample latest)
        {
            bool isPlaying = _session.Clock.IsPlaying;
            _playText.text = _texts[isPlaying ? UiText.Pause : UiText.Play];
            _playIcon.style.display = isPlaying ? DisplayStyle.None : DisplayStyle.Flex;
            _pauseIcon.style.display = isPlaying ? DisplayStyle.Flex : DisplayStyle.None;
            _step.SetEnabled(!isPlaying);
            _time.text = $"{NumberText.Of(latest.Time, 2)} s";
            _fallingBehind.visible = _session.Clock.IsFallingBehind;
            foreach ((double speed, Button button) in _speeds)
            {
                button.EnableInClassList(SelectedClass, speed == _session.Clock.Speed);
            }

            bool isEmulated = _controllers.State == ControllerState.Emulated || _controllers.State == ControllerState.Starting;
            Select("controller-local", !isEmulated);
            Select("controller-emulated", isEmulated);
            Select("language-turkish", _texts.Language == Language.Turkish);
            Select("language-english", _texts.Language == Language.English);
            Select("centre-of-mass", _rig.ShowsCentreOfMass);

            _controllerState.text = DescribeController();
            _message.text = _messageText.HasValue ? string.Format(_texts[_messageText.Value], _messageDetail) : string.Empty;

            _readouts.ShowSample(latest);
            foreach (TelemetryChart chart in _charts)
            {
                chart.ShowValues(latest);
            }
        }

        private void Select(string name, bool isSelected) => _root.Q(name).EnableInClassList(SelectedClass, isSelected);

        private string DescribeController()
        {
            switch (_controllers.State)
            {
                case ControllerState.Starting:
                    return _texts[UiText.ControllerStarting];
                case ControllerState.Emulated:
                    return string.Format(_texts[UiText.ControllerEmulated], _controllers.FirmwareName ?? "…");
                case ControllerState.RenodeMissing:
                    return _texts[UiText.RenodeMissing];
                case ControllerState.Failed:
                    // The rest of the message is the log of the emulator. It is in the console.
                    return string.Format(_texts[UiText.EmulatorFailed], _controllers.Error.Split('\n')[0]);
                default:
                    return _texts[UiText.ControllerLocal];
            }
        }
    }
}
