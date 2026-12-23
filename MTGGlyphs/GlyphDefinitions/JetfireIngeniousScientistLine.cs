namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Jetfire, Ingenious Scientist, held whole with what it means.</summary>
/// <exampledoc>Jetfire, Ingenious Scientist // Jetfire, Air Guardian</exampledoc>
[WholeLine]
public class JetfireIngeniousScientistLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["remove one or more +1/+1 counters from among artifacts you control: target player adds that much {c}. this mana can't be spent to cast nonartifact spells. convert jetfire"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [
                    new Ir.ActionCost(
                        new Ir.RemoveCounters(
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Artifact], Controller: YouControl)),
                            new("+1/+1", new Ir.Variable("X"))))],
                Steps(
                    new Ir.PlayerDoes(
                        Player(Ir.PlayerKind.TargetPlayer),
                        Steps(
                            new Ir.AddMana([new Ir.ManaAmount(["{c}"], new Ir.Variable("X"))]),
                            new Ir.ManaRestriction(
                                "NotFor",
                                [
                                    new(
                                        "Cast",
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.All,
                                            new([Ir.ObjectKind.Spell], [Not(CardType.Artifact)])))]))),
                    new Ir.Transform(ThisCard))),
            new Ir.ActivationLimits([new("XCantBeZero")])]);
}
