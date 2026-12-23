namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Shuriken, held whole with what it means.</summary>
/// <exampledoc>Shuriken</exampledoc>
[WholeLine]
public class ShurikenLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["equipped creature has \"{t}, unattach ", Nib.This, ": ", Nib.This, " deals 2 damage to target creature. that creature's controller gains control of ", Nib.This, " unless it was unattached from a ninja"];

    // {this} in the granted ability is the Shuriken granting it (#granter); unless the holder is a ninja, the target's controller gains it.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GrantAbility(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped]), Binding: "#1"),
            new Ir.ActivatedAbility(
                [new Ir.TapSelf(), new Ir.ActionCost(new Ir.Attach(new Ir.Reference("#granter", "{this}"), null))],
                Steps(
                    new Ir.DealDamage(
                        new Ir.Reference("#granter", "{this}"),
                        [new(2, new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#4"))]),
                    new Ir.Conditional(
                        new Ir.ObjectIs(ThisCard, [CreatureType.Ninja], true),
                        new Ir.GainControl(
                            new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#4", "that creature", "creature")),
                            new Ir.Reference("#granter", "{this}")))))));
}
