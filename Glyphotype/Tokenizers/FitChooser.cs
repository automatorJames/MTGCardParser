namespace Glyphotype.Tokenizers;

/// <summary>A type that fits a place in a text, with the glyph its match there makes.</summary>
internal sealed record Fit(RegexGraph Graph, Glyph Glyph);

/// <summary>Picks among the types that fit one place, where the <see cref="Tokenizer"/> otherwise takes the first in order. No grammar uses one: it exists to measure a choice by score against the order.</summary>
internal abstract class FitChooser
{
    /// <summary>The tier of <paramref name="type"/>: types are compared only within one, and the first in order with any fit is the one that counts. Each tier must be one unbroken run of the order.</summary>
    public abstract int TierOf(Type type);

    /// <summary>The one of <paramref name="fits"/> (two or more, in order) to take.</summary>
    public abstract Fit Choose(IReadOnlyList<Fit> fits);
}
