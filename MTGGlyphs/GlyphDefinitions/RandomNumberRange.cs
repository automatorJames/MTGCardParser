namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A number chosen at random from a range: "a number from 0 to 5 chosen at random", "a number from 2 to 6 chosen at random".</summary>
/// <exampledoc>Saji's Torrent</exampledoc>
/// <examplecapture>a number from 0 to 5 chosen at random</examplecapture>
public class RandomNumberRange : Glyph
{
    public override Nib[] Nibs => ["a number from", Prop(Min), "to", Prop(Max), "chosen at random"];

    public Quantity Min { get; set; }
    public Quantity Max { get; set; }
}
