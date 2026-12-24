namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Furygale Flocking, held whole with what it means.</summary>
/// <exampledoc>Furygale Flocking</exampledoc>
[WholeLine]
public class FurygaleFlockingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each opponent, create two 3/3 blue and red elemental creature tokens with flying that attack that opponent this turn if able. they gain haste until end of turn"];

    // One opponent.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.CreateTokens(
                new Ir.TokenSpec(["Creature"], ["Elemental"], ["Blue", "Red"], 3, 3, Keywords: [new("Flying")]),
                2),
            // That opponent, not a planeswalker of theirs.
            new Ir.MustCombat(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token])), ["Attack"], "ThisTurn", Defender: Player(Ir.PlayerKind.AnyOpponent)),
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token])),
                Keywords: [new("Haste")],
                Duration: new Ir.UntilPhase(new("EndOfTurn")))));
}
