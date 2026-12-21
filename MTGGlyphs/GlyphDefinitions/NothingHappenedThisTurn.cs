namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Something not having happened at all this turn, as a condition: "no creatures died this turn", "no permanents left the battlefield this turn".</summary>
/// <exampledoc>Titan Hunter</exampledoc>
/// <examplecapture>no creatures died this turn</examplecapture>
[Dependent]
public class NothingHappenedThisTurn : Glyph
{
    public override Nib[] Nibs => [Prop(Event), Prop(Turn)];

    public NegatedTurnEvent Event { get; set; }
    public TurnSpan Turn { get; set; }
}
