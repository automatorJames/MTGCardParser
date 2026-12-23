namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A characteristic the same as one of a permanent: "with mana value equal to jackal's power".</summary>
/// <exampledoc>Jackal, Genius Geneticist</exampledoc>
/// <examplecapture>with mana value equal to jackal's power</examplecapture>
[Dependent]
public class EqualToPermanents : Glyph
{
    public override Nib[] Nibs => ["with", Prop(Characteristic), "equal to", Prop(Permanent), "'s", Prop(Other)];

    public Characteristic Characteristic { get; set; }
    public OneOf<ThisCreature, ShortName> Permanent { get; set; }
    public Characteristic Other { get; set; }
}
