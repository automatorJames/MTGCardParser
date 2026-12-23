namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Peregrine Dynamo, held whole with what it means.</summary>
/// <exampledoc>The Peregrine Dynamo</exampledoc>
[WholeLine]
public class ThePeregrineDynamoLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}, {t}: copy target activated or triggered ability you control from another legendary source that's not a commander. you may choose new targets for the copy. (mana abilities can't be targeted"];

    // No commanders in a two-player game: nothing is one, so nothing is left out.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{1}"]), new Ir.TapSelf()],
        Steps(
            new Ir.CopySpell(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [StackAbilityKind.ActivatedOrTriggeredAbility],
                        Controller: YouControl,
                        With: [
                            new Ir.Related(
                                Ir.Relation.AbilityOf,
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new([Ir.ObjectKind.Any], [Supertype.Legendary]),
                                    Other: true))]))),
            new Ir.Optional(
                new Ir.ChangeTargets(new Ir.ObjectSelector(Ir.Quantifier.Those, new([RetargetedObject.TheCopy]))),
                You)));
}
