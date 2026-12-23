namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Coin of Mastery, held whole with what it means.</summary>
/// <exampledoc>Coin of Mastery</exampledoc>
[Fallback]
public class CoinOfMasteryRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each creature you control enters with an additional +1/+1 counter on it for each mana from an artifact source spent to cast it"];

    // As Kalain.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.EntersBattlefield(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
            With: [
                new Ir.PutCounters(
                    null,
                    new(
                        "+1/+1",
                        new Ir.Product(
                            1,
                            new Ir.AmountOfManaSpent(
                                new Ir.Reference("#1", "it"),
                                From: new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Artifact])))),
                        true))]));
}
