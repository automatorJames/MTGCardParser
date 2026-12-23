namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An odd or even number of counters: "if it has an odd number of counters on it, …".</summary>
/// <exampledoc>Sab-Sunen, Luxa Embodied</exampledoc>
/// <examplecapture>it has an odd number of counters on it</examplecapture>
[Dependent]
public class HasCountersOfParity : Glyph
{
    public override Nib[] Nibs => [Prop(Holder), "has an", Prop(Parity), "number of counters on", Prop(Itself)];

    public OneOf<PermanentPhrase, ShortName> Holder { get; set; }

    public ManaValueParity Parity { get; set; }

    public OneOf<It, PersonalPronoun> Itself { get; set; }
}
