namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Gogo, Master of Mimicry, held whole with what it means.</summary>
/// <exampledoc>Gogo, Master of Mimicry</exampledoc>
[WholeLine]
public class GogoMasterOfMimicryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{x}{x}, {t}: copy target activated or triggered ability you control x times. you may choose new targets for the copies. this ability can't be copied and x can't be 0. (mana abilities can't be targeted"];

    // {X}{X}, {T}: Copy target activated or triggered ability you control X times, new targets, can't be copied and X can't be 0.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{x}", "{x}"]), new Ir.TapSelf()],
                Steps(
                    new Ir.CopySpell(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([StackAbilityKind.ActivatedOrTriggeredAbility], Controller: YouControl)),
                        new Ir.Variable("X"),
                        true),
                    new Ir.CantBeTargeted(ThisCard, ["Copied"]))),
            new Ir.ActivationLimits([new("XCantBeZero")])]);
}
