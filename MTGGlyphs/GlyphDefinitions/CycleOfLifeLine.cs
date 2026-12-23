namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Cycle of Life, held whole with what it means.</summary>
/// <exampledoc>Cycle of Life</exampledoc>
[WholeLine]
public class CycleOfLifeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return this enchantment to its owner's hand: target creature you cast this turn has base power and toughness 0/1 until your next upkeep. at the beginning of your next upkeep, put a +1/+1 counter on that creature"];

    // Return this enchantment to owner's hand: target creature you cast this turn has base P/T 0/1 until your next upkeep; at your next upkeep, put a +1/+1 counter on it.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.ActionCost(new Ir.ChangeZone(ThisCard, new("Hand", Player(Ir.PlayerKind.OwnerOf))))],
        Steps(
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], With: [new Ir.ActedOn(You, "Cast")]),
                    Binding: "#1"),
                BaseStats: new(0, 1),
                Duration: new Ir.UntilPhase(new("Upkeep", Whose: You, Next: true))),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("Upkeep", "Beginning", You, true)),
                new Ir.PutCounters(new Ir.Reference("#1", "that creature"), new("+1/+1", 1)))));
}
