namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"controls a white creature", "controls an artifact or enchantment", "doesn't control an elf": a player controlling a permanent of a kind.</summary>
/// <exampledoc>Disorder</exampledoc>
/// <examplecapture>controls a white creature</examplecapture>
[Dependent]
public class ControlsAPermanent : Glyph
{
    public override Nib[] Nibs => [Pattern("(?:(?:doesn't|don't) control|controls?)"), Prop(Permanent)];

    public IndefinitePermanent Permanent { get; set; }
}
