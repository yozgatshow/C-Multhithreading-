using System;

namespace Titan.Simulation.Mechanics
{
    /// <summary>
    /// Follows a joint over any number of turns. PhysX keeps the angle of a revolute joint within one turn either way and
    /// jumps back by two turns when the joint leaves that range.
    /// </summary>
    public struct ContinuousAngle
    {
        private const double FullTurn = 2.0 * Math.PI;

        private double _reading;
        private double _turns;

        public ContinuousAngle(double angle)
        {
            _reading = angle;
            _turns = 0.0;
        }

        /// <summary>rad</summary>
        public double Value => _reading + _turns * FullTurn;

        /// <summary>Takes the next reading. Between two readings the joint must turn by less than half a turn.</summary>
        public void Follow(double reading)
        {
            // Counting whole turns, instead of adding up differences, keeps rounding errors from accumulating.
            _turns += Math.Round((_reading - reading) / FullTurn);
            _reading = reading;
        }
    }
}
