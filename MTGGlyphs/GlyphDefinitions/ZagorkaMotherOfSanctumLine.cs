namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Zagorka, Mother of Sanctum, held whole with what it means.</summary>
/// <exampledoc>Zagorka, Mother of Sanctum</exampledoc>
[WholeLine]
public class ZagorkaMotherOfSanctumLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, each player may create a tapped land token named sanctum with \"{t}: add one mana of any color.\" each opponent who does can't attack you during their next turn"];

    public override Joiner Joiner => Joiner.None;

    // As The Second Doctor.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        Steps(
            new Ir.Optional(
                new Ir.CreateTokens(
                    new Ir.TokenSpec(
                        ["Land"],
                        Name: "Sanctum",
                        Abilities: [new Ir.ActivatedAbility([new Ir.TapSelf()], new Ir.AddMana([new Ir.ManaChoice(1, "AnyColor")]))],
                        Tapped: true),
                    1),
                You),
            new Ir.PlayerDoes(
                Player(Ir.PlayerKind.EachOpponent),
                new Ir.Optional(
                    new Ir.CreateTokens(
                        new Ir.TokenSpec(
                            ["Land"],
                            Name: "Sanctum",
                            Abilities: [new Ir.ActivatedAbility([new Ir.TapSelf()], new Ir.AddMana([new Ir.ManaChoice(1, "AnyColor")]))],
                            Tapped: true),
                        1),
                    You)),
            new Ir.Conditional(
                new Ir.OutcomeCondition(Player(Ir.PlayerKind.AnyOpponent), "Did"),
                new Ir.CombatRestriction(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.EachOpponent)))),
                    ["Attack"],
                    Recipient: "You",
                    Duration: new Ir.UntilPhase(new("Turn", Whose: You, Next: true))))));
}
