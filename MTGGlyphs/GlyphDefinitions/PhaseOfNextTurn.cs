namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A step of a player's next turn, or of what is left of this one: "end step on your next turn", "end step of that player's next turn", "next combat phase this turn".</summary>
/// <exampledoc>Kav Landseeker</exampledoc>
/// <examplecapture>end step on your next turn</examplecapture>
[Dependent]
public class PhaseOfNextTurn : Glyph
{
    public override Nib[] Nibs => ["the", Prop(Phase), Alt("on", "of"), Prop(Whose), "turn"];

    public Phase Phase { get; set; }

    public Whose Whose { get; set; }
}
