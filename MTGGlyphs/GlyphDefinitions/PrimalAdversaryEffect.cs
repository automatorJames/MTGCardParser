namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Primal Adversary, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Primal Adversary</exampledoc>
/// <examplecapture>put that many +1/+1 counters on this creature, then up to that many target lands you control become 3/3 wolf creatures with haste that are still lands</examplecapture>
[Dependent]
public class PrimalAdversaryEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put that many +1/+1 counters on this creature, then up to that many target lands you control become 3/3 wolf creatures with haste that are still lands"];

    // When you pay one or more times: that many +1/+1 counters on it, then up to that many target lands you control become 3/3 Wolf creatures with haste that are still lands (for good), the targets chosen after the payment (reflexive trigger, 603.12).
    public Ir.IrNode Means => Steps(
        new Ir.PutCounters(ThisCard, new("+1/+1", new Ir.Special("ThatMany"))),
        new Ir.Animate(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Land], Controller: YouControl),
                new Ir.Special("ThatMany"),
                true,
                Binding: "#3"),
            3,
            3,
            Subtypes: ["Wolf"],
            Types: ["Creature"],
            Keywords: [new("Haste")],
            Still: "Land"));
}
