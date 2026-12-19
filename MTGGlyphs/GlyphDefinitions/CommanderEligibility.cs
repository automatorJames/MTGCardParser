namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card that may be a Commander deck's commander though it isn't a legendary creature: "{this} can be your commander". It means nothing outside a Commander game.</summary>
/// <exampledoc>Tevesh Szat, Doom of Fools</exampledoc>
/// <examplecapture>{this} can be your commander</examplecapture>
public class CommanderEligibility : Glyph
{
    public override Nib[] Nibs => [Nib.This, "can be your commander"];
}
