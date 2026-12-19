namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Walker tokens' reminder text: "(they're 2/2 black zombie creatures", "(it's a 2/2 black zombie creature". Walker is a predefined token here (PredefinedToken), so the reminder says nothing the lowering needs.</summary>
/// <exampledoc>Enkira, Hostile Scavenger</exampledoc>
/// <examplecapture>(they're 2/2 black zombie creatures</examplecapture>
public class WalkerReminder : Glyph
{
    public override Nib[] Nibs => [Alt("(they're 2/2 black zombie creatures", "(it's a 2/2 black zombie creature")];
}
