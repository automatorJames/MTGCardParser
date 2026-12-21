namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The combat damage a creature just dealt to a player, as an amount: "the amount of damage it dealt to that player" ("surveil x, where x is …").</summary>
/// <exampledoc>Desmond Miles</exampledoc>
/// <examplecapture>the amount of damage it dealt to that player</examplecapture>
[Dependent]
public class DamageDealtToThatPlayer : Glyph
{
    public override Nib[] Nibs => ["the amount of damage", Pattern("(?:it|this creature|that creature)"), "dealt to that player"];
}
