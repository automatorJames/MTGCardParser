namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card that counts, in a graveyard, as one of another name for the spells of that name: "if this card is in a graveyard, effects from spells named flame burst count it as a card named flame burst".</summary>
/// <exampledoc>Pardic Firecat</exampledoc>
/// <examplecapture>if this card is in a graveyard, effects from spells named flame burst count it as a card named flame burst</examplecapture>
public class CountsAsCardNamed : Glyph
{
    public override Nib[] Nibs => ["if this card is in a graveyard, effects from spells named", Pattern("[a-z][a-z'-]*(?: (?!count )[a-z'-]+)*"), "count it as a card named", Pattern("[a-z][a-z' -]*")];
}
