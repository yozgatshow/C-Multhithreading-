using System;
using Titan.Emulation;
using Titan.Simulation.Control;
using Titan.Simulation.Design;
using Titan.Simulation.Session;
using UnityEngine;
using UnityEngine.UIElements;

namespace Titan.Runtime
{
    /// <summary>
    /// Builds the single-axis test rig when the scene starts and runs it. This is the only component in the scene and the only place that
    /// knows all parts; they receive what they need from here.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class Workbench : MonoBehaviour
    {
        [SerializeField] private MaterialPalette _palette;

        private ArticulationRig _rig;
        private ControllerSwitch _controllers;
        private RigView _view;
        private OrbitCamera _camera;
        private WorkbenchInterface _interface;

        internal WorkbenchSession Session { get; private set; }

        // Not Awake: the document creates its elements when it is enabled.
        private void Start()
        {
            var controller = new LocalJointController(JointSimulation.DefaultTimeStep);
            _rig = new ArticulationRig();
            Session = new WorkbenchSession(_rig.Build, controller, ArmPresets.StrongMotor);
            _controllers = new ControllerSwitch(Session, controller);

            Laboratory.Build(transform, _palette);
            _view = new RigView(transform, _palette);
            ShowRig();

            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            _camera = new OrbitCamera(transform, root.Q("viewport"));
            _interface = new WorkbenchInterface(root, Session, _controllers, _camera, _view);
        }

        private void Update()
        {
            try
            {
                Session.Advance(Time.deltaTime);
            }
            catch (EmulationException exception)
            {
                _controllers.Fail(exception);
            }

            ShowRig();
            _interface.Update(Time.unscaledDeltaTime);
            _camera.Update(Time.unscaledDeltaTime);
        }

        private void OnDestroy()
        {
            _controllers?.Dispose();
            _rig?.Dispose();
        }

        private void ShowRig()
        {
            ref readonly TelemetrySample sample = ref Session.Simulation.Latest;
            _view.Show(Session.Design, sample.Angle, _controllers.GetLeds(sample));
        }
    }
}
