namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"The number of opponents being attacked", "the number of players being attacked".</summary>
/// <exampledoc>Pack Attack</exampledoc>
/// <examplecapture>the number of players being attacked</examplecapture>
[Dependent]
[RegexPattern("the number of (?:opponents|players) being attacked")]
public class PlayersBeingAttacked : Glyph;
