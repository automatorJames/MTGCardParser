namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"you've been attacked this step": a player under attack, as a condition on casting a spell or activating an ability during the declare attackers step (the Portal fogs and combat tricks).</summary>
/// <exampledoc>Just Fate</exampledoc>
/// <examplecapture>you've been attacked this step</examplecapture>
[Dependent]
public class BeenAttacked : Glyph
{
    public override Nib[] Nibs => ["you've been attacked this step"];
}
