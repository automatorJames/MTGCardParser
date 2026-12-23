namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What a card is not, said after it: "card in a graveyard other than a basic land card", "all cards from target player's graveyard other than basic land cards".</summary>
/// <exampledoc>Extirpate</exampledoc>
/// <examplecapture>other than a basic land card</examplecapture>
[Dependent]
public class OtherThanBasicLand : Glyph
{
    public override Nib[] Nibs => [Pattern("other than (?:a )?basic land cards?")];
}
