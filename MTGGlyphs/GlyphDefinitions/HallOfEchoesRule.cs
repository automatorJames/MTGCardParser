namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Hall of Echoes, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Hall of Echoes</exampledoc>
[Fallback]
public class HallOfEchoesRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the \"legend rule\" doesn't apply to permanents you control this turn"];

    public Ir.IrNode Means => new Ir.Lasting(
        new Ir.LegendRuleOff(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent], Controller: YouControl))),
        new Ir.ThisTurn());
}
