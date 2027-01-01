namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fabrication Foundry, held whole with what it means.</summary>
/// <exampledoc>Fabrication Foundry</exampledoc>
[WholeLine]
public class FabricationFoundryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}{w}, {t}, exile one or more other artifacts you control with total mana value x: return target artifact card with mana value x or less from your graveyard to the battlefield. activate only as a sorcery"];

    // X is announced, artifacts worth that much are exiled as a cost, and an artifact card with mana value up to X is the target.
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
                                new([CardType.Artifact], Controller: YouControl, With: [new Ir.CharacteristicBound(["ManaValue"], new Ir.Variable("X"), Ir.Comparison.GreaterOrEqual, Total: true)]),
                                new Ir.Special("OneOrMore"),
                                Other: true)))],
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CardType.Artifact], Zone: new("Graveyard", You), With: [new Ir.CharacteristicBound(["ManaValue"], new Ir.Variable("X"), Ir.Comparison.LessOrEqual)]),
                        Binding: "#1"),
                    new("Battlefield"))),
            new Ir.ActivationLimits([new("SorcerySpeed")])]);
}
