namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Coin of Fate, held whole with what it means.</summary>
/// <exampledoc>Coin of Fate</exampledoc>
[WholeLine]
public class CoinOfFateLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{3}{w}, {t}, exile two creature cards from your graveyard, sacrifice this artifact: an opponent chooses one of the exiled cards. you put that card on the bottom of your library and return the other to the battlefield tapped. you become the monarch"];

    // The exiled cards are what the cost exiled.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.PayMana(["{3}", "{w}"]),
            new Ir.TapSelf(),
            new Ir.ActionCost(
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You)),
                        2))),
            new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
        Steps(
            new Ir.ChooseEffect(
                Player(Ir.PlayerKind.AnyOpponent),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Those,
                                        new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.ExiledThisWay])))]),
                        1)]),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Chosen])),
                new("Library", You, "Bottom")),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], Zone: new("Exile", You))),
                new("Battlefield"),
                true),
            new Ir.KeywordAction([new("BecomeTheMonarch")])));
}
