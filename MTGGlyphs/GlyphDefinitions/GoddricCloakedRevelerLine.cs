namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Goddric, Cloaked Reveler, held whole with what it means.</summary>
/// <exampledoc>Goddric, Cloaked Reveler</exampledoc>
[WholeLine]
public class GoddricCloakedRevelerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["celebration — as long as two or more nonland permanents entered the battlefield under your control this turn, goddric is a dragon with base power and toughness 4/4, flying, and \"{r}: dragons you control get +1/+0 until end of turn.\" (he loses all other creature types"];

    public override Joiner Joiner => Joiner.None;

    // While celebrating, a 4/4 flying Dragon that can pump your dragons.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Celebration",
        new Ir.StaticAbility(
            Steps(
                new Ir.Animate(ThisCard, Subtypes: ["Dragon"], BaseStats: new(4, 4), Keywords: [new("Flying")]),
                new Ir.GrantAbility(
                    ThisCard,
                    new Ir.ActivatedAbility(
                        [new Ir.PayMana(["{r}"])],
                        new Ir.Pump(
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Dragon], Controller: YouControl)),
                            1,
                            0,
                            Duration: new Ir.UntilPhase(new("EndOfTurn")))))),
            new Ir.Happened(
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Permanent], [Not(CardType.Land)]),
                        new Ir.Bound(2, Ir.Comparison.GreaterOrEqual),
                        Binding: "#3"),
                    ["EnteredUnderYourControl"],
                    You),
                "ThisTurn")));
}
