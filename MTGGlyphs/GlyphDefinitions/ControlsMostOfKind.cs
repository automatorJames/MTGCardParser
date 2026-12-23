namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Controlling more of a kind than any other player, or as many, after "who": "controls the most creatures".</summary>
/// <exampledoc>No Witnesses</exampledoc>
/// <examplecapture>controls the most creatures</examplecapture>
[Dependent]
public class ControlsMostOfKind : Glyph
{
    public override Nib[] Nibs => ["controls the", Alt("most", "fewest"), Prop(Kind)];

    public PluralKind Kind { get; set; }
}
