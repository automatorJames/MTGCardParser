namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Smelting Vat, held whole with what it means.</summary>
/// <exampledoc>Smelting Vat</exampledoc>
[WholeLine]
public class SmeltingVatLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}, {t}, sacrifice another artifact: reveal the top eight cards of your library. put up to two noncreature artifact cards with total mana value less than or equal to the sacrificed artifact's mana value from among them onto the battlefield and the rest on the bottom of your library in a random order"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.PayMana(["{1}"]),
            new Ir.TapSelf(),
            new Ir.ActionCost(
                new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Artifact]), Other: true)))],
        Steps(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    8)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [Not(CardType.Creature), CardType.Artifact],
                        With: [
                            new Ir.CharacteristicBound(
                                ["ManaValue"],
                                new Ir.CharacteristicOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Those,
                                        new([CardType.Artifact], [ThisWayAction.Sacrificed])),
                                    "ManaValue"),
                                Ir.Comparison.LessOrEqual,
                                true),
                            new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "them"))]),
                    2,
                    true),
                new("Battlefield")),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                new("Library", You, "Bottom", "RandomOrder"))));
}
