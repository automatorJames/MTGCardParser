namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What a devour keyword sacrifices when it isn't creatures: "devour food 3", "devour artifact 1", "devour land 3".</summary>
public enum DevouredKind
{
    [RegexPattern("artifact")]
    Artifact,

    [RegexPattern("food")]
    Food,

    [RegexPattern("land")]
    Land
}
