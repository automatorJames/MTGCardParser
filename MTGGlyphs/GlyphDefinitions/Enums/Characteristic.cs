namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A measurable or comparable characteristic of an object or player: "power", "toughness", "mana value", "life total", "name", as in "its power", "with toughness 3 or greater", "tied for lowest life total", "with the same name".</summary>
public enum Characteristic
{
    Power,
    Toughness,
    ManaValue,
    LifeTotal,
    Name,

    [RegexPattern("base power")]
    BasePower,

    Loyalty
}
