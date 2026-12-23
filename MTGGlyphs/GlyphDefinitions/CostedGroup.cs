namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What a cost change applies to, taken one by one or by whose it is: "each creature spell you cast", "each spell cast this way", "enchanted artifact's activated abilities".</summary>
/// <exampledoc>Goblin Anarchomancer</exampledoc>
/// <examplecapture>each spell you cast that's red or green</examplecapture>
[Dependent]
public class CostedGroup : GlyphOneOf
{
    public SpellCastThisWay CastThisWay { get; set; }
    public EachSpellCast Each { get; set; }
    public AttachedsAbilities AttachedsAbilities { get; set; }
}
