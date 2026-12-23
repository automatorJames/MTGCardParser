namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Gollum, Scheming Guide, held whole with what it means.</summary>
/// <exampledoc>Gollum, Scheming Guide</exampledoc>
[WholeLine]
public class GollumSchemingGuideLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever gollum attacks, look at the top two cards of your library, put them back in any order, then choose land or nonland. an opponent guesses whether the top card of your library is the chosen kind. reveal that card. if they guessed right, remove gollum from combat. otherwise, you draw a card and gollum can't be blocked this turn"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    2,
                    Binding: "#1")),
            new Ir.ChangeZone(new Ir.Reference("#1", "them"), new("Library", You, "Top", "AnyOrder")),
            new Ir.ChooseOption(You, [new("land", "Option"), new("nonland", "Option")]),
            new Ir.GuessWhether(Player(Ir.PlayerKind.EachOpponent), new Ir.TopCardIsChosenKind()),
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1)),
            new Ir.Conditional(
                new Ir.OutcomeCondition(Player(Ir.PlayerKind.EachOpponent), "GuessedWrong"),
                Steps(new Ir.Draw(You, 1), new Ir.CombatRestriction(ThisCard, ["BeBlocked"], Duration: new Ir.ThisTurn())),
                new Ir.RemoveFromCombat(ThisCard))));
}
