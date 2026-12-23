namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Stronghold Gambit, held whole with what it means.</summary>
/// <exampledoc>Stronghold Gambit</exampledoc>
[WholeLine]
public class StrongholdGambitLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player chooses a card in their hand. then each player reveals their chosen card. the owner of each creature card revealed this way with the lowest mana value puts it onto the battlefield"];

    // Each player chooses and reveals a card from hand; the owner of each revealed creature card with the lowest mana value puts it onto the battlefield.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.PlayerDoes(
                Player(Ir.PlayerKind.EachPlayer),
                new Ir.ChooseCards(
                    You,
                    1,
                    new([Ir.ObjectKind.Card]),
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You))))),
            new Ir.Reveal(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card]))),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [CardType.Creature],
                        With: [
                            new Ir.Related(
                                Ir.Relation.Among,
                                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card]))),
                            new Ir.Satisfying(new Ir.TiedForExtreme("Lowest", "ManaValue"))])),
                new("Battlefield"),
                UnderControlOf: Player(Ir.PlayerKind.OwnerOf))));
}
