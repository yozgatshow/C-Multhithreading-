using System.Globalization;
using System.Threading;
using NUnit.Framework;
using Titan.Presentation;

namespace Titan.Tests.Presentation
{
    public sealed class NumberTextTests
    {
        [TestCase(12.26249, 4, "12.2625")]
        [TestCase(-35.4, 1, "-35.4")]
        [TestCase(-0.004, 2, "0.00")]
        [TestCase(20.0, 0, "20")]
        public void Of_RoundsWithoutANegativeZero(double value, int decimals, string expected) =>
            Assert.That(NumberText.Of(value, decimals), Is.EqualTo(expected));

        [Test]
        public void Of_UsesADecimalPoint_OnATurkishComputer()
        {
            CultureInfo previous = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            try
            {
                Assert.That(NumberText.Of(0.5, 1), Is.EqualTo("0.5"));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previous;
            }
        }
    }
}
