using System.Globalization;
using Titan.Core;
using Titan.Geometry.Models;
using Titan.Simulation.Design;
using UnityEngine;

namespace Titan.Runtime
{
    /// <summary>
    /// The moving parts: arm, payload, centre-of-mass marker and the lamps of the controller board. It shows the state of the simulation
    /// and never changes it.
    /// </summary>
    internal sealed class RigView
    {
        private const int LedCount = 3;

        /// <summary>Luminance of a lit LED, cd/m². Bright enough to read under the laboratory lights without glaring.</summary>
        private const float LedLuminance = 900f;

        /// <summary>In front of the hub, the payload and its screw.</summary>
        private const float MarkerDepth = -0.036f;

        private static readonly int EmissiveColor = Shader.PropertyToID("_EmissiveColor");

        // LD1 green, LD2 blue, LD3 red, as on the board.
        private static readonly Color[] LedColors =
        {
            new Color(0.10f, 1.00f, 0.20f), new Color(0.10f, 0.30f, 1.00f), new Color(1.00f, 0.08f, 0.05f),
        };

        private readonly Transform _joint;
        private readonly ModelView _beam;
        private readonly ModelView _payload;
        private readonly ModelView _marker;
        private readonly MeshRenderer[] _leds = new MeshRenderer[LedCount];
        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        private ArmDesign _design;
        private double _centreOfMassDistance;
        private int _shownLeds = -1;

        public RigView(Transform parent, MaterialPalette palette)
        {
            Vector3 joint = MeshConversion.ToUnity(LaboratoryModel.JointPosition);
            _joint = new GameObject("Joint").transform;
            _joint.SetParent(parent, false);
            _joint.localPosition = joint;

            _beam = ModelView.Create("Beam", _joint, palette, new Model());
            _payload = ModelView.Create("Payload", _joint, palette, new Model());
            _marker = ModelView.Create("Centre of Mass", parent, palette, CentreOfMassMarkerModel.Create());

            ModelView board = ModelView.Create("NUCLEO-F429ZI", parent, palette, NucleoBoardModel.Create());
            board.transform.localPosition = MeshConversion.ToUnity(LaboratoryModel.BoardPosition);
            for (int i = 0; i < LedCount; i++)
            {
                ModelView led = ModelView.Create($"LD{i + 1}", board.transform, palette, NucleoBoardModel.CreateLed());
                led.transform.localPosition = MeshConversion.ToUnity(NucleoBoardModel.LedPosition(i));
                _leds[i] = led[Finish.IndicatorLight];
            }
        }

        public bool ShowsCentreOfMass
        {
            get => _marker.gameObject.activeSelf;
            set => _marker.gameObject.SetActive(value);
        }

        /// <param name="angle">Joint angle, rad.</param>
        /// <param name="leds">One bit per LED, lowest bit first.</param>
        public void Show(ArmDesign design, double angle, int leds)
        {
            ShowDesign(design);

            _joint.localRotation = Quaternion.Euler(0f, 0f, (float)Units.RadiansToDegrees(angle));

            // The marker follows the arm but stays upright, because the weight always points down.
            Vector3 centre = _joint.localRotation * new Vector3((float)_centreOfMassDistance, 0f, 0f);
            _marker.transform.localPosition = _joint.localPosition + centre + new Vector3(0f, 0f, MarkerDepth);

            ShowLeds(leds);
        }

        /// <summary>Sphere around arm and payload, for the camera.</summary>
        public (Vector3 Centre, float Radius) GetArmBounds()
        {
            float length = (float)(_design.ArmLength + _design.PayloadRadius);
            return (_joint.localPosition + _joint.localRotation * new Vector3(0.5f * length, 0f, 0f), 0.5f * length);
        }

        private void ShowDesign(ArmDesign design)
        {
            ArmDesign previous = _design;
            if (ReferenceEquals(previous, design))
            {
                return;
            }

            _design = design;
            _centreOfMassDistance = design.CreateArm().CentreOfMassDistance;
            if (previous == null || previous.ArmLength != design.ArmLength)
            {
                _beam.Show(ArmModel.CreateBeam((float)design.ArmLength, (float)ArmDesign.BeamHeight, (float)ArmDesign.BeamDepth));
                _payload.transform.localPosition = new Vector3((float)design.ArmLength, 0f, 0f);
            }

            if (previous == null || previous.PayloadMass != design.PayloadMass)
            {
                string label = design.PayloadMass.ToString("0.0 kg", CultureInfo.InvariantCulture);
                _payload.Show(design.PayloadMass > 0.0
                    ? ArmModel.CreatePayload((float)design.PayloadRadius, (float)ArmDesign.PayloadThickness, label)
                    : new Model());
            }
        }

        private void ShowLeds(int leds)
        {
            if (leds == _shownLeds)
            {
                return;
            }

            _shownLeds = leds;
            for (int i = 0; i < LedCount; i++)
            {
                bool isLit = (leds & (1 << i)) != 0;
                _properties.SetColor(EmissiveColor, isLit ? LedColors[i] * LedLuminance : Color.black);
                _leds[i].SetPropertyBlock(_properties);
            }
        }
    }
}
