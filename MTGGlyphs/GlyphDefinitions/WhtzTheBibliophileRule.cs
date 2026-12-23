namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Whtz, the Bibliophile, held whole with what it means.</summary>
/// <exampledoc>Whtz, the Bibliophile</exampledoc>
[Fallback]
public class WhtzTheBibliophileRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this ability costs {3} less to activate if you had 200 or more cards in your starting deck"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CostModification(
            new Ir.SelfAbility(),
            new(["{3}"]),
            "Less",
            "Activate",
            Condition: new Ir.CompareCount(new Ir.Special("CardsInYourStartingDeck"), Ir.Comparison.GreaterOrEqual, 200)));
}
