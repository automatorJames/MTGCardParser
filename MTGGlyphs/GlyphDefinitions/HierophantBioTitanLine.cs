namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Hierophant Bio-Titan, held whole with what it means.</summary>
/// <exampledoc>Hierophant Bio-Titan</exampledoc>
[WholeLine]
public class HierophantBioTitanLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["frenzied metabolism — as an additional cost to cast this spell, you may remove any number of +1/+1 counters from among creatures you control. this spell costs {2} less to cast for each counter removed this way"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.AdditionalCost(
                ThisCard,
                new Ir.ActionCost(
                    new Ir.Optional(
                        new Ir.RemoveCounters(
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                            new("+1/+1", new Ir.Special("AnyNumber"))),
                        You))),
            new Ir.StaticAbility(
                new Ir.CostModification(
                    ThisCard,
                    new(["{2}"]),
                    "Less",
                    "Cast",
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Those,
                            new([Ir.ObjectKind.Counter], [Ir.AffectedThisWay.RemovedThisWay])))))]);
}
