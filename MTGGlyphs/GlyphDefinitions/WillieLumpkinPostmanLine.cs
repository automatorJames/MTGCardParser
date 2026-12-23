namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Willie Lumpkin, Postman, held whole with what it means.</summary>
/// <exampledoc>Willie Lumpkin, Postman</exampledoc>
[WholeLine]
public class WillieLumpkinPostmanLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever willie lumpkin deals combat damage to an opponent, you draw a card and that player may draw a card. if they do, that player can't attack you or permanents you control during their next turn"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAnOpponent"]),
        Steps(
            new Ir.Draw(You, 1),
            new Ir.Optional(new Ir.Draw(Player(Ir.PlayerKind.EachOpponent), 1), Player(Ir.PlayerKind.EachOpponent)),
            new Ir.Conditional(
                new Ir.OutcomeCondition(Player(Ir.PlayerKind.EachOpponent), "Did"),
                new Ir.CombatRestriction(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.EachOpponent)))),
                    ["Attack"],
                    Recipient: "YouOrYourPlaneswalkers",
                    Duration: new Ir.UntilPhase(new("Turn", Whose: You, Next: true))))));
}
