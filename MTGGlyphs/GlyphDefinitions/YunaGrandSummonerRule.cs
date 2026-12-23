namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Yuna, Grand Summoner, held whole with what it means.</summary>
/// <exampledoc>Yuna, Grand Summoner</exampledoc>
[Fallback]
public class YunaGrandSummonerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever another permanent you control is put into a graveyard from the battlefield, if it had one or more counters on it, you may put that number of +1/+1 counters on target creature"];

    // Felisa's had-counters condition on Sly Requisitioner's trigger; that number is every counter it had.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Permanent], Controller: YouControl),
                Other: true,
                Binding: "#1"),
            ["IsPutIntoAGraveyardFromTheBattlefield"]),
        new Ir.Optional(
            new Ir.PutCounters(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#2"),
                new(
                    "+1/+1",
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Counter], With: [new Ir.Related(Ir.Relation.On, new Ir.Reference("#1", "it"))]))))),
            You),
        new Ir.HasCountersCondition(new Ir.Reference("#1", "it"), new(null, null), Tense: "Had"));
}
