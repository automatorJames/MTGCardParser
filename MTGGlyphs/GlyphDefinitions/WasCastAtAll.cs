namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Something having been cast, by anyone and from anywhere: "if it was cast, …".</summary>
/// <exampledoc>Wedding Ring</exampledoc>
/// <examplecapture>it was cast</examplecapture>
[Dependent]
public class WasCastAtAll : Glyph
{
    public override Nib[] Nibs => [Prop(Spell), Prop(Polarity), "cast"];

    public OneOf<It, PersonalPronoun, ThisCreature> Spell { get; set; }

    public PastPolarity Polarity { get; set; }
}
