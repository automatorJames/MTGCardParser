namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A creature that turned from a Saga starting over as one: "exile Shiva, then return it to the battlefield (front face up)".</summary>
/// <exampledoc>Shiva, Warden of Ice</exampledoc>
/// <examplecapture>exile {this}, then return it to the battlefield (front face up)</examplecapture>
public class ExileThisThenReturn : Glyph
{
    public override Nib[] Nibs => ["exile", Nib.This, ", then return it to the battlefield (front face up)"];
}
