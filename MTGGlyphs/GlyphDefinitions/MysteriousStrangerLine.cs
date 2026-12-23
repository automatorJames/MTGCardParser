namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mysterious Stranger, held whole with what it means.</summary>
/// <exampledoc>Mysterious Stranger</exampledoc>
[WholeLine]
public class MysteriousStrangerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, for each graveyard with an instant or sorcery card in it, exile target instant or sorcery card from that graveyard. if two or more cards are exiled this way, choose one of them at random and copy it. you may cast the copy without paying its mana cost"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Exile(
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]), new Ir.WhereThereIsOne()],
                                Zone: new("Graveyard", You)),
                            1,
                            true,
                            Binding: "#1"),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]), new Ir.WhereThereIsOne()],
                                Zone: new("Graveyard", Player(Ir.PlayerKind.EachOpponent))),
                            1,
                            true,
                            Binding: "#2")])),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card]))),
                    Ir.Comparison.GreaterOrEqual,
                    2),
                Steps(
                    new Ir.ChooseEffect(
                        You,
                        From: [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [Ir.ObjectKind.Card],
                                    [Ir.Manner.AtRandom],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.ObjectSelector(Ir.Quantifier.Those, new()))]),
                                Binding: "#3")]),
                    new Ir.CopySpell(new Ir.Reference("#3", "it")),
                    new Ir.Optional(
                        new Ir.PlayCard(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy])), Free: true),
                        You)))));
}
