namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Natural Balance, held whole with what it means.</summary>
/// <exampledoc>Natural Balance</exampledoc>
[WholeLine]
public class NaturalBalanceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player who controls six or more lands chooses five lands they control and sacrifices the rest. each player who controls four or fewer lands may search their library for up to x basic land cards and put them onto the battlefield, where x is five minus the number of lands they control. then each player who searched their library this way shuffles"];

    // The card enters under the control of the player who put it there, its owner.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                Player(Ir.PlayerKind.EachPlayer),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Land], Controller: new(new Ir.Reference(null, "they"))),
                        5,
                        Binding: "#2")]),
            new Ir.Sacrifice(Player(Ir.PlayerKind.EachPlayer), new Ir.ObjectSelector(Ir.Quantifier.Rest, null)),
            new Ir.Optional(
                Steps(
                    new Ir.SearchLibrary(
                        Player(Ir.PlayerKind.ThatPlayer),
                        "Library",
                        [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(Qualifiers: [Supertype.Basic, CardType.Land], Zone: new("Library")),
                                new Ir.Arithmetic(
                                    5,
                                    "Minus",
                                    new Ir.CountOf(
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.All,
                                            new([CardType.Land], Controller: new(Player(Ir.PlayerKind.ThatPlayer)))))),
                                true)],
                        Placement: new Ir.ChangeZone(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                            new("Battlefield"),
                            UnderControlOf: Player(Ir.PlayerKind.OwnerOf)))),
                Player(Ir.PlayerKind.EachPlayer)),
            new Ir.Shuffle(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new(
                        [Ir.ObjectKind.Player],
                        With: [
                            new Ir.Satisfying(
                                new Ir.Happened(new Ir.PlayerAction(new Ir.Reference(null, "who"), "SearchedLibrary"), "ThisWay"))])))));
}
