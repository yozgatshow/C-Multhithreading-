using System;
using System.Globalization;

namespace Titan.Presentation
{
    /// <summary>Numbers as the interface shows them: a fixed number of decimals, a decimal point in every language and never "-0".</summary>
    public static class NumberText
    {
        public static string Of(double value, int decimals)
        {
            // Adding zero turns −0 into 0.
            double rounded = Math.Round(value, decimals) + 0.0;
            return rounded.ToString("F" + decimals, CultureInfo.InvariantCulture);
        }
    }
}
