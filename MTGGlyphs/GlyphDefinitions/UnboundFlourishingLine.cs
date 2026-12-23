namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Unbound Flourishing, held whole with what it means.</summary>
/// <exampledoc>Unbound Flourishing</exampledoc>
[WholeLine]
public class UnboundFlourishingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast an instant or sorcery spell or activate an ability, if that spell's mana cost or that ability's activation cost contains {x}, copy that spell or ability. you may choose new targets for the copy"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.SpellCastEvent(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Spell],
                            With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]), new Ir.ManaCostHas("{x}")]))),
                Steps(
                    new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatSpell]))),
                    new Ir.Optional(
                        new Ir.ChangeTargets(new Ir.ObjectSelector(Ir.Quantifier.Those, new([RetargetedObject.TheCopy]))),
                        You))),
            new Ir.TriggeredAbility(
                new Ir.PlayerAction(
                    You,
                    "Activate",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Ability], [Not(AbilityKindWord.Mana), new("XCost", Vocabulary: "AbilityKindWord")]))),
                Steps(
                    new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatAbility]))),
                    new Ir.Optional(
                        new Ir.ChangeTargets(new Ir.ObjectSelector(Ir.Quantifier.Those, new([RetargetedObject.TheCopy]))),
                        You)))]);
}
