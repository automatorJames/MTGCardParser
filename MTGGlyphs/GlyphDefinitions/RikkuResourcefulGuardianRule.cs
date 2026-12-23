namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Rikku, Resourceful Guardian, held whole with what it means.</summary>
/// <exampledoc>Rikku, Resourceful Guardian</exampledoc>
[Fallback]
public class RikkuResourcefulGuardianRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you put one or more counters on a creature, until end of turn, that creature can't be blocked by creatures your opponents control"];

    // As All Will Be One.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EffectEvent(
            new Ir.PutCounters(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#1"),
                new(null, new Ir.Special("OneOrMore")))),
        new Ir.CombatRestriction(
            new Ir.Reference("#1", "that creature"),
            ["BeBlocked"],
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent)))),
            Duration: new Ir.ThisTurn()));
}
