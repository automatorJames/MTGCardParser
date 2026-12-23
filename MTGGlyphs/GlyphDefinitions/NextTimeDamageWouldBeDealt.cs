namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A one-shot replacement on the next damage something would be dealt: "the next time damage would be dealt to target creature this turn, destroy that creature instead".</summary>
/// <exampledoc>Kill-Suit Cultist</exampledoc>
/// <examplecapture>the next time damage would be dealt to target creature this turn, destroy that creature instead</examplecapture>
public class NextTimeDamageWouldBeDealt : Glyph
{
    public override Nib[] Nibs => ["the next time", Prop(Kind), "damage would be dealt to", Prop(Recipient), "this turn,", Prop(Replacement)];

    [Optional]
    public DamageKind? Kind { get; set; }
    public Recipient Recipient { get; set; }
    public DynamicGlyph Replacement { get; set; }
}
