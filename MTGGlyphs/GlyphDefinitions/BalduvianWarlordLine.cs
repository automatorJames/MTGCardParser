namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Balduvian Warlord, held whole with what it means.</summary>
/// <exampledoc>Balduvian Warlord</exampledoc>
[WholeLine]
public class BalduvianWarlordLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: remove target blocking creature from combat. creatures it was blocking that hadn't become blocked by another creature this combat become unblocked, then it blocks an attacking creature of your choice. activate only during the declare blockers step"];

    // Unblocks what only it blocked, then it blocks an attacker of your choice.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.TapSelf()],
                Steps(
                    new Ir.RemoveFromCombat(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Creature], [CombatState.Blocking]),
                            Binding: "#1"),
                        true),
                    new Ir.BlocksAttacker(new Ir.Reference("#1", "it"), You))),
            new Ir.ActivationLimits([new("During", new("DeclareBlockersStep", Whose: Player(Ir.PlayerKind.ThatPlayer)))])]);
}
