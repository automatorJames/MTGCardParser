namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"A" or "an", where it stands for a number beside "three or more".</summary>
public enum OneArticle
{
    [RegexPattern("an?")]
    A
}
