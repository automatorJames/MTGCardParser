namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Leori, Sparktouched Hunter, held whole with what it means.</summary>
/// <exampledoc>Leori, Sparktouched Hunter</exampledoc>
[WholeLine]
public class LeoriSparktouchedHunterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever leori deals combat damage to a player, choose a planeswalker type. until end of turn, whenever you activate an ability of a planeswalker of that type, copy that ability. you may choose new targets for the copies"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        Steps(
            new Ir.ChooseEffect(You, ["PlaneswalkerType"]),
            new Ir.Lasting(
                new Ir.Delayed(
                    new Ir.PlayerAction(
                        You,
                        "Activate",
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [Ir.ObjectKind.Ability],
                                With: [
                                    new Ir.Related(
                                        Ir.Relation.AbilityOf,
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.Any,
                                            new([CardType.Planeswalker], With: [new Ir.OfChosen("OfThatType")])))]))),
                    Steps(
                        new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatAbility]))),
                        new Ir.Optional(
                            new Ir.ChangeTargets(new Ir.ObjectSelector(Ir.Quantifier.Those, new([RetargetedObject.TheCopy]))),
                            You))),
                new Ir.UntilPhase(new("EndOfTurn")))));
}
