namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lara Croft, Tomb Raider, held whole with what it means.</summary>
/// <exampledoc>Lara Croft, Tomb Raider</exampledoc>
[WholeLine]
public class LaraCroftTombRaiderLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever lara croft attacks, exile up to one target legendary artifact card or legendary land card from a graveyard and put a discovery counter on it. you may play a card from exile with a discovery counter on it this turn"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [Ir.ObjectKind.Card],
                        [Supertype.Legendary],
                        With: [new Ir.QualifierChoice([CardType.Artifact, CardType.Land])],
                        Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer))),
                    UpTo: true),
                WithCounters: new("discovery", 1)),
            new Ir.Optional(
                new Ir.PlayCard(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], With: [new Ir.WithCounters(new("discovery", 1))], Zone: new("Exile")),
                        1),
                    Duration: new Ir.ThisTurn()),
                You)));
}
