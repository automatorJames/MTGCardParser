namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Portal Manipulator, held whole with what it means.</summary>
/// <exampledoc>Portal Manipulator</exampledoc>
[WholeLine]
public class PortalManipulatorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters during the declare attackers step, choose target player and any number of target attacking creatures their opponents control. those creatures are now attacking that player"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.ChooseEffect(You, From: [new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1")]),
            new Ir.ReselectAttack(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], [CombatState.Attacking], new(new Ir.Reference("#1", "that player"), Negated: true)),
                    new Ir.Special("AnyNumber"),
                    Binding: "#2"),
                new Ir.Reference("#1", "that player"))),
        new Ir.ItsPhase(new("DeclareAttackersStep")));
}
