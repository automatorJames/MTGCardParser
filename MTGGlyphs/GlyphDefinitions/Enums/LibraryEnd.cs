namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Which end of a library cards go to, after "on": "the bottom" ("on the bottom of your library"), "top" ("on top of their library"), the owner's pick "their choice of the top or bottom", or that of whose spell or ability it is, "your choice of the top or bottom".</summary>
public enum LibraryEnd
{
    [RegexPattern("the bottom")]
    Bottom,

    Top,

    [RegexPattern("their choice of the top or bottom")]
    TopOrBottom,

    [RegexPattern("your choice of the top or bottom")]
    TopOrBottomAsYouChoose
}
