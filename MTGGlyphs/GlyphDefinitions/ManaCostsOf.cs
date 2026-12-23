namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The mana costs of a group: "the mana costs of permanents you control".</summary>
/// <exampledoc>Outrage Shaman</exampledoc>
/// <examplecapture>the mana costs of permanents you control</examplecapture>
[Dependent]
public class ManaCostsOf : Glyph
{
    public override Nib[] Nibs => ["the mana costs of", Prop(Objects)];

    public OneOf<CardsInZone, HandledObject, Permanents> Objects { get; set; }
}
