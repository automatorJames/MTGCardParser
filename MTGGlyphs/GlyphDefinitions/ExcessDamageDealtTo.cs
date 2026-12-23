namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Excess damage dealt to a permanent of a kind by the effect just described: "excess damage was dealt to a creature this way".</summary>
/// <exampledoc>Bottle-Cap Blast</exampledoc>
/// <examplecapture>excess damage was dealt to a permanent this way</examplecapture>
[Dependent]
public class ExcessDamageDealtTo : Glyph
{
    public override Nib[] Nibs => ["excess damage was dealt to", Prop(What), "this way"];

    public IndefinitePermanent What { get; set; }
}
