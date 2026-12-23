namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Nuka-Nuke Launcher, held whole with what it means.</summary>
/// <exampledoc>Nuka-Nuke Launcher</exampledoc>
[Fallback]
public class NukaNukeLauncherRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever equipped creature attacks, until the end of defending player's next turn, that player gets two rad counters whenever they cast a spell"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])),
            ["Attacks"]),
        new Ir.Lasting(
            new Ir.Delayed(
                new Ir.SpellCastEvent(
                    Player(Ir.PlayerKind.DefendingPlayer),
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell]))),
                new Ir.PutCounters(Player(Ir.PlayerKind.ThatPlayer), new("rad", 2))),
            new Ir.UntilPhase(new("Turn", "End", Player(Ir.PlayerKind.DefendingPlayer), true))));
}
