namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Timmerian Fiends, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Timmerian Fiends</exampledoc>
[Fallback]
public class TimmerianFiendsRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put the artifact card into your graveyard and", Nib.This, "from anywhere into that player's graveyard"];
}
