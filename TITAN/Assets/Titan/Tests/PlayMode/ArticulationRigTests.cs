using System.Collections;
using NUnit.Framework;
using Titan.Runtime;
using Titan.Simulation.Design;
using Titan.Simulation.Mechanics;
using UnityEngine;
using UnityEngine.TestTools;

namespace Titan.Tests
{
    /// <summary>Runs the experiments of <see cref="JointPlantTests"/> on Unity's articulation bodies.</summary>
    [Category("PhysicsValidation")]
    public sealed class ArticulationRigTests : JointPlantTests
    {
        private ArticulationRig _rig;

        [SetUp]
        public void CreateRig() => _rig = new ArticulationRig();

        [TearDown]
        public void DisposeRig() => _rig.Dispose();

        /// <summary>If the physics of the game stepped the rig too, the arm would fall by about 24° while this test waits.</summary>
        [UnityTest]
        public IEnumerator RunningGame_DoesNotMoveTheRig()
        {
            IJointPlant plant = Build(ArmDesign.Default);
            plant.Reset(0.0);
            yield return new WaitForSeconds(0.2f);
            plant.Step(0.0, TimeStep);
            Assert.That(plant.Angle, Is.EqualTo(0.0).Within(1e-4));
        }

        protected override IJointPlant Build(ArmDesign design) => _rig.Build(design);
    }
}
