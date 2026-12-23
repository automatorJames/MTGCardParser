namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card returned from where it is to the battlefield, which goes without saying: "return that card under your control with a finality counter on it".</summary>
/// <exampledoc>Meathook Massacre II</exampledoc>
/// <examplecapture>return that card under your control with a finality counter on it</examplecapture>
public class ReturnUnderControl : Glyph, IPredicate
{
    public override Nib[] Nibs => ["return", Prop(Returned), Prop(Control), Prop(WithCounters)];

    public PermanentPhrase Returned { get; set; }

    public UnderControlOf Control { get; set; }

    [Optional]
    public EntersWithCounters WithCounters { get; set; }
}
