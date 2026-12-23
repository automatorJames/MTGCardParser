namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Defense of the Heart, held whole with what it means.</summary>
/// <exampledoc>Defense of the Heart</exampledoc>
[WholeLine]
public class DefenseOfTheHeartLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, if an opponent controls three or more creatures, sacrifice this enchantment, search your library for up to two creature cards, put those cards onto the battlefield, then shuffle"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.Sacrifice(You, ThisCard),
            new Ir.SearchLibrary(
                You,
                "Library",
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Library")),
                        2,
                        true)],
                Placement: new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                    new("Battlefield")),
                Ending: new Ir.Shuffle())),
        new Ir.Controls(
            Player(Ir.PlayerKind.AnyOpponent),
            new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Creature]), new Ir.Bound(3, Ir.Comparison.GreaterOrEqual))));
}
