namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A library searched for a number of cards defined on the spot: "search target player's library for up to x cards, where x is the number of swamps you control, and exile them".</summary>
/// <exampledoc>Nightmare Incursion</exampledoc>
/// <examplecapture>search target player's library for up to x cards, where x is the number of swamps you control, and exile them</examplecapture>
public class SearchForXCards : Glyph
{
    public override Nib[] Nibs => ["search", Prop(Library), "for", Prop(UpTo), "x cards, where x is", Prop(Amount), ", and exile them"];

    public PlayersZone Library { get; set; }

    [RegexPattern("up to")]
    public bool UpTo { get; set; }

    public Amount Amount { get; set; }
}
