namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Echoing Assault, held whole with what it means.</summary>
/// <exampledoc>Echoing Assault</exampledoc>
[WholeLine]
public class EchoingAssaultLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you attack a player, choose target nontoken creature that's attacking that player. create a token that's a copy of that creature, except it's 1/1. the token enters tapped and attacking that player. sacrifice it at the beginning of the next end step"];

    // Nacatl War-Pride's shape with the copied creature targeted; the token attacks the defending player, the player attacked in a two-player game.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "AttacksAPlayer"),
        Steps(
            new Ir.CreateTokens(
                new Ir.TokenCopy(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new(
                            [CardType.Creature],
                            [Not(TokenWord.Token)],
                            With: [new Ir.InCombatWith(Player(Ir.PlayerKind.DefendingPlayer), "Attacking")])),
                    true,
                    Exceptions: [new Ir.Animate(new Ir.Reference(null, "it"), 1, 1)],
                    Attacking: true),
                1),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token]))))));
}
