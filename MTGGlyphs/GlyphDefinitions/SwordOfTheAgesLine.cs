namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sword of the Ages, held whole with what it means.</summary>
/// <exampledoc>Sword of the Ages</exampledoc>
[WholeLine]
public class SwordOfTheAgesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}, sacrifice this artifact and any number of creatures you control: this artifact deals x damage to any target, where x is the total power of the creatures sacrificed this way, then exile this artifact and those creature cards"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.TapSelf(),
            new Ir.ActionCost(
                new Ir.Sacrifice(
                    You,
                    new Ir.Union(
                        [
                            ThisCard,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([CardType.Creature], Controller: YouControl),
                                new Ir.Special("AnyNumber"))])))],
        new Ir.LetVariable(
            Steps(
                new Ir.DealDamage(
                    ThisCard,
                    [new(new Ir.Variable("X"), new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any])))]),
                new Ir.Exile(
                    new Ir.Union(
                        [
                            ThisCard,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Those,
                                new([Ir.ObjectKind.Card], [CardType.Creature, Ir.AffectedThisWay.SacrificedThisWay]))]))),
            "X",
            new Ir.TotalOf(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Creature], [Ir.AffectedThisWay.SacrificedThisWay])),
                "Power")));
}
