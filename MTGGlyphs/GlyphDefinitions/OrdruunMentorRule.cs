namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Ordruun Mentor, held whole with what it means.</summary>
/// <exampledoc>Ordruun Mentor</exampledoc>
[Fallback]
public class OrdruunMentorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you attack a player, target creature that's attacking that player gains first strike until end of turn"];

    // Two players: the player attacked is the defending player, so "that's attacking that player" is attacking the defending player (not a planeswalker or battle).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "AttacksAPlayer"),
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Creature], With: [new Ir.InCombatWith(Player(Ir.PlayerKind.DefendingPlayer), "Attacking")])),
            Keywords: [new("FirstStrike")],
            Duration: new Ir.UntilPhase(new("EndOfTurn"))));
}
