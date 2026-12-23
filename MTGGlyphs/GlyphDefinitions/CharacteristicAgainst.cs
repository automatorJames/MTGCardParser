namespace MTGGlyphs.GlyphDefinitions;

/// <summary>One object's characteristic against another's: "that creature's power is greater than this creature's", "its toughness is greater than this creature's toughness".</summary>
/// <exampledoc>Pelt Collector</exampledoc>
/// <examplecapture>that creature's power is greater than this creature's</examplecapture>
[Dependent]
public class CharacteristicAgainst : Glyph
{
    public override Nib[] Nibs => [Prop(Object), Prop(Characteristic), "is", Prop(Comparison), "than", Prop(Other), Prop(OtherCharacteristic)];

    public OneOf<Its, ObjectPossessive> Object { get; set; }

    public Characteristic Characteristic { get; set; }

    public Comparison Comparison { get; set; }

    public ObjectPossessive Other { get; set; }

    [Optional]
    public Characteristic? OtherCharacteristic { get; set; }
}
