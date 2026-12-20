namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A trigger on the mana an ability just made, said after the mana: "when you spend this mana to cast a dragon creature spell, you gain 2 life", "when you spend this mana to cast a spell with mana value 6 or greater, draw a card", "when you spend this mana to cast an aura spell this turn, create a 1/1 red gremlin creature token".</summary>
/// <exampledoc>Scaled Nurturer</exampledoc>
/// <examplecapture>when you spend this mana to cast a dragon creature spell, you gain 2 life</examplecapture>
public class ManaSpentTrigger : Glyph
{
    public override Nib[] Nibs => [Alt("when you spend this mana to cast", "when that mana is spent to cast"), Prop(Spell), Prop(ThisTurn), ",", Prop(Effect)];

    public IndefiniteSpell Spell { get; set; }
    [Optional]
    [RegexPattern("this turn")]
    public bool? ThisTurn { get; set; }
    public DynamicGlyph Effect { get; set; }
}
