namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A spell narrowed by not being its caster's first of the turn: "other than your first spell each turn", as in "whenever you cast a spell other than your first spell each turn".</summary>
public enum SpellNotFirst
{
    [RegexPattern("other than your first spell (each|this) turn")]
    OtherThanFirst
}
