namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"cards looked at while scrying this way", "card looked at while scrying this way": how many cards the scry that triggered the ability looked at (after "the number of" or "for each").</summary>
/// <exampledoc>Elrond, Master of Healing</exampledoc>
/// <examplecapture>cards looked at while scrying this way</examplecapture>
[Dependent]
public class CardsLookedAtWhileScrying : Glyph
{
    public override Nib[] Nibs => [Alt("cards", "card"), "looked at while scrying this way"];
}
