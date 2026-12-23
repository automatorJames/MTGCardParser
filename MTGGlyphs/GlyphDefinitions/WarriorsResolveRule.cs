namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Warrior's Resolve, held whole with what it means.</summary>
/// <exampledoc>Warrior's Resolve</exampledoc>
[Fallback]
public class WarriorsResolveRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, if you control a creature with a +1/+1 counter on it that attacked this turn, draw a card"];

    // A creature you control with a +1/+1 counter that attacked this turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        new Ir.Draw(You, 1),
        new Ir.Controls(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [CardType.Creature],
                    With: [
                        new Ir.WithCounters(new("+1/+1", 1)),
                        new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["Attacked"]), "ThisTurn"))]))));
}
