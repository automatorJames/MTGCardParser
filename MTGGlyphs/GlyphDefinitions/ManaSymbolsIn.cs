namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Mana symbols of a color in the mana costs of a group or of one object: "red mana symbols in the mana costs of permanents you control", "white mana symbol in its mana cost".</summary>
/// <exampledoc>Outrage Shaman</exampledoc>
/// <examplecapture>red mana symbols in the mana costs of permanents you control</examplecapture>
[Dependent]
public class ManaSymbolsIn : Glyph
{
    public override Nib[] Nibs => [Prop(Color), "mana", Plural("symbol"), "in", Prop(Costs)];

    public ManaColor Color { get; set; }

    public OneOf<ManaCostsOf, OwnManaCost> Costs { get; set; }
}
