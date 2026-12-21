namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A spell narrowed by being cast while a combat is under way: "during combat", as in "whenever you cast a spell during combat".</summary>
public enum SpellCastInCombat
{
    [RegexPattern("during combat")]
    DuringCombat
}
