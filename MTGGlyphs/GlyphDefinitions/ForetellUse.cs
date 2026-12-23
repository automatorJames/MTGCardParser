namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Spending mana to foretell: "foretell cards", "foretell a card from your hand".</summary>
/// <exampledoc>Karfell Harbinger</exampledoc>
/// <examplecapture>foretell a card from your hand</examplecapture>
[Dependent]
public class ForetellUse : Glyph
{
    public override Nib[] Nibs => [Opt("to"), Alt("foretell cards", "foretell a card from your hand")];

}
