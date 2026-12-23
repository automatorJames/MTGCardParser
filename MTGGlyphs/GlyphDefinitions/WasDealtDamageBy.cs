namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player having been dealt damage by something of a kind: "an opponent was dealt combat damage by a legendary creature this turn".</summary>
/// <exampledoc>Blitzball</exampledoc>
/// <examplecapture>an opponent was dealt combat damage by a legendary creature this turn</examplecapture>
[Dependent]
public class WasDealtDamageBy : Glyph
{
    public override Nib[] Nibs => ["an opponent was dealt", Prop(Kind), "damage by", Prop(Source), Prop(Turn)];

    [Optional]
    public DamageKind? Kind { get; set; }

    public OneOf<IndefinitePermanent, ASource> Source { get; set; }

    public TurnSpan Turn { get; set; }
}
