namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Trial of Agony, held whole with what it means.</summary>
/// <exampledoc>Trial of Agony</exampledoc>
[WholeLine]
public class TrialOfAgonyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose two target creatures controlled by the same opponent. that player chooses one of those creatures. ", Nib.This, " deals 5 damage to that creature, and the other can't block this turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new(
                            [CardType.Creature],
                            Controller: new(Player(Ir.PlayerKind.AnyOpponent)),
                            With: [new Ir.SharedController("SamePlayer")]),
                        2,
                        Binding: "#1")]),
            new Ir.ChooseEffect(
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that player")),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "those creatures"))]),
                        1)]),
            new Ir.DealDamage(
                ThisCard,
                [new(5, new Ir.ObjectSelector(Ir.Quantifier.Those, new(Qualifiers: [Ir.Provenance.Chosen])))]),
            new Ir.CombatRestriction(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                ["Block"],
                Duration: new Ir.ThisTurn())));
}
