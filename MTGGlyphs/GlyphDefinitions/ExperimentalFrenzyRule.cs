namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Experimental Frenzy, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Experimental Frenzy</exampledoc>
[Fallback]
public class ExperimentalFrenzyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you can't play lands or cast spells from your hand"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CantPlay(You, "Play", new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You)))));
}
