namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Agent Maria Hill, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Agent Maria Hill</exampledoc>
[Fallback]
public class AgentMariaHillRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever", Nib.This, "becomes tapped to pay a teamwork cost, put a +1/+1 counter on her and draw a card"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["BecomesTappedToPayATeamworkCost"]),
        Steps(new Ir.PutCounters(ThisCard, new("+1/+1", 1)), new Ir.Draw(You, 1)));
}
