namespace MTGEngine.Core;

public sealed partial class Game
{
    /// <summary>
    /// How a cast by a keyword reads to the player, for the alternative numbers below zero the casting rules use: "face
    /// down" for morph's {3}, "with flashback", "foretell" (the exiling, not a cast). Null where the card's own name says
    /// it (a back face, a fused split card) or for an ordinary cast.
    /// </summary>
    public static string AlternativeName(int alternative) => alternative switch
    {
        Flashback => "with flashback",
        FaceDownCast => "face down",
        MadnessCast => "with madness",
        SuspendCast => "suspend",
        ForetellExile => "foretell",
        ForetoldCast => "foretold",
        EvokeCast => "with evoke",
        DashCast => "with dash",
        PlotExile => "plot",
        PlottedCast => "plotted",
        WarpCast => "with warp",
        AwakenCast => "with awaken",
        BestowCast => "with bestow",
        OverloadCast => "with overload",
        EscapeCast => "with escape",
        RetraceCast => "with retrace",
        SneakCast => "with sneak",
        JumpStartCast => "with jump-start",
        SurgeCast => "with surge",
        SpectacleCast => "with spectacle",
        BlitzCast => "with blitz",
        PrototypeCast => "as a prototype",
        MiracleCast => "with miracle",
        DisturbCast => "with disturb",
        ConvertedCast => "converted",
        PreparedCopyCast => "a copy of its spell",
        MayhemCast => "with mayhem",
        MutateCast => "with mutate",
        EmergeCast => "with emerge",
        HarmonizeCast => "with harmonize",
        ProwlCast => "with prowl",
        FreerunningCast => "with freerunning",
        WebSlingingCast => "with web-slinging",
        ImpendingCast => "with impending",
        CleaveCast => "with cleave",
        OfferingCast => "as an offering",
        _ => null,
    };
}
