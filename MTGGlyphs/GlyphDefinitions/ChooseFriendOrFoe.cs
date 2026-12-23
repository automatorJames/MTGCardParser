namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Naming each player a friend or a foe, which the sentences after it speak of: "for each player, choose friend or foe".</summary>
/// <exampledoc>Pir's Whim</exampledoc>
/// <examplecapture>for each player, choose friend or foe</examplecapture>
public class ChooseFriendOrFoe : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["for each player, choose friend or foe"];
}
