namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Cavernous Maw, held whole with what it means.</summary>
/// <exampledoc>Cavernous Maw</exampledoc>
[WholeLine]
public class CavernousMawLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}: this land becomes a 3/3 elemental creature until end of turn. it's still a cave land. activate only if the number of other caves you control plus the number of cave cards in your graveyard is three or greater"];

    // CavernousMawRule2.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{2}"])],
                new Ir.Animate(
                    ThisCard,
                    3,
                    3,
                    Subtypes: ["Elemental"],
                    Types: ["Creature"],
                    Still: "Land",
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.ActivationLimits(
                [
                    new(
                        "If",
                        If: new Ir.CompareCount(
                            new Ir.Arithmetic(
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([new("Cave", "LandType")], Controller: YouControl),
                                        Other: true)),
                                "Plus",
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new(
                                            [Ir.ObjectKind.Card],
                                            [new("Cave", Vocabulary: "LandType")],
                                            Zone: new("Graveyard", You))))),
                            Ir.Comparison.GreaterOrEqual,
                            3))])]);
}
