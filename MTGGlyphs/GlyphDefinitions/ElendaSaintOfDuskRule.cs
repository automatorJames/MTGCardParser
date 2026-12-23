namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Elenda, Saint of Dusk, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Elenda, Saint of Dusk</exampledoc>
[Fallback]
public class ElendaSaintOfDuskRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["elenda gets an additional +5/+5 as long as your life total is at least 10 greater than your starting life total"];

    // The additional +5/+5 while your life is at least ten above where it started.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(ThisCard, 5, 5),
        new Ir.CompareCount(
            new Ir.LifeTotal(You),
            Ir.Comparison.GreaterOrEqual,
            new Ir.Arithmetic(new Ir.Special("StartingLifeTotal"), "Plus", 10)));
}
