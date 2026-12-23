namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Vault 21: House Gambit, held whole with what it means.</summary>
/// <exampledoc>Vault 21: House Gambit</exampledoc>
[WholeLine]
public class Vault21HouseGambitLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["iii — reveal up to five nonland cards from your hand. for each of those cards that has the same mana value as another card revealed this way, create a treasure token"];

    public Ir.IrNode Means => new Ir.ChapterAbility(
        [3],
        Steps(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Not(CardType.Land)], Zone: new("Hand", You)),
                    5,
                    true)),
            new Ir.CreateTokens(
                new Ir.TokenSpec(Predefined: "Treasure"),
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Those,
                        new(
                            [Ir.ObjectKind.Card],
                            [Ir.AffectedThisWay.RevealedThisWay],
                            With: [
                                new Ir.SharesCharacteristic(
                                    "ManaValue",
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Those,
                                        new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.RevealedThisWay])))]))))));
}
