namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A creature tapped to crew this Vehicle or saddle this Mount: (target creature) "that crewed it this turn".</summary>
/// <exampledoc>Turtle Van</exampledoc>
/// <examplecapture>that crewed it this turn</examplecapture>
[Dependent]
public class ThatCrewedIt : Glyph
{
    public override Nib[] Nibs => ["that", Prop(How), "it this turn"];

    public CrewedOrSaddled How { get; set; }
}
