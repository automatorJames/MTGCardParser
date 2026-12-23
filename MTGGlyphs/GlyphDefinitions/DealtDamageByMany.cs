namespace MTGGlyphs.GlyphDefinitions;

/// <summary>You having been dealt damage by several permanents: "you've been dealt damage by two or more creatures this turn".</summary>
/// <exampledoc>Inferno Trap</exampledoc>
/// <examplecapture>you've been dealt damage by two or more creatures this turn</examplecapture>
[Dependent]
public class DealtDamageByMany : Glyph
{
    public override Nib[] Nibs => ["you've been dealt damage by", Prop(Count), "or more", Prop(Sources), Prop(Turn)];

    public Quantity Count { get; set; }
    public PluralKind Sources { get; set; }
    public TurnSpan Turn { get; set; }
}
