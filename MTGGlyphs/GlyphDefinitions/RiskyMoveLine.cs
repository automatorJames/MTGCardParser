namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Risky Move, held whole with what it means.</summary>
/// <exampledoc>Risky Move</exampledoc>
[WholeLine]
public class RiskyMoveLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you gain control of this enchantment from another player, choose a creature you control and an opponent. flip a coin. if you lose the flip, that opponent gains control of that creature"];

    // When you gain control of it from another player: choose a creature you control and an opponent, flip a coin; if you lose, that opponent gains control of that creature.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["ControlGained"]),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Creature], Controller: YouControl), 1, Binding: "#2")]),
            new Ir.ChooseEffect(You, ["Opponent"]),
            new Ir.FlipCoin(You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "LostFlip"),
                new Ir.GainControl(Player(Ir.PlayerKind.Chosen), new Ir.Reference("#2", "that creature", "creature")))));
}
