namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Evolving Door, held whole with what it means.</summary>
/// <exampledoc>Evolving Door</exampledoc>
[WholeLine]
public class EvolvingDoorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}, {t}, sacrifice a creature: count the colors of the sacrificed creature, then search your library for a creature card that's exactly that many colors plus one. exile that card, then shuffle. you may cast the exiled card. activate only as a sorcery"];

    // Search for a creature card with one more color than the sacrificed creature, exile it, then you may cast it.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [
                    new Ir.PayMana(["{1}"]),
                    new Ir.TapSelf(),
                    new Ir.ActionCost(
                        new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#1")))],
                Steps(
                    new Ir.SearchLibrary(
                        You,
                        "Library",
                        [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [CardType.Creature, Ir.ObjectKind.Card],
                                    With: [
                                        new Ir.CharacteristicBound(
                                            ["Colors"],
                                            new Ir.Arithmetic(
                                                new Ir.CharacteristicOf(
                                                    new Ir.Reference("#1", "the sacrificed creature"),
                                                    "Colors"),
                                                "+",
                                                1),
                                            Ir.Comparison.Equal)],
                                    Zone: new("Library")),
                                1)],
                        Placement: new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found]))),
                        Ending: new Ir.Shuffle()),
                    new Ir.Optional(
                        new Ir.PlayCard(
                            You,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Those,
                                new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)]))),
                        You))),
            new Ir.ActivationLimits([new("SorcerySpeed")])]);
}
