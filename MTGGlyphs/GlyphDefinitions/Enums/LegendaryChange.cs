namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The rider on a token copy that changes whether it is legendary: "except it isn't legendary", "except it's legendary".</summary>
public enum LegendaryChange
{
    [RegexPattern("except (that )?(it|the token|the copy) (isn't|is not) legendary", "except (it's|they're) not legendary", "except (they|the tokens|those creatures) aren't legendary")]
    NotLegendary,

    [RegexPattern("except it's legendary")]
    Legendary
}
