namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The next phase of a kind in this turn: "the next combat phase this turn".</summary>
/// <exampledoc>Feral Encounter</exampledoc>
/// <examplecapture>the next combat phase this turn</examplecapture>
[Dependent]
public class NextPhaseThisTurn : Glyph
{
    public override Nib[] Nibs => [Alt("the next", "your next"), Prop(Phase), "this turn"];

    public Phase Phase { get; set; }
}
