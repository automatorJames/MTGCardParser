namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The reminder text of a Commander pairing ability: "(you can have two commanders if both have partner", "(you can have a background as a second commander".</summary>
/// <exampledoc>Clara Oswald</exampledoc>
/// <examplecapture>(you can have two commanders if the other is the doctor</examplecapture>
public class CommanderPairingReminder : Glyph
{
    public override Nib[] Nibs => [Alt("(you can have two commanders if both have partner", "(you can have two commanders if both have this ability",
        "(you can have two commanders if both have friends forever", "(you can have two commanders if the other is the doctor",
        "(you can have a background as a second commander")];
}
