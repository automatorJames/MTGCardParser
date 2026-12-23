namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of General Jarkeld, held whole with what it means.</summary>
/// <exampledoc>General Jarkeld</exampledoc>
[WholeLine]
public class GeneralJarkeldLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: choose two target blocked attacking creatures. if each of those creatures could be blocked by all creatures that the other is blocked by, each creature that's blocking exactly one of those attacking creatures stops blocking it and is blocking the other attacking creature. activate only during the declare blockers step"];

    // The two trade their blocks, if each could take the other's.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.TapSelf()],
                new Ir.SwapBlocks(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Creature], [CombatState.Blocked, CombatState.Attacking]),
                        2,
                        Binding: "#1"),
                    true)),
            new Ir.ActivationLimits([new("During", new("DeclareBlockersStep", Whose: Player(Ir.PlayerKind.ThatPlayer)))])]);
}
