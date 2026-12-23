namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Loki, Lord of Misrule, held whole with what it means.</summary>
/// <exampledoc>Loki, Lord of Misrule</exampledoc>
[WholeLine]
public class LokiLordOfMisruleLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{u}, {t}: choose target creature you control. each creature you control other than the chosen creature becomes a copy of that creature until end of turn, except it isn't legendary. activate only as a sorcery"];

    // As Naga Fleshcrafter.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{u}"]), new Ir.TapSelf()],
                Steps(
                    new Ir.BecomeCopy(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Each,
                            new(
                                [CardType.Creature],
                                Controller: YouControl,
                                With: [new Ir.Related(Ir.Relation.OtherThan, new Ir.Reference("#1", "it"))])),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Creature], Controller: YouControl),
                            Binding: "#1"),
                        "Becomes",
                        new Ir.UntilPhase(new("EndOfTurn")),
                        [new Ir.BecomesAspect(new Ir.Reference(null, "it"), [Supertype.Legendary], Negated: true)]))),
            new Ir.ActivationLimits([new("SorcerySpeed")])]);
}
