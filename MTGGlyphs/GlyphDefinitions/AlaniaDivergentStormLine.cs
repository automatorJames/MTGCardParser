namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Alania, Divergent Storm, held whole with what it means.</summary>
/// <exampledoc>Alania, Divergent Storm</exampledoc>
[WholeLine]
public class AlaniaDivergentStormLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a spell, if it's the first instant spell, the first sorcery spell, or the first otter spell other than alania you've cast this turn, you may have target opponent draw a card. if you do, copy that spell. you may choose new targets for the copy"];

    // A trigger for the first instant, the first sorcery and the first other otter spell each turn: target opponent draws, the spell is copied.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.SpellCastEvent(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Spell], [CardType.Instant, SpellOrdinal.First, SpellTurnScope.EachTurn]))),
                Steps(
                    new Ir.Optional(new Ir.Draw(Player(Ir.PlayerKind.TargetOpponent), 1), You),
                    new Ir.Conditional(
                        new Ir.OutcomeCondition(You, "Did"),
                        new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Spell])), NewTargets: true)))),
            new Ir.TriggeredAbility(
                new Ir.SpellCastEvent(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Spell], [CardType.Sorcery, SpellOrdinal.First, SpellTurnScope.EachTurn]))),
                Steps(
                    new Ir.Optional(new Ir.Draw(Player(Ir.PlayerKind.TargetOpponent), 1), You),
                    new Ir.Conditional(
                        new Ir.OutcomeCondition(You, "Did"),
                        new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Spell])), NewTargets: true)))),
            new Ir.TriggeredAbility(
                new Ir.SpellCastEvent(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Spell], [CreatureType.Otter, SpellOrdinal.First, SpellTurnScope.EachTurn]),
                        Other: true)),
                Steps(
                    new Ir.Optional(new Ir.Draw(Player(Ir.PlayerKind.TargetOpponent), 1), You),
                    new Ir.Conditional(
                        new Ir.OutcomeCondition(You, "Did"),
                        new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Spell])), NewTargets: true))))]);
}
