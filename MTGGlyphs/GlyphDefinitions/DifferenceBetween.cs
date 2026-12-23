namespace MTGGlyphs.GlyphDefinitions;

/// <summary>How far apart two amounts are: "the difference between its power and toughness", "the difference between your life total and target player's life total".</summary>
/// <exampledoc>Jaws of Defeat</exampledoc>
/// <examplecapture>the difference between that creature's power and its toughness</examplecapture>
[Dependent]
public class DifferenceBetween : Glyph
{
    public override Nib[] Nibs => ["the difference between", Prop(First), "and", Prop(Second)];

    public OneOf<CharacteristicOf, LifeTotalOf> First { get; set; }

    public OneOf<CharacteristicOf, LifeTotalOf, Characteristic?> Second { get; set; }
}
