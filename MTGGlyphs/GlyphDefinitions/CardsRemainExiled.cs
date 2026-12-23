namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Whether any of the cards exiled before are in exile still: "any of those cards remain exiled".</summary>
/// <exampledoc>Mnemonic Betrayal</exampledoc>
/// <examplecapture>any of those cards remain exiled</examplecapture>
[Dependent]
public class CardsRemainExiled : Glyph
{
    public override Nib[] Nibs => ["any of those cards remain exiled"];
}
