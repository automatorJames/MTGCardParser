namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Realm Seekers, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Realm Seekers</exampledoc>
/// <examplecapture>this creature enters with x +1/+1 counters on it, where x is the total number of cards in all players' hands</examplecapture>
[TokenizationOrder(-9)]
public class RealmSeekersRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature enters with x +1/+1 counters on it, where x is the total number of cards in all players' hands"];
}
