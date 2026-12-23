namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fabrication Foundry, held whole with what it means.</summary>
/// <exampledoc>Fabrication Foundry</exampledoc>
[WholeLine]
public class FabricationFoundryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}{w}, {t}, exile one or more other artifacts you control with total mana value x: return target artifact card with mana value x or less from your graveyard to the battlefield. activate only as a sorcery"];

    // Exile artifacts as a cost; return an artifact card with mana value up to their total.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [
                    new Ir.PayMana(["{2}", "{w}"]),
                    new Ir.TapSelf(),
                    new Ir.ActionCost(
                        new Ir.Exile(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([CardType.Artifact], Controller: YouControl),
                                new Ir.Special("OneOrMore"),
                                Other: true)))],
                new Ir.LetVariable(
                    Steps(
                        new Ir.Conditional(
                            new Ir.CompareCount(
                                new Ir.CharacteristicOf(new Ir.Reference("#1", "it"), "ManaValue"),
                                Ir.Comparison.LessOrEqual,
                                new Ir.Variable("X")),
                            new Ir.ChangeZone(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Target,
                                    new([Ir.ObjectKind.Card], [CardType.Artifact], Zone: new("Graveyard", You)),
                                    Binding: "#1"),
                                new("Battlefield")))),
                    "X",
                    new Ir.TotalOf(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.ExiledThisWay])),
                        "ManaValue"))),
            new Ir.ActivationLimits([new("SorcerySpeed")])]);
}
