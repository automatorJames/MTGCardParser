namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Whether the damage just described got through to you: "it deals damage to you this way".</summary>
/// <exampledoc>Minion of Leshrac</exampledoc>
/// <examplecapture>this creature deals damage to you this way</examplecapture>
[Dependent]
public class DealsDamageToYouThisWay : Glyph
{
    public override Nib[] Nibs => [Prop(Source), "deals damage to you this way"];

    public OneOf<It, ThisCreature, This> Source { get; set; }
}
