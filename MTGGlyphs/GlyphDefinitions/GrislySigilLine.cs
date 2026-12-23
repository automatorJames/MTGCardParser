namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Grisly Sigil, held whole with what it means.</summary>
/// <exampledoc>Grisly Sigil</exampledoc>
[WholeLine]
public class GrislySigilLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target creature or planeswalker. if it was dealt noncombat damage this turn, ", Nib.This, " deals 3 damage to it and you gain 3 life. otherwise, ", Nib.This, " deals 1 damage to it and you gain 1 life"];

    // Only noncombat damage this turn counts.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature, CardType.Planeswalker]), Binding: "#1")]),
            new Ir.Conditional(
                new Ir.Happened(new Ir.ObjectEvent(new Ir.Reference("#1", "it"), ["WasDealtNoncombatDamage"]), "ThisTurn"),
                Steps(new Ir.DealDamage(ThisCard, [new(3, new Ir.Reference("#1", "it"))]), new Ir.GainLife(You, 3)),
                Steps(new Ir.DealDamage(ThisCard, [new(1, new Ir.Reference("#1", "it"))]), new Ir.GainLife(You, 1)))));
}
