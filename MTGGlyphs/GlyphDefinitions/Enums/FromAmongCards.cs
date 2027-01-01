namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The set of cards spells are cast from: "from among them", "from among those cards", "from among the exiled cards", "from among cards exiled this way", "from among cards exiled with this creature", or "from among other cards exiled with" it than the one just exiled - "cast an instant or sorcery spell from among them".</summary>
public enum FromAmongCards
{
    [RegexPattern("from among (?:them|those (?:exiled )?cards|the copies|the (?:revealed|exiled) cards|(?:the )?(?:nonland )?cards (?:exiled|revealed) this way)")]
    AmongThem,

    [RegexPattern(@"from among cards exiled with (?:this \w+|it)")]
    AmongExiledWithThis,

    [RegexPattern(@"from among other cards exiled with (?:this \w+|it)")]
    AmongOtherExiledWithThis
}
