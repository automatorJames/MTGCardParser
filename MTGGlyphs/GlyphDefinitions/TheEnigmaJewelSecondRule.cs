namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of The Enigma Jewel, held whole with what it means.</summary>
/// <exampledoc>The Enigma Jewel // Locus of Enlightenment</exampledoc>
[Fallback]
public class TheEnigmaJewelSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["craft with four or more nonlands with activated abilities {8}{u} ({8}{u}, exile this artifact, exile the four or more from among other permanents you control and/or cards in your graveyard: return this card transformed under its owner's control"];

    // Craft with its materials as a parameter KeywordAbilities reads.
    public Ir.IrNode Means => new Ir.KeywordLine(
        [new("Craft", Cost: new Ir.PayMana(["{8}", "{u}"]), Parameter: "four or more nonlands with activated abilities")]);
}
