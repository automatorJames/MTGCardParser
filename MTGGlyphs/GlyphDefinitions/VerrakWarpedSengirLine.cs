namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Verrak, Warped Sengir, held whole with what it means.</summary>
/// <exampledoc>Verrak, Warped Sengir</exampledoc>
[WholeLine]
public class VerrakWarpedSengirLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you activate an ability that isn't a mana ability, if life was paid to activate it, you may pay that much life again. if you do, copy that ability. you may choose new targets for the copy"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerAction(
            You,
            "Activate",
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Ability], [Not(AbilityKindWord.Mana)]))),
        Steps(
            new Ir.Optional(new Ir.PayCost(new Ir.PayLife(new Ir.Special("LifePaidToActivate")), You), You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                Steps(
                    new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatAbility]))),
                    new Ir.Optional(
                        new Ir.ChangeTargets(new Ir.ObjectSelector(Ir.Quantifier.Those, new([RetargetedObject.TheCopy]))),
                        You)))),
        new Ir.CompareCount(new Ir.Special("LifePaidToActivate"), Ir.Comparison.GreaterOrEqual, 1));
}
