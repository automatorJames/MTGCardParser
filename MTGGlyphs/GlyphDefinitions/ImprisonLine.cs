namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Imprison, held whole with what it means.</summary>
/// <exampledoc>Imprison</exampledoc>
[WholeLine]
public class ImprisonLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player activates an ability of enchanted creature with {t} in its activation cost that isn't a mana ability, you may pay {1}. if you do, counter that ability. if you don't, destroy this aura"];

    // Its {T} abilities countered for {1} each, or the aura goes.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerAction(
            Player(Ir.PlayerKind.Players),
            "Activate",
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Ability],
                    [Not(AbilityKindWord.Mana), new("TapCost", Vocabulary: "AbilityKindWord")],
                    With: [
                        new Ir.Related(
                            Ir.Relation.AbilityOf,
                            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])))]),
                Binding: "#9")),
        Steps(
            new Ir.Optional(new Ir.PayCost(new Ir.PayMana(["{1}"]), You), You),
            new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.CounterSpell(new Ir.Reference("#9", "that ability"))),
            new Ir.Conditional(new Ir.OutcomeCondition(You, "DidNot"), new Ir.Destroy(ThisCard))));
}
