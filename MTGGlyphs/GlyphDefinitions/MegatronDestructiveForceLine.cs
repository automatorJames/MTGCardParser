namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Megatron, Destructive Force, held whole with what it means.</summary>
/// <exampledoc>Megatron, Destructive Force</exampledoc>
[WholeLine]
public class MegatronDestructiveForceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever megatron attacks, you may sacrifice another artifact. when you do, megatron deals damage equal to the sacrificed artifact's mana value to target creature. if excess damage would be dealt to that creature this way, instead that damage is dealt to that creature's controller and you convert megatron"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.Optional(
                new Ir.Sacrifice(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Artifact]), Other: true, Binding: "#1")),
                You),
            new Ir.WhenDone(
                You,
                Steps(
                    new Ir.DealDamage(
                        ThisCard,
                        [
                            new(
                                new Ir.CharacteristicOf(new Ir.Reference("#1", "the sacrificed artifact"), "ManaValue"),
                                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#2"))]),
                    new Ir.Conditional(
                        new Ir.CompareCount(new Ir.AmountThisWay("ExcessDamage"), Ir.Comparison.Greater, 0),
                        Steps(
                            new Ir.DealDamage(
                                ThisCard,
                                [
                                    new(
                                        new Ir.AmountThisWay("ExcessDamage"),
                                        new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#2", "that creature")))]),
                            new Ir.Transform(ThisCard)))))));
}
