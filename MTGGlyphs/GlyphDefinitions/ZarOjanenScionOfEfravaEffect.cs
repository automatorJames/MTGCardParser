namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Zar Ojanen, Scion of Efrava, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Zar Ojanen, Scion of Efrava</exampledoc>
/// <examplecapture>put a +1/+1 counter on each creature you control with toughness less than the number of basic land types among lands you control</examplecapture>
[Dependent]
public class ZarOjanenScionOfEfravaEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put a +1/+1 counter on each creature you control with toughness less than the number of basic land types among lands you control"];

    public Ir.IrNode Means => new Ir.PutCounters(
        new Ir.ObjectSelector(
            Ir.Quantifier.Each,
            new(
                [CardType.Creature],
                Controller: YouControl,
                With: [
                    new Ir.CharacteristicBound(
                        ["Toughness"],
                        new Ir.DistinctCount(
                            "BasicLandTypes",
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: YouControl))),
                        Ir.Comparison.Less)])),
        new("+1/+1", 1));
}
