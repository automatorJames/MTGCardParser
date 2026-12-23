namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dismantle, held whole with what it means.</summary>
/// <exampledoc>Dismantle</exampledoc>
[WholeLine]
public class DismantleLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy target artifact. if that artifact had counters on it, put that many +1/+1 counters or charge counters on an artifact you control"];

    // "that many" is the number of counters the artifact had.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Destroy(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Artifact]), Binding: "#1")),
            new Ir.Conditional(
                new Ir.HasCountersCondition(
                    new Ir.Reference("#1", "that artifact"),
                    new(null, new Ir.Bound(1, Ir.Comparison.GreaterOrEqual)),
                    Tense: "Had"),
                new Ir.ChoiceOf(
                    [
                        new Ir.PutCounters(
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Artifact], Controller: YouControl)),
                            new("+1/+1", new Ir.Special("ThatMany"))),
                        new Ir.PutCounters(
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Artifact], Controller: YouControl)),
                            new("charge", new Ir.Special("ThatMany")))]))));
}
