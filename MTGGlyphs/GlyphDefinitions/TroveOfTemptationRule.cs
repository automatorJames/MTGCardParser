namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Trove of Temptation, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Trove of Temptation</exampledoc>
[Fallback]
public class TroveOfTemptationRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each opponent must attack you or a planeswalker you control with at least one creature each combat if able"];

    // A standing requirement on the count of attackers: an opponent attacking you attacks with at least one creature if able (Game.WithAttackMinimums).
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.MustCombat(
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.EachOpponent))),
                new Ir.Bound(1, Ir.Comparison.GreaterOrEqual),
                Binding: "#1"),
            ["Attack"],
            "EachCombat"));
}
