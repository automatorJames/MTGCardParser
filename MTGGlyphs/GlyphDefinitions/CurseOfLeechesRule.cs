namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Curse of Leeches // Leeching Lurker, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Curse of Leeches // Leeching Lurker</exampledoc>
[Fallback]
public class CurseOfLeechesRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as this permanent transforms into curse of leeches, attach it to a player"];

    // Turning to this face, it's attached to a player its controller chooses.
    public Ir.IrNode Means => new Ir.EffectLine(new Ir.AttachToPlayerAsTransforms());
}
