namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Reyhan, Last of the Abzan, held whole with what it means.</summary>
/// <exampledoc>Reyhan, Last of the Abzan</exampledoc>
[Fallback]
public class ReyhanLastOfTheAbzanRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature you control dies or is put into the command zone, if it had one or more +1/+1 counters on it, you may put that many +1/+1 counters on target creature"];

    // Without a commander: read as "whenever a creature you control dies, if it had one or more +1/+1 counters on it, you may put that many +1/+1 counters on target creature.".
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
            ["Dies"]),
        new Ir.Conditional(
            new Ir.HasCountersCondition(new Ir.Reference("#1", "it", "creature"), new("+1/+1", 1, Bound: "OrMore"), Tense: "Had"),
            new Ir.Optional(
                new Ir.PutCounters(
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#2"),
                    new("+1/+1", new Ir.Special("ThatMany"))),
                You)),
        new Ir.HasCountersCondition(new Ir.Reference("#1", "it", "creature"), new("+1/+1", 1, Bound: "OrMore"), Tense: "Had"));
}
