namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dack Fayden, Helping Hand, held whole with what it means.</summary>
/// <exampledoc>Dack Fayden, Helping Hand</exampledoc>
[WholeLine]
public class DackFaydenHelpingHandLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when dack fayden enters, reveal cards from the top of your library until you reveal x creature cards, where x is the number of opponents you have. put those creature cards onto the battlefield, then shuffle. they're goaded for the rest of the game. for each of those permanents, choose a different opponent. each opponent gains control of the permanent for which they were chosen"];

    // With one opponent, one creature card.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.RevealUntil(
                You,
                "Reveal",
                new("Library", You),
                new Ir.PlayerAction(
                    You,
                    "Reveal",
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [CardType.Creature])))),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [CardType.Creature])),
                new("Battlefield")),
            new Ir.KeywordAction(
                [new("Goad", Parameter: "RestOfGame")],
                Objects: new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Creature]))),
            new Ir.GainControl(
                Player(Ir.PlayerKind.AnyOpponent),
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Creature]))),
            new Ir.Shuffle(You)));
}
