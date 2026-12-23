namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Animation Module, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Animation Module</exampledoc>
[Fallback]
public class AnimationModuleRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["give that permanent or player another counter of that kind"];

    // AnimationModuleRule; the chosen counter kind as OfTheChosenKind.
    public Ir.IrNode Means => new Ir.PutCounters(new Ir.Reference("#1", "that permanent or player"), new("OfTheChosenKind", 1));
}
