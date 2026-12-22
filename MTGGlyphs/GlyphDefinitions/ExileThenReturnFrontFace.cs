namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A Saga on a card's back face starting the card over: "exile this saga, then return it to the battlefield (front face up)".</summary>
/// <exampledoc>Sheoldred // The True Scriptures</exampledoc>
/// <examplecapture>exile this saga, then return it to the battlefield (front face up)</examplecapture>
public class ExileThenReturnFrontFace : Glyph
{
    public override Nib[] Nibs => ["exile this saga, then return it to the battlefield (front face up)"];
}
