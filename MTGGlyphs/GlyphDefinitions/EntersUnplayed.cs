namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Permanents entering without having been played: "one or more lands enter under an opponent's control without being played".</summary>
/// <exampledoc>Deep Gnome Terramancer</exampledoc>
/// <examplecapture>one or more lands enter under an opponent's control without being played</examplecapture>
[Dependent]
public class EntersUnplayed : Glyph
{
    public override Nib[] Nibs => [Prop(Permanents), Pattern("enters? under"), Prop(Whose), "control without being played"];

    public OneOrMorePermanents Permanents { get; set; }
    public Whose Whose { get; set; }
}
