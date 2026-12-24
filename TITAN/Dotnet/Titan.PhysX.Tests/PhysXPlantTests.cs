using System.Diagnostics;
using NUnit.Framework;
using Titan.Simulation.Design;
using Titan.Simulation.Mechanics;
using Titan.Simulation.Session;
using Titan.Tests;

namespace Titan.PhysX.Tests
{
    /// <summary>
    /// Runs the experiments of <see cref="JointPlantTests"/> on the solver family Unity uses, without Unity. A pass means that the
    /// modelling choices hold in PhysX 4.1.
    /// </summary>
    [Category("PhysX")]
    public sealed class PhysXPlantTests : JointPlantTests
    {
        private PhysXArmPlant _plant;

        [OneTimeSetUp]
        public void RequireLibrary() => PhysXArmPlant.RequireLibrary();

        [TearDown]
        public void DisposePlant()
        {
            _plant?.Dispose();
            _plant = null;
        }

        [Test]
        [Explicit("Measures speed; the result depends on the computer.")]
        public void Speed()
        {
            const int Steps = 20_000;
            JointSimulation simulation = Start(ArmDesign.Default, Build(ArmDesign.Default), 0.0);
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < Steps; i++)
            {
                simulation.Step();
            }

            TestContext.WriteLine($"{watch.Elapsed.TotalMilliseconds * 1000.0 / Steps:F1} µs per step with motor and controller");
        }

        protected override IJointPlant Build(ArmDesign design)
        {
            _plant?.Dispose();
            _plant = new PhysXArmPlant(design);
            return _plant;
        }
    }
}
