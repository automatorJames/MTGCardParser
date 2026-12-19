namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Boss's Chauffeur, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Boss's Chauffeur</exampledoc>
/// <examplecapture>this creature enters with a number of +1/+1 counters on it equal to one plus the number of other creatures you control</examplecapture>
[TokenizationOrder(-1)]
public class BosssChauffeurRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature enters with a number of +1/+1 counters on it equal to one plus the number of other creatures you control"];
}
