namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Until a step of a player's next turn: "until end of combat on your next turn".</summary>
/// <exampledoc>Brazen Cannonade</exampledoc>
/// <examplecapture>until end of combat on your next turn</examplecapture>
[Dependent]
public class UntilPhaseOnTurn : Glyph
{
    public override Nib[] Nibs => ["until", Prop(When)];

    public PhaseOnPlayersTurn When { get; set; }
}
