namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Krovikan Vampire, held whole with what it means.</summary>
/// <exampledoc>Krovikan Vampire</exampledoc>
[WholeLine]
public class KrovikanVampireLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each end step, if a creature dealt damage by this creature this turn died, put that card onto the battlefield under your control. sacrifice it when you lose control of this creature"];

    // Creature cards it damaged that died this turn return under your control; losing control of it sacrifices them.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.EachPlayer))),
        new Ir.Conditional(
            new Ir.CountCondition(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [CardType.Creature],
                        With: [
                            new Ir.Satisfying(
                                new Ir.Happened(new Ir.ObjectEvent(null, ["PutThereFromTheBattlefield"]), "ThisTurn")),
                            new Ir.Related(Ir.Relation.DealtDamageBy, ThisCard)],
                        Zone: new("Graveyard"))),
                Ir.Comparison.GreaterOrEqual,
                1),
            Steps(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Creature],
                            With: [
                                new Ir.Satisfying(
                                    new Ir.Happened(new Ir.ObjectEvent(null, ["PutThereFromTheBattlefield"]), "ThisTurn")),
                                new Ir.Related(Ir.Relation.DealtDamageBy, ThisCard)],
                            Zone: new("Graveyard"))),
                    new("Battlefield"),
                    UnderControlOf: You),
                new Ir.Delayed(
                    new Ir.ObjectEvent(ThisCard, ["ControlLost"]),
                    new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new()))))));
}
