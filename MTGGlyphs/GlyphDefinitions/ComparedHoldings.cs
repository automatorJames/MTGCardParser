namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player controlling more or fewer of a kind than you: "who control more lands than you".</summary>
/// <exampledoc>Priest of the Blessed Graf</exampledoc>
/// <examplecapture>who control more lands than you</examplecapture>
[Dependent]
public class ComparedHoldings : Glyph
{
    public override Nib[] Nibs => ["who", Pattern("controls?"), Prop(Comparison), Prop(Kind), "than you"];

    public MoreOrFewer Comparison { get; set; }

    public PluralKind Kind { get; set; }
}
