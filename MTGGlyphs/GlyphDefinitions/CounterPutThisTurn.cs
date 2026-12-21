namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A counter having been put on a permanent this turn, as a condition: "you put a counter on a creature this turn", "a counter was put on {this} this turn", "a counter was put on wakka this turn" (a legend's short name).</summary>
/// <exampledoc>Lord Jyscal Guado</exampledoc>
/// <examplecapture>you put a counter on a creature this turn</examplecapture>
[Dependent]
public class CounterPutThisTurn : Glyph
{
    public override Nib[] Nibs => [Prop(Placer), Prop(Who), Prop(Turn)];

    public CounterPutBy Placer { get; set; }
    /// <summary>"A counter was put on wakka this turn": a legend by its short name, after every other subject.</summary>
    public OneOf<Subject, ShortName> Who { get; set; }
    public TurnSpan Turn { get; set; }
}
