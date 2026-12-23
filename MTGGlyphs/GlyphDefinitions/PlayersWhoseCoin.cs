namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The players a flip came up one way for: "each player whose coin comes up tails".</summary>
/// <exampledoc>Goblin Assassin</exampledoc>
/// <examplecapture>each player whose coin comes up tails</examplecapture>
[Dependent]
public class PlayersWhoseCoin : Glyph
{
    public override Nib[] Nibs => [Prop(Player), "whose coin comes up", Alt("tails", "heads")];

    public WhichPlayer Player { get; set; }
}
