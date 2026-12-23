namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Boreas Charger, held whole with what it means.</summary>
/// <exampledoc>Boreas Charger</exampledoc>
[WholeLine]
public class BoreasChargerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature leaves the battlefield, choose an opponent who controls more lands than you. search your library for a number of plains cards equal to the difference, reveal those cards, put one of them onto the battlefield tapped and the rest into your hand, then shuffle"];

    // The difference in lands, one of the cards onto the battlefield tapped.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["LeavesTheBattlefield"]),
        new Ir.Conditional(
            new Ir.CompareControl(
                Player(Ir.PlayerKind.AnyOpponent),
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land])),
                "AtLeast",
                You),
            new Ir.SearchLibrary(
                You,
                "Library",
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(Qualifiers: [CreatureType.Plains], Zone: new("Library")),
                        new Ir.Arithmetic(
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([CardType.Land], Controller: new(Player(Ir.PlayerKind.AnyOpponent))))),
                            "Minus",
                            new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: YouControl)))))],
                true,
                Steps(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Pile]), 1),
                        new("Battlefield"),
                        true),
                    new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])), new("Hand", You))),
                new Ir.Shuffle())));
}
