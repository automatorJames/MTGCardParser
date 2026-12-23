namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A characteristic a thing has or had, compared with another's: "it had power greater than {this}'s power".</summary>
/// <exampledoc>Drizzt Do'Urden</exampledoc>
/// <examplecapture>it had power greater than drizzt's power</examplecapture>
[Dependent]
public class HadMoreThan : Glyph
{
    public override Nib[] Nibs => [Prop(Object), Pattern("ha[sd]"), Prop(Characteristic), Prop(Comparison), "than", Prop(Against)];

    public OneOf<It, ThatCardPhrase, ThatCard> Object { get; set; }

    public Characteristic Characteristic { get; set; }

    public Comparison Comparison { get; set; }

    [InPassing]
    public CharacteristicOf Against { get; set; }
}
