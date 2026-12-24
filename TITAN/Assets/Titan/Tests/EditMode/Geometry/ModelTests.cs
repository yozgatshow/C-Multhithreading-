using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using Titan.Geometry;
using Titan.Geometry.Models;

namespace Titan.Tests.Geometry
{
    public sealed class ModelTests
    {
        private static IEnumerable<TestCaseData> AllModels()
        {
            yield return new TestCaseData(TestStandModel.Create()).SetName("Model_TestStand");
            yield return new TestCaseData(ArmModel.CreateBeam(0.2f, 0.04f, 0.03f)).SetName("Model_ShortestBeam");
            yield return new TestCaseData(ArmModel.CreateBeam(1.0f, 0.04f, 0.03f)).SetName("Model_LongestBeam");
            yield return new TestCaseData(ArmModel.CreatePayload(0.0101f, 0.04f, "0.1 kg")).SetName("Model_SmallestPayload");
            yield return new TestCaseData(ArmModel.CreatePayload(0.1007f, 0.04f, "10.0 kg")).SetName("Model_LargestPayload");
            yield return new TestCaseData(NucleoBoardModel.Create()).SetName("Model_NucleoBoard");
            yield return new TestCaseData(NucleoBoardModel.CreateLed()).SetName("Model_Led");
            yield return new TestCaseData(CentreOfMassMarkerModel.Create()).SetName("Model_CentreOfMassMarker");
            yield return new TestCaseData(LaboratoryModel.CreateRoom()).SetName("Model_Room");
            yield return new TestCaseData(LaboratoryModel.CreateFurniture()).SetName("Model_Furniture");
        }

        [TestCaseSource(nameof(AllModels))]
        public void FacesMatchNormals(Model model)
        {
            foreach (KeyValuePair<Finish, MeshData> part in model.Parts)
            {
                MeshCheck.FacesMatchNormals(part.Value);
            }
        }

        [Test]
        public void ArmAndPayload_SwingClearOfTheStandAndTheBench()
        {
            const float PayloadThickness = 0.04f;
            float armBack = -float.MaxValue;
            foreach (Vector3 position in Positions(ArmModel.CreateBeam(1.0f, 0.04f, 0.03f)))
            {
                // The hub near the axis may touch the flange; the beam outside may not come near the dial.
                if (position.X > ArmModel.HubRadius)
                {
                    armBack = Math.Max(armBack, position.Z);
                }
            }

            armBack = Math.Max(armBack, 0.5f * PayloadThickness);
            foreach (Vector3 position in Positions(TestStandModel.Create()))
            {
                Assert.That(position.Z, Is.GreaterThan(armBack + 0.01f));
            }

            foreach (Vector3 position in Positions(LaboratoryModel.CreateFurniture()))
            {
                Assert.That(position.Z, Is.GreaterThan(armBack + 0.01f));
            }
        }

        [Test]
        public void Cables_LieOnTheBenchAndNotInIt()
        {
            foreach (KeyValuePair<Finish, MeshData> part in LaboratoryModel.CreateFurniture().Parts)
            {
                // The bench top itself is made of these two.
                if (part.Key == Finish.PowderCoatGunmetal || part.Key == Finish.Rubber)
                {
                    continue;
                }

                foreach (Vector3 p in part.Value.Positions)
                {
                    bool overBench = p.X > -0.70f && p.X < 1.30f && p.Z > 0.10f && p.Z < 0.80f;
                    bool buried = p.Y > LaboratoryModel.BenchHeight - 0.035f && p.Y < LaboratoryModel.BenchHeight - 0.0002f;
                    Assert.That(overBench && buried, Is.False, $"{part.Key} at {p}");
                }
            }
        }

        [Test]
        public void LongestArm_DoesNotReachTheFloor()
        {
            Assert.That(LaboratoryModel.JointPosition.Y, Is.GreaterThan(1.0f + 0.11f));
        }

        private static IEnumerable<Vector3> Positions(Model model)
        {
            foreach (KeyValuePair<Finish, MeshData> part in model.Parts)
            {
                foreach (Vector3 position in part.Value.Positions)
                {
                    yield return position;
                }
            }
        }
    }
}
