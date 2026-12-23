namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Pyre of Heroes, held whole with what it means.</summary>
/// <exampledoc>Pyre of Heroes</exampledoc>
[WholeLine]
public class PyreOfHeroesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}, {t}, sacrifice a creature: search your library for a creature card that shares a creature type with the sacrificed creature and has mana value equal to 1 plus that creature's mana value. put that card onto the battlefield, then shuffle. activate only as a sorcery"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [
                    new Ir.PayMana(["{2}"]),
                    new Ir.TapSelf(),
                    new Ir.ActionCost(new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]))))],
                new Ir.SearchLibrary(
                    You,
                    "Library",
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [Ir.ObjectKind.Card],
                                [CardType.Creature],
                                With: [
                                    new Ir.SharesCharacteristic(
                                        "CreatureType",
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.Those,
                                            new([CardType.Creature], [Ir.AffectedThisWay.SacrificedThisWay]))),
                                    new Ir.CharacteristicBound(
                                        ["ManaValue"],
                                        new Ir.Adjusted(
                                            new Ir.CharacteristicOf(
                                                new Ir.ObjectSelector(
                                                    Ir.Quantifier.Those,
                                                    new([CardType.Creature], [Ir.AffectedThisWay.SacrificedThisWay])),
                                                "ManaValue"),
                                            Adjustment: 1),
                                        Ir.Comparison.Equal)],
                                Zone: new("Library")),
                            1)],
                    Placement: new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                        new("Battlefield")),
                    Ending: new Ir.Shuffle(You))),
            new Ir.ActivationLimits([new("SorcerySpeed")])]);
}
