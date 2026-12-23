namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Alaundo the Seer, held whole with what it means.</summary>
/// <exampledoc>Alaundo the Seer</exampledoc>
[WholeLine]
public class AlaundoTheSeerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: draw a card, then exile a card from your hand and put a number of time counters on it equal to its mana value. it gains \"when the last time counter is removed from this card, if it's exiled, you may cast it without paying its mana cost. if you cast a creature spell this way, it gains haste until end of turn.\" then remove a time counter from each other card you own in exile"];

    public override Joiner Joiner => Joiner.None;

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        Steps(
            new Ir.Draw(You, 1),
            new Ir.Exile(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], Zone: new("Hand", You)), Binding: "#1")),
            new Ir.PutCounters(
                new Ir.Reference("#1", "it"),
                new("time", new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "ManaValue"))),
            new Ir.GrantAbility(
                new Ir.Reference("#1", "it"),
                new Ir.TriggeredAbility(
                    new Ir.NamedEvent("LastCounterRemoved"),
                    Steps(
                        Steps(),
                        new Ir.Optional(new Ir.PlayCard(You, ThisCard, Free: true), You),
                        new Ir.Conditional(
                            new Ir.And([new Ir.OutcomeCondition(You, "Did"), new Ir.IsKind(ThisCard, [CardType.Creature])]),
                            new Ir.Pump(ThisCard, 0, 0, [new("Haste")], Duration: new Ir.UntilPhase(new("EndOfTurn"))))),
                    new Ir.IsInZone(ThisCard, new("Exile")))),
            new Ir.RemoveCounters(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.WithCounters(new("time", 1)), new Ir.Related(Ir.Relation.OtherThan, new Ir.Reference("#1", "it"))],
                        Zone: new("Exile", You))),
                new("time", 1))));
}
