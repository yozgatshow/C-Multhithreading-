using System;
using Titan.Simulation.Design;
using Titan.Simulation.Mechanics;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Titan.Runtime
{
    /// <summary>
    /// The arm as a tree of articulation bodies: fixed base → revolute joint → arm → fixed joint → payload.
    /// PhysX solves the tree in joint coordinates, so the joint cannot drift apart however heavy the payload is.
    /// The arm lies along +X at angle zero and turns about +Z; positive angles and torques lift it.
    /// </summary>
    internal sealed class ArticulationJointPlant : IJointPlant, IDisposable
    {
        /// <summary>rad/s. Far above anything the rig reaches; Unity's defaults are low enough to clip a fast swing.</summary>
        private const float SpeedLimit = 1e4f;

        // The axis of a revolute joint is the X axis of its anchors. This turns it onto Z.
        private static readonly Quaternion AxisAlongZ = Quaternion.FromToRotation(Vector3.right, Vector3.forward);

        private readonly SingleAxisArm _formula;
        private readonly PhysicsScene _physics;
        private readonly GameObject _base;
        private readonly ArticulationBody _arm;
        private ContinuousAngle _angle;

        public ArticulationJointPlant(ArmDesign design, Scene scene)
        {
            _formula = design.CreateArm();
            _physics = scene.GetPhysicsScene();

            // The base has to be in its final scene before it gets a body, because a body joins the physics scene of its object.
            _base = new GameObject("Base");
            SceneManager.MoveGameObjectToScene(_base, scene);
            ArticulationBody root = _base.AddComponent<ArticulationBody>();
            root.immovable = true;
            root.sleepThreshold = 0f;
            root.solverIterations = 6;
            root.solverVelocityIterations = 1;

            _arm = AddBody("Arm", _base.transform, 0.0, design.ArmBody);
            _arm.jointType = ArticulationJointType.RevoluteJoint;
            _arm.anchorRotation = AxisAlongZ;
            _arm.parentAnchorRotation = AxisAlongZ;
            _arm.twistLock = ArticulationDofLock.FreeMotion;
            _arm.maxJointVelocity = SpeedLimit;

            if (design.PayloadMass > 0.0)
            {
                ArticulationBody payload = AddBody("Payload", _arm.transform, design.ArmLength, design.PayloadBody);
                payload.jointType = ArticulationJointType.FixedJoint;
            }

            // Unity does not document whether a joint has its state before the first physics step. A step too short to move anything
            // settles the question; Reset sets the state afterwards.
            _physics.Simulate(1e-6f);
            if (_arm.dofCount != 1)
            {
                throw new InvalidOperationException($"The arm has {_arm.dofCount} degrees of freedom instead of 1.");
            }
        }

        public double Angle => _angle.Value;

        public double Velocity { get; private set; }

        public double Inertia => _formula.Inertia;

        /// <summary>From the closed-form model, so that the interface can show it next to the result of PhysX.</summary>
        public double GravityTorque => _formula.GravityTorque(Angle);

        public void Step(double jointTorque, double deltaTime)
        {
            // A motor in the joint also pushes back on the base. The base is fixed, so that reaction changes nothing here.
            // Once robots move freely, both bodies need their half.
            _arm.AddTorque(new Vector3(0f, 0f, (float)jointTorque));
            _physics.Simulate((float)deltaTime);
            _angle.Follow(_arm.jointPosition[0]);
            Velocity = _arm.jointVelocity[0];
        }

        public void Reset(double angle)
        {
            _arm.jointPosition = new ArticulationReducedSpace((float)angle);
            _arm.jointVelocity = new ArticulationReducedSpace(0f);
            _angle = new ContinuousAngle(angle);
            Velocity = 0.0;
        }

        public void Dispose()
        {
            // Destroying takes effect at the end of the frame. Until then the old bodies must not take part in the simulation.
            _base.SetActive(false);
            Object.Destroy(_base);
        }

        private static ArticulationBody AddBody(string name, Transform parent, double x, in MassProperties mass)
        {
            var position = new Vector3((float)x, 0f, 0f);
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;

            ArticulationBody body = part.AddComponent<ArticulationBody>();
            body.matchAnchors = false;
            body.anchorPosition = Vector3.zero;
            body.parentAnchorPosition = position;

            // Mass, centre and inertia come from the design. There are no colliders Unity could derive them from.
            body.mass = (float)mass.Mass;
            body.automaticCenterOfMass = false;
            body.centerOfMass = new Vector3((float)mass.CentreX, 0f, 0f);
            body.automaticInertiaTensor = false;
            body.inertiaTensor = new Vector3((float)mass.InertiaX, (float)mass.InertiaY, (float)mass.InertiaZ);
            body.inertiaTensorRotation = Quaternion.identity;

            // Unity adds a little damping and friction by default. All losses belong to the motor and gearbox model.
            body.linearDamping = 0f;
            body.angularDamping = 0f;
            body.jointFriction = 0f;
            body.maxAngularVelocity = SpeedLimit;
            return body;
        }
    }
}
