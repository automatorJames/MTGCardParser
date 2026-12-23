namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of The Sentry, Golden Guardian, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>The Sentry, Golden Guardian</exampledoc>
/// <examplecapture>target opponent creates the void, a legendary 5/5 black horror villain creature token with flying, indestructible, and "the void attacks each combat if able</examplecapture>
[Dependent]
public class TheSentryGoldenGuardianEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target opponent creates the void, a legendary 5/5 black horror villain creature token with flying, indestructible, and \"the void attacks each combat if able"];

    // The opponent gets The Void, a 5/5 flying indestructible that must attack.
    public Ir.IrNode Means => new Ir.CreateTokens(
        new Ir.TokenSpec(
            ["Creature"],
            ["Horror", "Villain"],
            ["Black"],
            5,
            5,
            "The Void",
            [new("Flying"), new("Indestructible")],
            [new Ir.StaticAbility(new Ir.MustCombat(ThisCard, ["Attack"], "EachCombat"))],
            Legendary: true),
        1,
        Player: new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#2"));
}
