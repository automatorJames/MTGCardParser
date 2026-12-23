namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Join forces: "starting with you, each player may pay any amount of mana", "each player starting with you may pay any amount of mana". Each player in turn pays as much as they choose; what follows reads "the total amount of mana paid this way".</summary>
/// <exampledoc>Minds Aglow</exampledoc>
/// <examplecapture>starting with you, each player may pay any amount of mana</examplecapture>
[YieldsTo(typeof(SubjectDoes))]
public class EachPlayerPaysAnyMana : Glyph
{
    public override Nib[] Nibs => [Prop(Leading), "each player", Prop(Trailing), "may pay any amount of mana"];

    [Optional]
    [RegexPattern("starting with you,")]
    public bool? Leading { get; set; }
    [Optional]
    [RegexPattern("starting with you")]
    public bool? Trailing { get; set; }
}
