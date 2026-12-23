namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What the members of a group have in common, after "you control three or more lands …": "with the same name", "that share a creature type".</summary>
public enum GroupSharing
{
    [RegexPattern("with the same name", "with the same name as one another")]
    Name,

    [RegexPattern("that share a creature type")]
    CreatureType,

    [RegexPattern("that share a color")]
    Color
}
