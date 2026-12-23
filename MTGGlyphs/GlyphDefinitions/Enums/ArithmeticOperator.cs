namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The operator between two amounts in a computed one: "plus", "minus", as in "1 plus the sacrificed creature's mana value", "the number of cards in their hand minus 4".</summary>
public enum ArithmeticOperator
{
    Plus,
    [RegexPattern("minus", "in excess of")]
    Minus
}
