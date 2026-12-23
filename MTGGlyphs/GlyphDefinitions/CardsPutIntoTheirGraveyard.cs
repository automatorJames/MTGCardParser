namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A number of cards having been put into an opponent's graveyard: "an opponent had three or more cards put into their graveyard from anywhere this turn".</summary>
/// <exampledoc>Ravenous Trap</exampledoc>
/// <examplecapture>an opponent had three or more cards put into their graveyard from anywhere this turn</examplecapture>
[Dependent]
public class CardsPutIntoTheirGraveyard : Glyph
{
    public override Nib[] Nibs => ["an opponent had", Prop(Count), "or more cards put into their graveyard from anywhere", Prop(Turn)];

    public Quantity Count { get; set; }
    public TurnSpan Turn { get; set; }
}
