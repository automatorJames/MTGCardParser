namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sin, Unending Cataclysm, held whole with what it means.</summary>
/// <exampledoc>Sin, Unending Cataclysm</exampledoc>
[WholeLine]
public class SinUnendingCataclysmLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as sin enters, remove all counters from any number of artifacts, creatures, and enchantments. sin enters with x +1/+1 counters on it, where x is twice the number of counters removed this way"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ReplacementAbility(
                new Ir.AsEventHappens(
                    new Ir.ObjectEvent(ThisCard, ["Enters"]),
                    Steps(
                        new Ir.ChooseCards(
                            You,
                            new Ir.Special("AnyNumber"),
                            null,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([CardType.Artifact, CardType.Creature, CardType.Enchantment]))),
                        new Ir.RemoveCounters(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), new(null, new Ir.Special("All")))))),
            new Ir.ReplacementAbility(
                new Ir.EntersBattlefield(
                    ThisCard,
                    With: [
                        new Ir.PutCounters(
                            null,
                            new(
                                "+1/+1",
                                new Ir.Product(
                                    2,
                                    new Ir.CountOf(
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.All,
                                            new([Ir.ObjectKind.Counter], [Ir.AffectedThisWay.RemovedThisWay]))))))]))]);
}
