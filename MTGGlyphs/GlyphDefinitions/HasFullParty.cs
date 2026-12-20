namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Whether a player's party is full (a cleric, a rogue, a warrior and a wizard among the creatures they control): "you have a full party", "you don't have a full party".</summary>
/// <exampledoc>The Destined Warrior</exampledoc>
/// <examplecapture>you have a full party</examplecapture>
public class HasFullParty : Glyph
{
    public override Nib[] Nibs => [Prop(Player), Prop(Dont), Pattern("ha(?:s|ve)"), "a full party"];

    public WhichPlayer Player { get; set; }
    [Optional]
    [RegexPattern("(?:don't|doesn't)")]
    public bool? Dont { get; set; }
}
