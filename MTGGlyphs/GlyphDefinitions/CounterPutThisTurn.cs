namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A counter having been put on a permanent this turn, as a condition: "you put a counter on a creature this turn", "a counter was put on {this} this turn".</summary>
/// <exampledoc>Lord Jyscal Guado</exampledoc>
/// <examplecapture>you put a counter on a creature this turn</examplecapture>
[Dependent]
public class CounterPutThisTurn : Glyph
{
    public override Nib[] Nibs => [Prop(Placer), Prop(Who), Prop(Turn)];

    public CounterPutBy Placer { get; set; }
    public Subject Who { get; set; }
    public TurnSpan Turn { get; set; }
}
