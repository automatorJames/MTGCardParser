namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"any player may activate this ability".</summary>
/// <exampledoc>Lethal Vapors</exampledoc>
/// <examplecapture>any player may activate this ability</examplecapture>
public class AnyPlayerMayActivate : Glyph
{
    public override Nib[] Nibs => ["any player may activate this ability", Prop(But)];

    [Optional]
    public AndOnly But { get; set; }
}
