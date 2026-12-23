namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An amount with the moment it is counted said after it: "the number of bobbleheads you control as you activate this ability".</summary>
/// <exampledoc>Agility Bobblehead</exampledoc>
/// <examplecapture>the number of bobbleheads you control as you activate this ability</examplecapture>
[Dependent]
public class AmountAsResolved : Glyph
{
    public override Nib[] Nibs => [Prop(Amount), Alt("as you activate this ability", "as this ability resolves", "as this spell resolves")];

    public OneOf<NumberOf, GreatestAmong, TotalOf, CharacteristicOf, CharacteristicOfObject> Amount { get; set; }
}
