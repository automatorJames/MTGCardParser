namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Steel Hellkite, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Steel Hellkite</exampledoc>
[Dependent]
public class SteelHellkiteEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy each nonland permanent with mana value x whose controller was dealt combat damage by this creature this turn"];

    // Combat damage from any creature this turn qualifies, not only from this creature.
    public Ir.IrNode Means => new Ir.Destroy(
        new Ir.ObjectSelector(
            Ir.Quantifier.All,
            new(
                [CardType.Permanent],
                [Not(CardType.Land)],
                new(
                    new Ir.PlayerSelector(
                        Ir.PlayerKind.EachPlayer,
                        Where: new Ir.Happened(new Ir.PlayerAction(new Ir.Reference(null, "who"), "WasDealtCombatDamage"), "ThisTurn"))),
                [new Ir.CharacteristicBound(["ManaValue"], new Ir.Variable("X"), Ir.Comparison.Equal)])));
}
