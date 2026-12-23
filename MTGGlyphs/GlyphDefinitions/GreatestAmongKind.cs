namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"the greatest power among attacking creatures you control": the greatest of a characteristic among permanents of a kind, as what another characteristic is compared with. (<see cref="GreatestAmong"/> takes any group, and so can't be part of what narrows one.)</summary>
/// <exampledoc>Cosmic Cube</exampledoc>
/// <examplecapture>the greatest power among attacking creatures you control</examplecapture>
[Dependent]
[YieldsTo(typeof(Amount))]
public class GreatestAmongKind : Glyph
{
    public override Nib[] Nibs => ["the greatest", Prop(Characteristic), "among", Prop(Qualifiers), Prop(Kind), Prop(Controller)];

    public Characteristic Characteristic { get; set; }
    [Optional]
    public CompoundOf<QualifierWords> Qualifiers { get; set; }
    public PluralKind Kind { get; set; }
    [Optional]
    public ControlledBy Controller { get; set; }
}
