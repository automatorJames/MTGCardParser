namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Zabaz, the Glimmerwasp, held whole with what it means.</summary>
/// <exampledoc>Zabaz, the Glimmerwasp</exampledoc>
[Fallback]
public class ZabazTheGlimmerwaspRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a modular triggered ability would put one or more +1/+1 counters on a creature you control, that many plus one +1/+1 counters are put on it instead"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                null,
                new Ir.PutCounters(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
                    new("+1/+1", 1, Bound: "OrMore")),
                new Ir.FromModular()),
            new Ir.Instead(
                new Ir.PutCounters(
                    new Ir.Reference("#1", "it"),
                    new("+1/+1", new Ir.Adjusted(new Ir.Special("ThatMany"), Adjustment: 1))))));
}
