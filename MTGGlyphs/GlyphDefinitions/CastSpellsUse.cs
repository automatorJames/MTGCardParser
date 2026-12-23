namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Spending mana to cast spells: "cast a creature spell", "cast artifact spells", "cast a creature spell of the chosen type", "cast spells from your graveyard", a list of alternatives ("cast a dragon spell or an omen spell", "cast spells with mana value 5 or greater or spells with {x} in their mana costs"), narrowed twice ("a spell that's one or more colors without {x} in its mana cost"), or "to cast …" after "or".</summary>
/// <exampledoc>Ancient Ziggurat</exampledoc>
/// <examplecapture>cast a creature spell</examplecapture>
[Dependent]
public class CastSpellsUse : Glyph
{
    public override Nib[] Nibs => [Opt("to"), "cast", Prop(Spells), Prop(Narrowed), Prop(Symbol)];

    public OneOf<IndefiniteSpell, PlayableCards, ManyOf<IndefiniteSpell>, ManyOf<PlayableCards>, YourCommander> Spells { get; set; }
    [Optional]
    public SpellNarrowing Narrowed { get; set; }
    [Optional]
    public SymbolInManaCost Symbol { get; set; }
}
