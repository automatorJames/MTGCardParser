namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"It's the first combat phase of the turn", as a condition.</summary>
/// <exampledoc>Genji Glove</exampledoc>
/// <examplecapture>it's the first combat phase of the turn</examplecapture>
[Dependent]
public class FirstPhaseOfTurn : Glyph
{
    public override Nib[] Nibs => ["it's the first", Prop(Phase), Alt("of the turn", "of your turn")];

    public Phase Phase { get; set; }
}
