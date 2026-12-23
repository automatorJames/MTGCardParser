namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Grim Reminder, held whole with what it means.</summary>
/// <exampledoc>Grim Reminder</exampledoc>
[WholeLine]
public class GrimReminderLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["search your library for a nonland card and reveal it. each opponent who cast a spell this turn with the same name as that card loses 6 life. then shuffle"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.SearchLibrary(
                You,
                "Library",
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Not(CardType.Land)], Zone: new("Library")),
                        1)],
                true,
                Ending: new Ir.Shuffle()),
            new Ir.LoseLife(
                new Ir.PlayerSelector(
                    Ir.PlayerKind.EachOpponent,
                    Where: new Ir.Happened(
                        new Ir.PlayerAction(
                            new Ir.Reference(null, "who"),
                            "Cast",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [Ir.ObjectKind.Spell],
                                    With: [
                                        new Ir.SharesCharacteristic(
                                            "Name",
                                            new Ir.ObjectSelector(
                                                Ir.Quantifier.Those,
                                                new([Ir.ObjectKind.Card], [Ir.Provenance.Found])))]))),
                        "ThisTurn")),
                6)));
}
