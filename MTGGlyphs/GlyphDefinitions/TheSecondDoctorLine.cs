namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Second Doctor, held whole with what it means.</summary>
/// <exampledoc>The Second Doctor</exampledoc>
[WholeLine]
public class TheSecondDoctorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["how civil of you — at the beginning of your end step, each player may draw a card. each opponent who does can't attack you or permanents you control during their next turn"];

    // As Orzhov Advokist, with one opponent whose next turn comes before yours.
    public Ir.IrNode Means => new Ir.FlavorAbility(
        "how civil of you",
        new Ir.TriggeredAbility(
            new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
            Steps(
                new Ir.Optional(new Ir.Draw(You, 1), You),
                new Ir.PlayerDoes(Player(Ir.PlayerKind.EachOpponent), new Ir.Optional(new Ir.Draw(You, 1), You)),
                new Ir.Conditional(
                    new Ir.OutcomeCondition(Player(Ir.PlayerKind.AnyOpponent), "Did"),
                    new Ir.CombatRestriction(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.EachOpponent)))),
                        ["Attack"],
                        Recipient: "YouOrYourPlaneswalkers",
                        Duration: new Ir.UntilPhase(new("Turn", Whose: You, Next: true)))))));
}
