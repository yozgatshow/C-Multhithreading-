namespace Titan.Geometry.Models
{
    /// <summary>Surface finishes of the laboratory. The rendering layer maps each one to a material.</summary>
    public enum Finish
    {
        BrushedAluminium,
        AnodisedBlack,
        StainlessSteel,
        BlackOxideSteel,
        PowderCoatGraphite,
        PowderCoatGunmetal,
        PowderCoatWhite,
        SafetyOrange,
        BlackPolymer,
        Rubber,
        WhitePrint,
        BlackPrint,
        CircuitBoard,
        GoldContact,
        EpoxyFloor,
        WallPaint,
        LightPanel,
        Display,

        /// <summary>Overlay that belongs to the measurement and not to the laboratory.</summary>
        Marker,

        /// <summary>Small lamp whose colour the scene sets while it runs.</summary>
        IndicatorLight,
    }
}
