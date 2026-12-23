namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Within Range, held whole with what it means.</summary>
/// <exampledoc>Within Range</exampledoc>
[Fallback]
public class WithinRangeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you attack, each opponent loses life equal to the number of creatures attacking them"];

    // Two players: creatures attacking a planeswalker are counted too.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "Attacks"),
        new Ir.LoseLife(
            Player(Ir.PlayerKind.EachOpponent),
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], [CombatState.Attacking], YouControl),
                    Binding: "#1"))));
}
