namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A benefit for each opponent dealt damage by one or more permanents of a kind.</summary>
/// <exampledoc>Malcolm, Keen-Eyed Navigator</exampledoc>
/// <examplecapture>whenever one or more pirates you control deal damage to your opponents, you create a treasure token for each opponent dealt damage</examplecapture>
public class OpponentsDealtDamage : Glyph
{
    public override Nib[] Nibs => ["whenever one or more", Plural(Prop(Kind)), "you control deal", Prop(Combat),
        "damage to", Alt("your opponents", "one or more of your opponents"), ",", Prop(Benefit)];

    public CreatureType Kind { get; set; }
    [RegexPattern("combat")]
    public bool Combat { get; set; }
    public DamageBenefit Benefit { get; set; }
}

public enum DamageBenefit
{
    [RegexPattern("you create a treasure token for each opponent dealt damage")]
    Treasure,
    [RegexPattern("exile the top card of each of those opponents' libraries")]
    ExileTop,
    [RegexPattern("you may draw cards equal to the number of opponents dealt damage this way")]
    Draw
}
