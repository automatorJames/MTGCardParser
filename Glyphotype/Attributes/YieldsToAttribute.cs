namespace Glyphotype.Attributes;

/// <summary>
/// Where this glyph and another of the same <see cref="TokenizationPlace"/> both fit a text, the other reads it. The others can be named together, and each be
/// <list type="bullet">
/// <item>a glyph: <c>[YieldsTo(typeof(PetNaps))]</c>;</item>
/// <item>every glyph that carries a marker: <c>[YieldsTo(typeof(IChore))]</c>; or</item>
/// <item>every other glyph: <c>[YieldsTo(typeof(Glyph))]</c>, for one so general that whatever else fits knows better.</item>
/// </list>
/// Two glyphs that yield to the same marker, or both to every other, say nothing about each other by it. And a glyph that
/// is named is stronger than a marker: where A yields to all that carry a marker, and one of those yields to A by name, A goes
/// first. Marks that go around in a circle are an error when the grammar is built, as is one that names a glyph of another place.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class YieldsToAttribute : Attribute
{
    /// <summary>The names of the glyphs and markers, or that of <see cref="Glyph"/> itself for every other glyph. One the grammar doesn't have says nothing.</summary>
    public IReadOnlyList<string> Names { get; }

    public YieldsToAttribute(params Type[] types) => Names = types.Select(x => x.Name).ToArray();

    /// <summary>By name, for a glyph built from a definition, whose types don't exist yet.</summary>
    public YieldsToAttribute(params string[] names) => Names = names;
}
