namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Illusionary Informant, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Illusionary Informant</exampledoc>
/// <examplecapture>if you do, look at the next card drafted by a player of your choice</examplecapture>
[TokenizationOrder(-1)]
public class IllusionaryInformantRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you do, look at the next card drafted by a player of your choice"];
}
