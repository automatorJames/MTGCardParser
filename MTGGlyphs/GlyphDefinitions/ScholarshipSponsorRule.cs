namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Scholarship Sponsor, held whole with what it means.</summary>
/// <exampledoc>Scholarship Sponsor</exampledoc>
[Fallback]
public class ScholarshipSponsorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, each player who controls fewer lands than the player who controls the most lands searches their library for a number of basic land cards less than or equal to the difference, puts those cards onto the battlefield tapped, then shuffles"];

    // Of two players, the one with fewer lands.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.PlayerDoes(
            Player(Ir.PlayerKind.EachPlayer),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: YouControl))),
                    Ir.Comparison.Less,
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([CardType.Land], Controller: new(Player(Ir.PlayerKind.YourOpponents)))))),
                new Ir.SearchLibrary(
                    You,
                    "Library",
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(Qualifiers: [Supertype.Basic, CardType.Land], Zone: new("Library")),
                            new Ir.Arithmetic(
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([CardType.Land], Controller: new(Player(Ir.PlayerKind.YourOpponents))))),
                                "Minus",
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: YouControl)))),
                            true)],
                    Placement: new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                        new("Battlefield"),
                        true),
                    Ending: new Ir.Shuffle()))));
}
