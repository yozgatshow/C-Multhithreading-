using Titan.Geometry.Models;
using Titan.Presentation;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.UIElements;

namespace Titan.Runtime
{
    /// <summary>
    /// The camera of the player. Drag to turn, drag with the middle button or Shift to move, scroll to zoom.
    /// It listens to the element behind the panels, so using a panel never moves the view.
    /// </summary>
    internal sealed class OrbitCamera
    {
        /// <summary>Vertical field of view, degrees. A long lens shows angles and lengths with little distortion.</summary>
        private const float FieldOfView = 35f;

        private const float DegreesPerPixel = 0.25f;

        /// <summary>One notch of the wheel.</summary>
        private const float WheelNotch = 3f;

        private const int LeftButton = 0;
        private const int RightButton = 1;
        private const int MiddleButton = 2;

        // The panels cover more of the lower edge than of the upper one. Looking a little below the joint puts it in the free area.
        private static readonly OrbitPose Home = new OrbitPose(new System.Numerics.Vector3(0.20f, 1.06f, 0.05f), 24f, 14f, 2.5f);
        private static readonly OrbitPose Front = new OrbitPose(new System.Numerics.Vector3(0.10f, 1.09f, 0f), 0f, 0f, 2.3f);
        private static readonly OrbitPose Side = new OrbitPose(new System.Numerics.Vector3(0.00f, 1.09f, 0f), 90f, 0f, 2.3f);
        private static readonly OrbitPose Top = new OrbitPose(new System.Numerics.Vector3(0.20f, 1.10f, 0f), 0f, 90f, 2.0f);

        private readonly Transform _transform;
        private readonly VisualElement _viewport;
        private readonly OrbitView _view;
        private bool _isPanning;

        public OrbitCamera(Transform parent, VisualElement viewport)
        {
            _viewport = viewport;
            _view = new OrbitView(
                Home,
                new System.Numerics.Vector3(LaboratoryModel.RoomLeft + 0.3f, 0.1f, LaboratoryModel.RoomFront + 0.3f),
                new System.Numerics.Vector3(
                    LaboratoryModel.RoomRight - 0.3f, LaboratoryModel.RoomHeight - 0.6f, LaboratoryModel.RoomBack - 0.2f));

            var cameraObject = new GameObject("Camera") { tag = "MainCamera" };
            _transform = cameraObject.transform;
            _transform.SetParent(parent, false);
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = FieldOfView;
            camera.nearClipPlane = 0.03f;
            camera.farClipPlane = 30f;
            cameraObject.AddComponent<AudioListener>();
            var settings = cameraObject.AddComponent<HDAdditionalCameraData>();
            settings.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            settings.TAAQuality = HDAdditionalCameraData.TAAQualityLevel.High;

            viewport.RegisterCallback<PointerDownEvent>(OnPointerDown);
            viewport.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            viewport.RegisterCallback<PointerUpEvent>(e => _viewport.ReleasePointer(e.pointerId));
            viewport.RegisterCallback<WheelEvent>(e => _view.Zoom(-e.delta.y / WheelNotch));
            Update(0f);
        }

        public void ShowHome() => _view.MoveTo(Home);

        public void ShowFront() => _view.MoveTo(Front);

        public void ShowSide() => _view.MoveTo(Side);

        public void ShowTop() => _view.MoveTo(Top);

        /// <summary>Fills the view with an object without turning the camera.</summary>
        public void Focus(Vector3 centre, float radius)
        {
            float distance = radius / Mathf.Sin(0.5f * FieldOfView * Mathf.Deg2Rad) * 1.4f;
            _view.Focus(new System.Numerics.Vector3(centre.x, centre.y, centre.z), distance);
        }

        public void Update(float deltaTime)
        {
            _view.Update(deltaTime);
            _transform.SetLocalPositionAndRotation(
                MeshConversion.ToUnity(_view.Position), Quaternion.Euler(_view.Pitch, _view.Yaw, 0f));
        }

        private void OnPointerDown(PointerDownEvent e)
        {
            if (e.button != LeftButton && e.button != RightButton && e.button != MiddleButton)
            {
                return;
            }

            _isPanning = e.button == MiddleButton || e.shiftKey;
            _viewport.CapturePointer(e.pointerId);
        }

        private void OnPointerMove(PointerMoveEvent e)
        {
            if (!_viewport.HasPointerCapture(e.pointerId))
            {
                return;
            }

            if (_isPanning)
            {
                // The point under the pointer stays under it.
                float metresPerPixel =
                    2f * _view.Distance * Mathf.Tan(0.5f * FieldOfView * Mathf.Deg2Rad) / _viewport.layout.height;
                _view.Pan(-e.deltaPosition.x * metresPerPixel, e.deltaPosition.y * metresPerPixel);
            }
            else
            {
                _view.Orbit(e.deltaPosition.x * DegreesPerPixel, e.deltaPosition.y * DegreesPerPixel);
            }
        }
    }
}
