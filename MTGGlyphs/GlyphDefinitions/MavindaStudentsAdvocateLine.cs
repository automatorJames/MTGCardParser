namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mavinda, Students' Advocate, held whole with what it means.</summary>
/// <exampledoc>Mavinda, Students' Advocate</exampledoc>
[WholeLine]
public class MavindaStudentsAdvocateLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{0}: you may cast target instant or sorcery card from your graveyard this turn. if that spell doesn't target a creature you control, it costs {8} more to cast this way. if that spell would be put into your graveyard, exile it instead. activate only once each turn. (you still pay the spell's costs. timing rules for the spell still apply"];

    // The {8} more unless the spell targets a creature you control, as the play's extra.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{0}"])],
                new Ir.Optional(
                    new Ir.PlayCard(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])],
                                Zone: new("Graveyard", You))),
                        Duration: new Ir.ThisTurn(),
                        Extra: new Ir.ActionCost(
                            new Ir.Conditional(
                                new Ir.IsKind(
                                    ThisCard,
                                    [Ir.ObjectKind.Spell],
                                    true,
                                    new(
                                        With: [
                                            new Ir.Targeting(
                                                new Ir.ObjectSelector(
                                                    Ir.Quantifier.Any,
                                                    new([CardType.Creature], Controller: YouControl)))])),
                                new Ir.PayCost(new Ir.PayMana(["{8}"]))))),
                    You)),
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.ObjectEvent(new Ir.Reference(null, "ThatSpell"), ["IsPutIntoAGraveyard"]),
                    new Ir.Exile(new Ir.Reference(null, "it")))),
            new Ir.ActivationLimits([new("OnceEachTurn")])]);
}
