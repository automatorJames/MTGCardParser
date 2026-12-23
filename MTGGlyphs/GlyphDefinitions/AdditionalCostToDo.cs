namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Something besides mana that spells or abilities cost more: "spells your opponents cast that target this creature cost an additional 3 life to cast", "activated abilities of nontoken rebels cost an additional sacrifice a land to activate", "spells cost an additional sacrifice a swamp to cast for each black mana symbol in their mana costs".</summary>
/// <exampledoc>Terror of the Peaks</exampledoc>
/// <examplecapture>spells your opponents cast that target this creature cost an additional 3 life to cast</examplecapture>
public class AdditionalCostToDo : Glyph
{
    public override Nib[] Nibs => [Prop(Of), "cost an additional", Prop(Cost), Prop(Action), Prop(PerBlackSymbol)];

    public OneOf<SpellsCast, ActivatedAbilitiesOfGroup, AbilitiesOfThisLand, AbilitiesOfKind> Of { get; set; }
    public OneOf<LifeQuantity, Sacrifice> Cost { get; set; }
    public CostedAction Action { get; set; }
    [RegexPattern("for each black mana symbol in their (?:mana|activation) costs")]
    public bool PerBlackSymbol { get; set; }
}
