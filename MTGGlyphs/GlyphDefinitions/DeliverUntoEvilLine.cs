namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Deliver Unto Evil, held whole with what it means.</summary>
/// <exampledoc>Deliver Unto Evil</exampledoc>
[WholeLine]
public class DeliverUntoEvilLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose up to four target cards in your graveyard. if you control a bolas planeswalker, return those cards to your hand. otherwise, an opponent chooses two of them. leave the chosen cards in your graveyard and put the rest into your hand"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], Zone: new("Graveyard", You)),
                        4,
                        true,
                        Binding: "#1")]),
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Planeswalker], [PlaneswalkerType.Bolas]))),
                new Ir.ChangeZone(new Ir.Reference("#1", "those cards"), new("Hand", You)),
                Steps(
                    new Ir.ChooseEffect(
                        Player(Ir.PlayerKind.AnyOpponent),
                        From: [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them"))]),
                                2)]),
                    new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])), new("Hand", You))))));
}
