namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mirkwood Trapper, held whole with what it means.</summary>
/// <exampledoc>Mirkwood Trapper</exampledoc>
[WholeLine]
public class MirkwoodTrapperLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player attacks, if they aren't attacking you, that player chooses an attacking creature. it gets +2/+0 until end of turn"];

    // Also an opponent who attacks only a planeswalker you control or a battle you protect.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerAction(
            Player(Ir.PlayerKind.AnyPlayer),
            "AttackedWith",
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), new Ir.Special("OneOrMore"))),
        Steps(
            new Ir.ChooseEffect(
                Player(Ir.PlayerKind.ThatPlayer),
                From: [new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Creature], [CombatState.Attacking]), 1, Binding: "#1")]),
            new Ir.Pump(new Ir.Reference("#1", "it"), 2, 0, Duration: new Ir.UntilPhase(new("EndOfTurn")))),
        If: new Ir.Not(new Ir.Controls(
            Player(Ir.PlayerKind.ThatPlayer),
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], With: [new Ir.InCombatWith(You, "Attacking")])))));
}
