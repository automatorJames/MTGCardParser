namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Zara, Renegade Recruiter, held whole with what it means.</summary>
/// <exampledoc>Zara, Renegade Recruiter</exampledoc>
[WholeLine]
public class ZaraRenegadeRecruiterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever zara attacks, look at defending player's hand. you may put a creature card from it onto the battlefield under your control tapped and attacking that player or a planeswalker they control. return that creature to its owner's hand at the beginning of the next end step"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.DefendingPlayer))))),
            new Ir.Optional(
                Steps(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [Ir.ObjectKind.Card],
                                [CardType.Creature],
                                Zone: new("Hand", Player(Ir.PlayerKind.DefendingPlayer))),
                            Binding: "#9"),
                        new("Battlefield"),
                        true,
                        You,
                        ["Attacking"]),
                    new Ir.ReselectAttack(new Ir.Reference("#9", "that creature")),
                    new Ir.Delayed(
                        new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                        new Ir.ChangeZone(
                            new Ir.Reference("#9", "that creature"),
                            new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its")))))),
                You)));
}
