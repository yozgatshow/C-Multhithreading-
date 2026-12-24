using System;
using Titan.Simulation.Design;
using Titan.Simulation.Mechanics;
using UnityEngine.SceneManagement;

namespace Titan.Runtime
{
    /// <summary>
    /// Builds designs as PhysX articulations inside a physics scene of their own. Nothing but the simulation steps that scene, always
    /// with the same fixed step, so neither the frame rate nor other objects of the game can influence the experiment.
    /// </summary>
    public sealed class ArticulationRig : IDisposable
    {
        private static int s_createdCount;

        private readonly Scene _scene;
        private ArticulationJointPlant _plant;

        public ArticulationRig()
        {
            // Unity refuses two scenes with the same name, and a disposed rig takes a moment to unload.
            _scene = SceneManager.CreateScene(
                $"Articulation Rig {++s_createdCount}", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        }

        /// <summary>Builds the mechanism of a design. It replaces the previous one.</summary>
        public IJointPlant Build(ArmDesign design)
        {
            _plant?.Dispose();
            _plant = new ArticulationJointPlant(design, _scene);
            return _plant;
        }

        public void Dispose()
        {
            if (_scene.isLoaded)
            {
                SceneManager.UnloadSceneAsync(_scene);
            }
        }
    }
}
