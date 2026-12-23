namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Invert Polarity, held whole with what it means.</summary>
/// <exampledoc>Invert Polarity</exampledoc>
[WholeLine]
public class InvertPolarityLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target spell, then flip a coin. if you win the flip, gain control of that spell and you may choose new targets for it. if you lose the flip, counter that spell"];

    // As Aethersnatch, or a counter.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Spell]), Binding: "#1")]),
            new Ir.FlipCoin(You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "WonFlip"),
                Steps(
                    new Ir.GainControl(You, new Ir.Reference("#1", "that spell")),
                    new Ir.Optional(new Ir.ChangeTargets(new Ir.Reference("#1", "it")), You))),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "LostFlip"),
                new Ir.CounterSpell(new Ir.Reference("#1", "that spell")))));
}
