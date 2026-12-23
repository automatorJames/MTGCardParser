namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A characteristic being one number, or odd or even: "its power is exactly 20", "her power is 2", "its mana value is odd".</summary>
/// <exampledoc>Yennett, Cryptic Sovereign</exampledoc>
/// <examplecapture>its mana value is odd</examplecapture>
[Dependent]
public class CharacteristicIs : Glyph
{
    public override Nib[] Nibs => [Prop(Object), Prop(Characteristic), Prop(Tense), Prop(Value)];

    public OneOf<Its, ObjectPossessive, PersonalPossessive> Object { get; set; }

    public Characteristic Characteristic { get; set; }

    public StateTense Tense { get; set; }

    public OneOf<ManaValueParity?, ExactNumber> Value { get; set; }
}
