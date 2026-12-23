namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Namor, Atlantean King, held whole with what it means.</summary>
/// <exampledoc>Namor, Atlantean King</exampledoc>
[Fallback]
public class NamorAtlanteanKingRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever namor attacks a player who has more life than you, other creatures you control attacking that player get +2/+0 until end of turn"];

    // Attacking a player (not a planeswalker or battle) who has more life than you: the defending player, in a two-player game.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["AttacksAPlayer"]),
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [CardType.Creature],
                    Controller: YouControl,
                    With: [new Ir.InCombatWith(Player(Ir.PlayerKind.DefendingPlayer), "Attacking")]),
                Other: true),
            2,
            0,
            Duration: new Ir.UntilPhase(new("EndOfTurn"))),
        new Ir.CompareCount(new Ir.LifeTotal(Player(Ir.PlayerKind.DefendingPlayer)), Ir.Comparison.Greater, new Ir.LifeTotal(You)));
}
