namespace Glyphotype.Attributes;

/// <summary>
/// When a glyph is tried: the first that fits a text takes it, so the place says who goes first where several fit. The
/// places are tried in the order they are listed here, and a glyph is given one by an attribute, or by none.
/// <para>
/// Within a place, a glyph is tried after those it <see cref="YieldsToAttribute">yields to</see>, and otherwise by name. That
/// last is only so that the order is always the same, and must never matter: two glyphs that fit the same text and mean
/// different things by it need a <see cref="YieldsToAttribute"/> to say which reads it, and <see cref="TieFinder"/> finds
/// those that have none.
/// </para>
/// </summary>
public enum TokenizationPlace
{
    /// <summary><see cref="WholeLineAttribute"/>.</summary>
    WholeLine,

    /// <summary>No attribute: where a glyph belongs unless it says otherwise.</summary>
    Ordinary,

    /// <summary><see cref="FallbackAttribute"/>.</summary>
    Fallback,

    /// <summary><see cref="DependentAttribute"/>, where dependent glyphs are tried at all: for what fills an open slot (see <see cref="DynamicGlyph"/>).</summary>
    Dependent,

    /// <summary><see cref="LastResortAttribute"/>.</summary>
    LastResort,
}

/// <summary>Gives a glyph a <see cref="TokenizationPlace"/> of its own. Only a top-level glyph can have one: a dependent glyph's place is that of all dependent glyphs.</summary>
[AttributeUsage(AttributeTargets.Class)]
public abstract class TokenizationPlaceAttribute(TokenizationPlace place) : Attribute
{
    public TokenizationPlace Place { get; } = place;
}

/// <summary>
/// A glyph that states a whole line, tried before every other. It reads nothing else: not one clause of a longer line, and not
/// what fills an open slot. So it can hold a line that means more, or something else, than its words do elsewhere.
/// </summary>
public sealed class WholeLineAttribute() : TokenizationPlaceAttribute(TokenizationPlace.WholeLine);

/// <summary>A glyph for what the ordinary ones can't read yet, such as a clause held as one literal: tried after all of those, so that it gives way as soon as one of them can.</summary>
public sealed class FallbackAttribute() : TokenizationPlaceAttribute(TokenizationPlace.Fallback);

/// <summary>
/// A glyph with open slots that would take what any other knows better, tried after everything else, the dependent glyphs
/// included. What fills a <see cref="DynamicGlyph"/> of it must be able to stand by itself: a top-level glyph, all of the text.
/// </summary>
public sealed class LastResortAttribute() : TokenizationPlaceAttribute(TokenizationPlace.LastResort);
