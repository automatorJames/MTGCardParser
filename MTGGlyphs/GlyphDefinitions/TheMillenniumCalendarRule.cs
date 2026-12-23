namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of The Millennium Calendar, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>The Millennium Calendar</exampledoc>
[Fallback]
public class TheMillenniumCalendarRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when there are 1,000 or more time counters on", Nib.This, ", sacrifice it and each opponent loses 1,000 life"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ConditionEvent(new Ir.HasCountersCondition(ThisCard, new("time", 1000, Bound: "OrMore"), Tense: "Has")),
        Steps(new Ir.Sacrifice(You, ThisCard), new Ir.LoseLife(Player(Ir.PlayerKind.EachOpponent), 1000)));
}
