namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Quenchable Fire, held whole with what it means.</summary>
/// <exampledoc>Quenchable Fire</exampledoc>
[WholeLine]
public class QuenchableFireLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " deals 3 damage to target player or planeswalker. it deals an additional 3 damage to that player or planeswalker at the beginning of your next upkeep step unless that player or that planeswalker's controller pays {u} before that step"];

    // The payment is made at the upkeep rather than before it.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.DealDamage(
                ThisCard,
                [
                    new(
                        3,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([PlayerIdentity.Player, CardType.Planeswalker]),
                            Binding: "#1"))]),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("Upkeep", "Beginning", You, true)),
                new Ir.UnlessPaid(
                    new Ir.DealDamage(ThisCard, [new(3, new Ir.Reference("#1", "that player or planeswalker"))]),
                    new(new Ir.PayMana(["{u}"]))))));
}
