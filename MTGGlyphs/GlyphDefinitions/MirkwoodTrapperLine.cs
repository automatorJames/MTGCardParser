namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mirkwood Trapper, held whole with what it means.</summary>
/// <exampledoc>Mirkwood Trapper</exampledoc>
[WholeLine]
public class MirkwoodTrapperLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player attacks, if they aren't attacking you, that player chooses an attacking creature. it gets +2/+0 until end of turn"];

    // With two players, only your own attacks aren't at you.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerAction(
            You,
            "AttackedWith",
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), new Ir.Special("OneOrMore"), Binding: "#1")),
        new Ir.Pump(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], [CombatState.Attacking])),
            2,
            0,
            Duration: new Ir.UntilPhase(new("EndOfTurn"))));
}
