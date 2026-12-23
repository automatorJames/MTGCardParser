namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Earl of Squirrel, held whole with what it means.</summary>
/// <exampledoc>Earl of Squirrel</exampledoc>
[Fallback]
public class EarlOfSquirrelRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["squirrellink (damage dealt by this creature also causes you to create that many 1/1 green squirrel creature tokens"];

    public Ir.IrNode Means => new Ir.KeywordLine([new("Squirrellink")]);
}
