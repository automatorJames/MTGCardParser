namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Vengeful Villagers, held whole with what it means.</summary>
/// <exampledoc>Vengeful Villagers</exampledoc>
[WholeLine]
public class VengefulVillagersLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature attacks, choose target creature an opponent controls. tap it, then you may sacrifice an artifact or creature. if you do, put a stun counter on the chosen creature. (if a permanent with a stun counter would become untapped, remove one from it instead"];

    // The chosen card is the target (engine round one hundred and twenty-two)
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                        Binding: "#2")]),
            Steps(
                new Ir.Tap(new Ir.Reference("#2", "it", "creature")),
                new Ir.Optional(
                    new Ir.Sacrifice(
                        You,
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Artifact, CardType.Creature]), Binding: "#3")),
                    You)),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.PutCounters(new Ir.Reference("#2", "the chosen creature", "artifact or creature"), new("stun", 1)))));
}
