namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Worms of the Earth, held whole with what it means.</summary>
/// <exampledoc>Worms of the Earth</exampledoc>
[WholeLine]
public class WormsOfTheEarthLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each upkeep, any player may sacrifice two lands of their choice or have this enchantment deal 5 damage to that player. if a player does either, destroy this enchantment"];

    // Two lands or 5 life from any player to be rid of it.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", Player(Ir.PlayerKind.EachPlayer))),
        new Ir.PlayerDoes(
            Player(Ir.PlayerKind.EachPlayer),
            new Ir.Conditional(
                new Ir.IsInZone(ThisCard, new("Battlefield")),
                Steps(
                    new Ir.Optional(
                        new Ir.ChoiceOf(
                            [
                                new Ir.Conditional(
                                    new Ir.CompareCount(
                                        new Ir.CountOf(
                                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: YouControl))),
                                        Ir.Comparison.GreaterOrEqual,
                                        2),
                                    new Ir.Sacrifice(
                                        You,
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.Count,
                                            new([CardType.Land], Controller: YouControl),
                                            2))),
                                new Ir.DealDamage(ThisCard, [new(5, You)])]),
                        You),
                    new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.Destroy(ThisCard))))));
}
