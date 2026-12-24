using Titan.Core;

namespace Titan.Simulation.Mechanics
{
    /// <summary>
    /// Mass, centre of mass and principal moments of inertia of a body whose principal axes are parallel to its own axes.
    /// Physics engines get these numbers instead of deriving them from colliders, so simulated and calculated masses agree.
    /// </summary>
    public readonly struct MassProperties
    {
        public MassProperties(double mass, double centreX, double inertiaX, double inertiaY, double inertiaZ)
        {
            Mass = Guard.Positive(mass, nameof(mass));
            CentreX = Guard.Finite(centreX, nameof(centreX));
            InertiaX = Guard.Positive(inertiaX, nameof(inertiaX));
            InertiaY = Guard.Positive(inertiaY, nameof(inertiaY));
            InertiaZ = Guard.Positive(inertiaZ, nameof(inertiaZ));
        }

        /// <summary>kg</summary>
        public double Mass { get; }

        /// <summary>Centre of mass along the body's X axis, m. The other two coordinates are zero.</summary>
        public double CentreX { get; }

        /// <summary>Moments of inertia about the centre of mass, kg·m².</summary>
        public double InertiaX { get; }

        public double InertiaY { get; }

        public double InertiaZ { get; }

        /// <summary>Uniform box with the given edge lengths.</summary>
        public static MassProperties Box(double mass, double lengthX, double lengthY, double lengthZ, double centreX) =>
            new MassProperties(
                mass,
                centreX,
                mass * (lengthY * lengthY + lengthZ * lengthZ) / 12.0,
                mass * (lengthX * lengthX + lengthZ * lengthZ) / 12.0,
                mass * (lengthX * lengthX + lengthY * lengthY) / 12.0);

        /// <summary>Uniform cylinder around the Z axis, centred on the body origin.</summary>
        public static MassProperties CylinderAlongZ(double mass, double radius, double length)
        {
            double transverse = mass * (3.0 * radius * radius + length * length) / 12.0;
            return new MassProperties(mass, 0.0, transverse, transverse, 0.5 * mass * radius * radius);
        }

        /// <summary>Adds inertia about Z that does not come with mass, such as a rotor seen through a gearbox.</summary>
        public MassProperties WithExtraInertiaZ(double inertia) =>
            new MassProperties(Mass, CentreX, InertiaX, InertiaY, InertiaZ + Guard.NonNegative(inertia, nameof(inertia)));
    }
}
