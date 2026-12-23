namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Gather the Pack, held whole with what it means.</summary>
/// <exampledoc>Gather the Pack</exampledoc>
[WholeLine]
public class GatherThePackLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["reveal the top five cards of your library. you may put a creature card from among them into your hand. put the rest into your graveyard"];

    // Spell mastery changes a number in the line before it: that line is the condition's two versions, and the spell mastery line is nothing of its own.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                new Ir.Reveal(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        5))),
            new Ir.SpellAbility(
                new Ir.Conditional(
                    new Ir.CountCondition(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery], Ir.Connective.AndOr)],
                                Zone: new("Graveyard", You))),
                        Ir.Comparison.GreaterOrEqual,
                        2),
                    new Ir.Optional(
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [Ir.ObjectKind.Card],
                                    [CardType.Creature],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "them"))]),
                                2,
                                true),
                            new("Hand", You)),
                        You),
                    new Ir.Optional(
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [Ir.ObjectKind.Card],
                                    [CardType.Creature],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "them"))]),
                                1),
                            new("Hand", You)),
                        You))),
            new Ir.SpellAbility(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRest])),
                    new("Graveyard", You)))]);
}
