namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Clockspinning, held whole with what it means.</summary>
/// <exampledoc>Clockspinning</exampledoc>
[WholeLine]
public class ClockspinningLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose a counter on target permanent or suspended card. remove that counter from that permanent or card or put another of those counters on it"];

    // Choose a counter (a kind of counter) on the target; remove one of that kind or put another on.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                ["CounterKind"],
                [
                    new Ir.Union(
                        [
                            new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Permanent]), Binding: "#1"),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Target,
                                new([Ir.ObjectKind.Card], Zone: new("Exile", State: "Suspended")),
                                Binding: "#1")],
                        Ir.Connective.Or)]),
            new Ir.ChoiceOf(
                [
                    new Ir.RemoveCounters(new Ir.Reference("#1", "that permanent or card"), new("OfTheChosenKind", 1)),
                    new Ir.PutCounters(new Ir.Reference("#1", "that permanent or card"), new("OfTheChosenKind", 1))])));
}
