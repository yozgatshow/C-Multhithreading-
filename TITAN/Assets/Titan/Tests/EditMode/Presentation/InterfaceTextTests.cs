using System;
using System.Collections.Generic;
using NUnit.Framework;
using Titan.Presentation;
using Titan.Simulation.Control;
using Titan.Simulation.Design;
using Titan.Simulation.Session;

namespace Titan.Tests.Presentation
{
    public sealed class InterfaceTextTests
    {
        private static IEnumerable<UiText> AllTexts => (UiText[])Enum.GetValues(typeof(UiText));

        [TestCaseSource(nameof(AllTexts))]
        public void EveryText_ExistsInEveryLanguage(UiText text)
        {
            string turkish = Translations.Of(text, Language.Turkish);
            string english = Translations.Of(text, Language.English);

            Assert.That(turkish, Is.Not.Null.And.Not.Empty);
            Assert.That(english, Is.Not.Null.And.Not.Empty);
            Assert.That(turkish.Contains("{0}"), Is.EqualTo(english.Contains("{0}")), "Both languages need the same inserts.");
        }

        [Test]
        public void EveryParameter_HasALabelOfTheSameName()
        {
            foreach (string parameter in Enum.GetNames(typeof(ArmParameter)))
            {
                Assert.That(Enum.TryParse(parameter, out UiText _), Is.True, parameter);
            }
        }

        [Test]
        public void EveryCondition_ReportsTheWorstNews()
        {
            const JointStatusFlags running = JointStatusFlags.Configured | JointStatusFlags.Enabled;

            Assert.That(Condition(0.0, running), Is.EqualTo(JointCondition.Ready));
            Assert.That(Condition(1.0, running), Is.EqualTo(JointCondition.Moving));
            Assert.That(Condition(1.0, running | JointStatusFlags.AtTarget), Is.EqualTo(JointCondition.HoldingTarget));
            Assert.That(
                Condition(1.0, running | JointStatusFlags.TorqueLimited | JointStatusFlags.Stalled),
                Is.EqualTo(JointCondition.Overloaded));
            Assert.That(
                Condition(1.0, running | JointStatusFlags.Stalled, JointFaults.OverTemperature),
                Is.EqualTo(JointCondition.Fault));
        }

        private static JointCondition Condition(double time, JointStatusFlags status, JointFaults faults = JointFaults.None) =>
            JointConditions.Of(new TelemetrySample { Time = time, Status = status, Faults = faults });
    }
}
