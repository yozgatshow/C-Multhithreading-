using System;
using Titan.Presentation;

namespace Titan.Web
{
    /// <summary>One number the page shows, with its unit and as many decimals as mean something.</summary>
    internal sealed class Reading
    {
        private readonly int _decimals;
        private readonly Func<double> _read;

        public Reading(string unit, int decimals, Func<double> read)
        {
            Unit = unit;
            _decimals = decimals;
            _read = read;
        }

        public string Unit { get; }

        public string Text => NumberText.Of(_read(), _decimals);
    }
}
