namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Shinryu, Transcendent Rival, held whole with what it means.</summary>
/// <exampledoc>Shinryu, Transcendent Rival</exampledoc>
[Fallback]
public class ShinryuTranscendentRivalRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as this creature transforms into shinryu, choose an opponent"];

    // Two-player: the only opponent; their loss is already your win.
    public Ir.IrNode Means => Nothing;
}
