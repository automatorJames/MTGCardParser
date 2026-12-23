namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A restriction on where the mana paid for a spell comes from: "spend only mana produced by basic lands to cast this spell".</summary>
/// <exampledoc>Imperiosaur</exampledoc>
/// <examplecapture>spend only mana produced by basic lands to cast this spell</examplecapture>
public class SpendOnlyManaProducedBy : Glyph
{
    public override Nib[] Nibs => ["spend only mana produced by", Prop(Sources), "to cast this spell"];

    public Permanents Sources { get; set; }
}
