namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Plasma Caster, held whole with what it means.</summary>
/// <exampledoc>Plasma Caster</exampledoc>
[WholeLine]
public class PlasmaCasterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["pay {e}{e}: choose target creature that's blocking equipped creature. flip a coin. if you win the flip, exile the chosen creature. otherwise, this equipment deals 1 damage to it"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.ActionCost(new Ir.PayCost(new Ir.PayMana(["{e}", "{e}"])))],
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new(
                            [CardType.Creature],
                            With: [
                                new Ir.InCombatWith(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Attached,
                                        new([CardType.Creature], [AttachedBy.Equipped]),
                                        Binding: "#1"),
                                    "Blocking")]),
                        Binding: "#2")]),
            new Ir.FlipCoin(You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "WonFlip"),
                new Ir.Exile(new Ir.Reference("#2", "the chosen creature")),
                new Ir.DealDamage(ThisCard, [new(1, new Ir.Reference("#2", "it"))]))));
}
