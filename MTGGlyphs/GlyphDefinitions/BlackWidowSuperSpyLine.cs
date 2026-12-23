namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Black Widow, Super Spy, held whole with what it means.</summary>
/// <exampledoc>Black Widow, Super Spy</exampledoc>
[WholeLine]
public class BlackWidowSuperSpyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever black widow deals combat damage to a player, that player exiles cards from the top of their library until they exile a nonland card. you may put a +1/+1 counter on black widow. if you don't, you may cast the exiled nonland card until end of turn and mana of any type can be spent to cast that spell"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        Steps(
            new Ir.RevealUntil(
                Player(Ir.PlayerKind.ThatPlayer),
                "Exile",
                new("Library", Player(Ir.PlayerKind.ThatPlayer)),
                new Ir.PlayerAction(
                    Player(Ir.PlayerKind.ThatPlayer),
                    "Exile",
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [Not(CardType.Land)]), Binding: "#1"))),
            new Ir.Optional(new Ir.PutCounters(ThisCard, new("+1/+1", 1)), You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "DidNot"),
                new Ir.Optional(
                    Steps(
                        new Ir.PlayCard(
                            You,
                            new Ir.Reference("#1", "the exiled nonland card", "card"),
                            Duration: new Ir.UntilPhase(new("EndOfTurn"))),
                        new Ir.SpendManaAsThough(You, "AnyType", For: [new("Cast", new Ir.Reference("#1", "that spell", "card"))])),
                    You))));
}
