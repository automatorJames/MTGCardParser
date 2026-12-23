namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Jhoira's Timebug, held whole with what it means.</summary>
/// <exampledoc>Jhoira's Timebug</exampledoc>
[WholeLine]
public class JhoirasTimebugLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: choose target permanent you control or suspended card you own. if that permanent or card has a time counter on it, you may remove a time counter from it or put another time counter on it"];

    // Choose the target; if it has a time counter, you may remove one or put another.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        new Ir.Conditional(
            new Ir.HasCountersCondition(
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([Ir.ObjectKind.Permanent], Controller: YouControl),
                            Binding: "#1"),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([Ir.ObjectKind.Card], Zone: new("Exile", You, State: "Suspended")),
                            Binding: "#1")],
                    Ir.Connective.Or),
                new("time", null)),
            new Ir.Optional(
                new Ir.ChoiceOf(
                    [
                        new Ir.RemoveCounters(new Ir.Reference("#1", "it"), new("time", 1)),
                        new Ir.PutCounters(new Ir.Reference("#1", "it"), new("time", 1))]),
                You)));
}
