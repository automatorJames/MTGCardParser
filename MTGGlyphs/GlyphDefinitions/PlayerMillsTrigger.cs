namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A trigger on any player milling cards: "whenever a player mills a nonland card, …", "whenever a player mills one or more creature cards, …" - the cards put into a graveyard from a library, as "are milled" says it.</summary>
/// <exampledoc>Glowing One</exampledoc>
/// <examplecapture>whenever a player mills a nonland card, you gain 1 life</examplecapture>
public class PlayerMillsTrigger : Glyph
{
    public override Nib[] Nibs => [Alt("when", "whenever"), Prop(Player), Pattern("mills?"), Prop(Cards), ",", Prop(Effect)];

    public WhichPlayer Player { get; set; }
    public OneOf<OneOrMoreCards, AnyCard> Cards { get; set; }
    public DynamicGlyph Effect { get; set; }
}
