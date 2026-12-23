namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Primitive Justice, held whole with what it means.</summary>
/// <exampledoc>Primitive Justice</exampledoc>
[WholeLine]
public class PrimitiveJusticeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as an additional cost to cast this spell, you may pay {1}{r} and/or {1}{g} any number of times"];

    // Two multikickers, {1}{r} and {1}{g}.
    public Ir.IrNode Means => new Ir.KeywordLine(
        [new("Multikicker", Cost: new Ir.PayMana(["{1}", "{r}"])), new("Multikicker", Cost: new Ir.PayMana(["{1}", "{g}"]))]);
}
