namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Who put a counter, in "you put a counter on a creature this turn" and "a counter was put on {this} this turn".</summary>
public enum CounterPutBy
{
    [RegexPattern("you put a counter on")]
    YouPut,

    [RegexPattern("a counter was put on")]
    WasPut
}
