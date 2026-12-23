namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Your playing one of the cards just exiled for you to.</summary>
/// <exampledoc>Fires of Mount Doom</exampledoc>
/// <examplecapture>you play a card this way</examplecapture>
[Dependent]
public class PlaysCardThisWay : Glyph
{
    public override Nib[] Nibs => ["you play a card this way"];
}
