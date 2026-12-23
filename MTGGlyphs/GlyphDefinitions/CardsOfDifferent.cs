namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Cards with so many different values among them, revealed or exiled: "cards with at least six different mana values are revealed this way", "cards with five or more different mana values are exiled with {this}".</summary>
/// <exampledoc>Atemsis, All-Seeing</exampledoc>
/// <examplecapture>cards with at least six different mana values are revealed this way</examplecapture>
[Dependent]
public class CardsOfDifferent : Glyph
{
    public override Nib[] Nibs => ["cards with", Prop(Count), "different", Plural(Prop(Characteristic)), "are", Prop(Where)];

    public OneOf<AtLeastQuantity, AtLeastCount> Count { get; set; }

    public Characteristic Characteristic { get; set; }

    public OneOf<RevealedThisWay?, ExiledWithIt> Where { get; set; }
}
