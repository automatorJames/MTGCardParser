namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Fugitive of the Judoon, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Fugitive of the Judoon</exampledoc>
/// <examplecapture>i — create a 1/1 white human creature token with ward {2} and a 4/4 white alien rhino creature token</examplecapture>
[TokenizationOrder(-1)]
public class FugitiveOfTheJudoonRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["i — create a 1/1 white human creature token with ward {2} and a 4/4 white alien rhino creature token"];
}
