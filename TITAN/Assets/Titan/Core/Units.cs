using System;

namespace Titan.Core
{
    /// <summary>
    /// Unit conversions for authoring and display.
    /// Everything inside the simulation is SI (m, kg, s, N, N·m, rad/s, V, A); only the edges convert.
    /// </summary>
    public static class Units
    {
        public const double StandardGravity = 9.81;

        public static double DegreesToRadians(double degrees) => degrees * (Math.PI / 180.0);

        public static double RadiansToDegrees(double radians) => radians * (180.0 / Math.PI);

        public static double RpmToRadiansPerSecond(double rpm) => rpm * (2.0 * Math.PI / 60.0);

        public static double RadiansPerSecondToRpm(double radiansPerSecond) => radiansPerSecond * (60.0 / (2.0 * Math.PI));

        public static double MillimetresToMetres(double millimetres) => millimetres * 1e-3;

        public static double MetresToMillimetres(double metres) => metres * 1e3;

        public static double GramsToKilograms(double grams) => grams * 1e-3;

        public static double KilogramsToGrams(double kilograms) => kilograms * 1e3;
    }
}
