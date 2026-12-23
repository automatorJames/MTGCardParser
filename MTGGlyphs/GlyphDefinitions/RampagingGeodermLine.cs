namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rampaging Geoderm, held whole with what it means.</summary>
/// <exampledoc>Rampaging Geoderm</exampledoc>
[WholeLine]
public class RampagingGeodermLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you attack, target attacking creature gets +1/+1 until end of turn. if it's attacking a battle, put a +1/+1 counter on it instead"];

    // The battle-attacking counter variant is not represented.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "Attacks"),
        new Ir.Conditional(
            new Ir.IsKind(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], [CombatState.Attacking]), Binding: "#1"),
                [],
                Qualified: new(With: [new Ir.InCombatWith(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Battle])), "Attacking")])),
            new Ir.PutCounters(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], [CombatState.Attacking]), Binding: "#1"),
                new("+1/+1", 1)),
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], [CombatState.Attacking]), Binding: "#1"),
                1,
                1,
                Duration: new Ir.UntilPhase(new("EndOfTurn")))));
}
