namespace Glyphotype.Attributes;

/// <summary>
/// When a glyph is tried: 0 and up before the unmarked ones, lowest first; negative after them, -1 before -2. Dependent
/// glyphs come after all of those where they are allowed, save for the last resorts (<see cref="LastResort"/> and below).
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public class TokenizationOrderAttribute : Attribute
{
    /// <summary>From here down a glyph is tried after the dependent ones as well: one with open slots that would take what any of them knows better. What fills a <see cref="DynamicGlyph"/> of such a glyph must be able to stand by itself: a top-level glyph, all of the text.</summary>
    public const int LastResort = -100;

    /// <summary>Whether <paramref name="type"/> is tried only after everything else.</summary>
    public static bool IsLastResort(Type type) => type?.GetCustomAttribute<TokenizationOrderAttribute>()?.Order <= LastResort;

    public int Order { get; set; }

    public TokenizationOrderAttribute(int order)
    {
        Order = order;
    }
}
