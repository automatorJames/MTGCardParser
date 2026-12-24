namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tide of War, held whole with what it means.</summary>
/// <exampledoc>Tide of War</exampledoc>
[WholeLine]
public class TideOfWarLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more creatures block, flip a coin. if you win the flip, each blocking creature is sacrificed by its controller. if you lose the flip, each blocked creature is sacrificed by its controller"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), new Ir.Special("OneOrMore"), Binding: "#1"),
            ["Blocks"]),
        Steps(
            new Ir.FlipCoin(You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "WonFlip"),
                new Ir.Sacrifice(
                    Player(Ir.PlayerKind.EachPlayer),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Each,
                        new([CardType.Creature], [CombatState.Blocking], new(Player(Ir.PlayerKind.ThatPlayer))),
                        Binding: "#2"))),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "LostFlip"),
                new Ir.Sacrifice(
                    Player(Ir.PlayerKind.EachPlayer),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Each,
                        new([CardType.Creature], [CombatState.Blocked], new(Player(Ir.PlayerKind.ThatPlayer))),
                        Binding: "#3")))));
}
