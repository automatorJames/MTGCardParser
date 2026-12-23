namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Players who have done something, in the perfect tense: "your opponents have (drawn)", "an opponent has (drawn)".</summary>
/// <exampledoc>Heliod, the Warped Eclipse</exampledoc>
/// <examplecapture>your opponents have</examplecapture>
[Dependent]
public class PlayersHave : Glyph
{
    public override Nib[] Nibs => [Prop(Player), Alt("have", "has")];

    public WhichPlayer Player { get; set; }
}
