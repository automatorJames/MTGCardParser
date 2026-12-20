namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Players counted by what they did or have: "(the number of) opponents who voted for a choice you didn't vote for", "players who control an artifact".</summary>
/// <exampledoc>Erestor of the Council</exampledoc>
/// <examplecapture>opponents who voted for a choice you didn't vote for</examplecapture>
[Dependent]
public class CountedPlayersWho : Glyph
{
    public override Nib[] Nibs => [Pattern("opponents|players"), "who", Prop(Which)];

    public PlayerRelative Which { get; set; }
}
