namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A creature narrowed by the base power and/or toughness it has: "with base power and toughness 2/2" (both), "with base power 1", "with base power or toughness 1" (either), "with base power or toughness 1 or less". (<see cref="WithBaseStats"/> is the stats a permanent becomes.)</summary>
/// <exampledoc>Duskana, the Rage Mother</exampledoc>
/// <examplecapture>with base power and toughness 2/2</examplecapture>
[Dependent]
public class HavingBaseStats : Glyph
{
    public override Nib[] Nibs => ["with base", Prop(Stat), Pattern("[0-9]+(?:/[0-9]+)?"), Prop(OrLess)];

    public PowerAndOrToughness Stat { get; set; }
    [Optional]
    [RegexPattern("or less")]
    public bool? OrLess { get; set; }
}
