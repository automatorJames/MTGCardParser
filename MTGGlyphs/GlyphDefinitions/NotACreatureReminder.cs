namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Reminder text after a permanent is said to be another type and no longer a creature: "(it's not a creature".</summary>
/// <exampledoc>Enduring Curiosity</exampledoc>
/// <examplecapture>(it's not a creature</examplecapture>
public class NotACreatureReminder : Glyph
{
    public override Nib[] Nibs => ["(it's not a creature"];
}
