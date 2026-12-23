namespace MTGGlyphs.GlyphDefinitions;

/// <summary>How much damage sources of a kind that you controlled have dealt: "red sources you controlled dealt 4 or more noncombat damage this turn".</summary>
/// <exampledoc>Temple of Power</exampledoc>
/// <examplecapture>red sources you controlled dealt 4 or more noncombat damage this turn</examplecapture>
[Dependent]
public class SourcesDealtDamage : Glyph
{
    public override Nib[] Nibs => [Prop(Qualifiers), "sources you controlled dealt", Prop(Amount), "or more", Prop(Kind), "damage", Prop(Turn)];

    [Optional]
    public QualifierWords Qualifiers { get; set; }

    public Quantity Amount { get; set; }

    [Optional]
    public DamageKind? Kind { get; set; }

    public TurnSpan Turn { get; set; }
}
