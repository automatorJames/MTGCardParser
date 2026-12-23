namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Kaya, Spirits' Justice, held whole with what it means.</summary>
/// <exampledoc>Kaya, Spirits' Justice</exampledoc>
[WholeLine]
public class KayaSpiritsJusticeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more creatures you control and/or creature cards in your graveyard are put into exile, you may choose a creature card from among them. until end of turn, target token you control becomes a copy of it, except it has flying"];

    // A creature card among those exiled: a token of yours becomes a flying copy of it until end of turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EitherEvent(
            [
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Creature], Controller: YouControl),
                        new Ir.Special("OneOrMore"),
                        Binding: "#1"),
                    ["IsPutIntoExileFromTheBattlefield"]),
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [CardType.Creature]),
                        new Ir.Special("OneOrMore"),
                        Binding: "#1"),
                    ["ExiledFromYourGraveyard"])]),
        new Ir.Optional(
            Steps(
                new Ir.ChooseEffect(
                    You,
                    From: [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [Ir.ObjectKind.Card],
                                [CardType.Creature],
                                With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them"))]),
                            Binding: "#3")]),
                new Ir.BecomeCopy(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Permanent], [new("Token", Vocabulary: "Kind")], YouControl),
                        Binding: "#2"),
                    new Ir.Reference("#3", "it"),
                    "Becomes",
                    new Ir.UntilPhase(new("EndOfTurn")),
                    [new Ir.Pump(new Ir.Reference(null, "it"), Keywords: [new("Flying")])])),
            You));
}
