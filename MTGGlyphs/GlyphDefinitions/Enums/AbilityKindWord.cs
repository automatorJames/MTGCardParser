namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The class of an activated ability as a trigger names one: "a loyalty ability", "a mana ability", as in "whenever you activate a loyalty ability" or "that isn't a mana ability".</summary>
public enum AbilityKindWord
{
    Loyalty,
    Mana,
    [RegexPattern("power-up")]
    PowerUp
}
