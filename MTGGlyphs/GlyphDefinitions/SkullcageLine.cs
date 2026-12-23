namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Skullcage, held whole with what it means.</summary>
/// <exampledoc>Skullcage</exampledoc>
[WholeLine]
public class SkullcageLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each opponent's upkeep, this artifact deals 2 damage to that player unless they have exactly three or exactly four cards in hand"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", Player(Ir.PlayerKind.EachOpponent))),
        new Ir.Conditional(
            new Ir.Not(
                new Ir.Or(
                    [
                        new Ir.CompareCount(
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer))))),
                            Ir.Comparison.Equal,
                            3),
                        new Ir.CompareCount(
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer))))),
                            Ir.Comparison.Equal,
                            4)])),
            new Ir.DealDamage(ThisCard, [new(2, Player(Ir.PlayerKind.ThatPlayer))])));
}
