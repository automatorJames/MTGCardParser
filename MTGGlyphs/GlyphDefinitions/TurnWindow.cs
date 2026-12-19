namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A window within a turn, as one activation condition: "during your turn, before attackers are declared" - during one player's turn (or a phase of it), and before (or after) a point in it. Its own glyph because the two halves are joined by a bare comma, which ActivationRestriction's list of timings doesn't take.</summary>
/// <exampledoc>Talas Researcher</exampledoc>
/// <examplecapture>during your turn, before attackers are declared</examplecapture>
[Dependent]
public class TurnWindow : Glyph
{
    public override Nib[] Nibs => [Prop(During), ",", Prop(Before)];

    public DuringPhase During { get; set; }
    public BeforePoint Before { get; set; }
}
