namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Aang, Master of Elements, held whole with what it means.</summary>
/// <exampledoc>Aang, Master of Elements</exampledoc>
[Fallback]
public class AangMasterOfElementsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you do, you gain 4 life, draw four cards, put four +1/+1 counters on him, and he deals 4 damage to each opponent"];

    // Each upkeep, may transform; if it does, gain 4, draw 4, four +1/+1 counters, 4 damage to each opponent.
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.OutcomeCondition(You, "Did"),
        Steps(
            new Ir.GainLife(You, 4),
            new Ir.Draw(You, 4),
            new Ir.PutCounters(ThisCard, new("+1/+1", 4)),
            new Ir.DealDamage(ThisCard, [new(4, Player(Ir.PlayerKind.EachOpponent))])));
}
