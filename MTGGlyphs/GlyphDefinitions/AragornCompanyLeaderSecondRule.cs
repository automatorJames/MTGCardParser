namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Aragorn, Company Leader, held whole with what it means.</summary>
/// <exampledoc>Aragorn, Company Leader</exampledoc>
[Fallback]
public class AragornCompanyLeaderSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you put one or more counters on aragorn, put one of each of those kinds of counters on up to one other target creature"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EffectEvent(new Ir.PutCounters(ThisCard, new(null, 1, Bound: "OrMore"))),
        new Ir.PutCounters(
            new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), UpTo: true, Other: true, Binding: "#1"),
            new("ThatKind", 1)));
}
