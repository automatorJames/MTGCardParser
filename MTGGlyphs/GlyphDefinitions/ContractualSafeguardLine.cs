namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Contractual Safeguard, held whole with what it means.</summary>
/// <exampledoc>Contractual Safeguard</exampledoc>
[WholeLine]
public class ContractualSafeguardLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose a kind of counter on a creature you control. put a counter of that kind on each other creature you control"];

    // The creature first, then a kind on it.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Creature],
                            Controller: YouControl,
                            With: [new Ir.WithCounters(new(null, new Ir.Bound(1, Ir.Comparison.GreaterOrEqual)))]),
                        Binding: "#1")]),
            new Ir.ChooseEffect(You, ["CounterKind"], [new Ir.Reference("#1", "it")]),
            new Ir.PutCounters(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new(
                        [CardType.Creature],
                        Controller: YouControl,
                        With: [new Ir.Related(Ir.Relation.OtherThan, new Ir.Reference("#1", "it"))])),
                new("OfTheChosenKind", 1))));
}
