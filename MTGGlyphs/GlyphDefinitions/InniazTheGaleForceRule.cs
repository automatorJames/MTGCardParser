namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Inniaz, the Gale Force, held whole with what it means.</summary>
/// <exampledoc>Inniaz, the Gale Force</exampledoc>
[Fallback]
public class InniazTheGaleForceRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever three or more creatures you control with flying attack, each player gains control of a nonland permanent of your choice controlled by the player to their right"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerAction(
            You,
            "AttackedWith",
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new([CardType.Creature], With: [new Ir.HasKeywords(["Flying"])]),
                new Ir.Bound(3, Ir.Comparison.GreaterOrEqual))),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Permanent], [Not(CardType.Land)], YouControl),
                        Binding: "#1")]),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Permanent], [Not(CardType.Land)], new(Player(Ir.PlayerKind.AnyOpponent))),
                        Binding: "#2")]),
            new Ir.GainControl(Player(Ir.PlayerKind.AnyOpponent), new Ir.Reference("#1", "it")),
            new Ir.GainControl(You, new Ir.Reference("#2", "it"))));
}
