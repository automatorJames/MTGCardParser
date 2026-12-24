namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Admiral Beckett Brass, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Admiral Beckett Brass</exampledoc>
/// <examplecapture>gain control of target nonland permanent controlled by a player who was dealt combat damage by three or more pirates this turn</examplecapture>
[Dependent]
public class AdmiralBeckettBrassEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["gain control of target nonland permanent controlled by a player who was dealt combat damage by three or more pirates this turn"];

    // Three or more different Pirates.
    public Ir.IrNode Means => new Ir.GainControl(
        You,
        new Ir.ObjectSelector(
            Ir.Quantifier.Target,
            new(
                [CardType.Permanent],
                [Not(CardType.Land)],
                new(
                    new Ir.PlayerSelector(
                        Ir.PlayerKind.AnyPlayer,
                        Where: new Ir.Happened(
                            new Ir.PlayerAction(
                                new Ir.Reference(null, "who"),
                                "WasDealtCombatDamage",
                                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Pirate])),
                                Count: new Ir.Bound(3, Ir.Comparison.GreaterOrEqual)),
                            "ThisTurn")))),
            Binding: "#1"));
}
