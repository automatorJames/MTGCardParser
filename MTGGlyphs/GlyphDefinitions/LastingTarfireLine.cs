namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lasting Tarfire, held whole with what it means.</summary>
/// <exampledoc>Lasting Tarfire</exampledoc>
[WholeLine]
public class LastingTarfireLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each end step, if you put a counter on a creature this turn, this enchantment deals 2 damage to each opponent"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning")),
        new Ir.DealDamage(ThisCard, [new(2, Player(Ir.PlayerKind.EachOpponent))]),
        new Ir.Happened(
            new Ir.ObjectEvent(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature])), ["CountersPut"], Actor: You),
            "ThisTurn"));
}
