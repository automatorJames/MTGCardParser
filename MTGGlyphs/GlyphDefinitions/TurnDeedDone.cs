namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Something done in a turn, as a condition: "you gained and lost life this turn", "you've activated a loyalty ability this turn", "you've drawn more than one card this turn", "a card was put into exile this turn".</summary>
/// <exampledoc>Lunar Convocation</exampledoc>
/// <examplecapture>you gained and lost life this turn</examplecapture>
[Dependent]
public class TurnDeedDone : Glyph
{
    public override Nib[] Nibs => [Prop(Deed), "this turn"];

    public TurnDeed Deed { get; set; }
}
