namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Prowl's and freerunning's condition: "if you dealt combat damage to a player this turn with a goblin or rogue", "… with an assassin or commander" (with two players and no commanders, an assassin).</summary>
/// <exampledoc>Auntie's Snitch</exampledoc>
/// <examplecapture>if you dealt combat damage to a player this turn with a goblin or rogue</examplecapture>
[Dependent]
public class ProwlCondition : Glyph
{
    public override Nib[] Nibs => ["if you dealt combat damage to a player this turn with", Pattern("an?"), Prop(Types), Prop(OrCommander)];

    public OneOf<ManyOf<CreatureType>, CreatureType?> Types { get; set; }
    [Optional]
    [RegexPattern("or commander")]
    public bool? OrCommander { get; set; }
}
