namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ambitious Augmenter, held whole with what it means.</summary>
/// <exampledoc>Ambitious Augmenter</exampledoc>
[WholeLine]
public class AmbitiousAugmenterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature dies, if it had one or more counters on it, create a 0/0 green and blue fractal creature token, then put this creature's counters on that token"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Dies"]),
        Steps(
            new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Fractal"], ["Green", "Blue"], 0, 0), 1),
            new Ir.MoveCounters(new(null, new Ir.Special("All")), ThisCard, new Ir.Reference(null, "that token"))),
        new Ir.HasCountersCondition(ThisCard, new(null, new Ir.Bound(1, Ir.Comparison.GreaterOrEqual)), Tense: "Had"));
}
