namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A later activation window repeating "only": "… and only during your turn".</summary>
/// <exampledoc>Defenders of Humanity</exampledoc>
/// <examplecapture>only during your turn</examplecapture>
[Dependent]
public class OnlyDuring : Glyph
{
    public override Nib[] Nibs => ["only", Prop(During)];

    public DuringPhase During { get; set; }
}
