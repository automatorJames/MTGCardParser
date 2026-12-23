namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ashnod the Uncaring, held whole with what it means.</summary>
/// <exampledoc>Ashnod the Uncaring</exampledoc>
[WholeLine]
public class AshnodTheUncaringLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you activate an ability of an artifact or creature that isn't a mana ability, if one or more permanents were sacrificed to activate it, you may copy that ability. you may choose new targets for the copy. (sacrificing an artifact for mana to activate an ability doesn't count"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerAction(
            You,
            "Activate",
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Ability],
                    [Not(AbilityKindWord.Mana)],
                    With: [
                        new Ir.Related(
                            Ir.Relation.AbilityOf,
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Artifact, CardType.Creature])))]))),
        Steps(
            new Ir.Optional(new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatAbility]))), You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.Optional(
                    new Ir.ChangeTargets(new Ir.ObjectSelector(Ir.Quantifier.Those, new([RetargetedObject.TheCopy]))),
                    You))),
        new Ir.CompareCount(new Ir.Special("SacrificedToActivate"), Ir.Comparison.GreaterOrEqual, 1));
}
