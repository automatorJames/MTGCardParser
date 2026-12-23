namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Any creature or any player: "a creature or player".</summary>
/// <exampledoc>Ertha Jo, Frontier Mentor</exampledoc>
/// <examplecapture>a creature or player</examplecapture>
[Dependent]
public class CreatureOrPlayer : Glyph
{
    public override Nib[] Nibs => [Pattern("a creature or player")];


}
