namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sinister Concierge, held whole with what it means.</summary>
/// <exampledoc>Sinister Concierge</exampledoc>
[WholeLine]
public class SinisterConciergeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature dies, you may exile it and put three time counters on it. if you do, exile up to one target creature and put three time counters on it. each card exiled this way that doesn't have suspend gains suspend. (for each card with suspend, its owner removes a time counter from it at the beginning of their upkeep. when the last is removed, they may cast it without paying its mana cost. those creature spells have haste"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Dies"]),
        Steps(
            new Ir.Optional(new Ir.Exile(ThisCard, WithCounters: new("time", 3)), You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                Steps(
                    new Ir.Pump(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])), Keywords: [new("Suspend")]),
                    new Ir.Exile(
                        new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), 1, true, Binding: "#1"),
                        WithCounters: new("time", 3)),
                    new Ir.Conditional(
                        new Ir.HasKeywordsCondition(new Ir.Reference("#1", "it"), ["Suspend"], true),
                        new Ir.Pump(new Ir.Reference("#1", "it"), Keywords: [new("Suspend")]))))));
}
