namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of See the Unwritten, held whole with what it means.</summary>
/// <exampledoc>See the Unwritten</exampledoc>
[WholeLine]
public class SeeTheUnwrittenLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["reveal the top eight cards of your library. you may put a creature card from among them onto the battlefield. put the rest into your graveyard"];

    // Ferocious: up to two creature cards from among them instead of one.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                new Ir.Reveal(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        8))),
            new Ir.SpellAbility(
                new Ir.Conditional(
                    new Ir.Controls(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [CardType.Creature],
                                With: [new Ir.CharacteristicBound(["Power"], 4, Ir.Comparison.GreaterOrEqual)]))),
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
                            new("Battlefield")),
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
                            new("Battlefield")),
                        You))),
            new Ir.SpellAbility(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRest])),
                    new("Graveyard", You)))]);
}
