namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The attackers' power or toughness added up: "you attacked with creatures with total power 6 or greater this combat".</summary>
/// <exampledoc>Dauntless Survivor</exampledoc>
/// <examplecapture>you attacked with creatures with total power 6 or greater this combat</examplecapture>
[Dependent]
public class AttackedWithTotal : Glyph
{
    public override Nib[] Nibs => ["you attacked with creatures with total", Prop(Characteristic), Prop(Bound), Prop(Turn)];

    public Characteristic Characteristic { get; set; }
    public NumericBound Bound { get; set; }
    public TurnSpan Turn { get; set; }
}
