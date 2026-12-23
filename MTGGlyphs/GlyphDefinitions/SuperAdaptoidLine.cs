namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Super-Adaptoid, held whole with what it means.</summary>
/// <exampledoc>Super-Adaptoid</exampledoc>
[WholeLine]
public class SuperAdaptoidLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever ", Nib.This, " enters or attacks, choose another target creature. if that creature has haste and ", Nib.This, " doesn't, put a haste counter on ", Nib.This, ". do the same for flying, first strike, double strike, deathtouch, indestructible, lifelink, menace, reach, trample, and vigilance"];

    // For each of eleven keywords the chosen creature has and this doesn't, a keyword counter of it on this.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield", "Attacks"]),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Other: true, Binding: "#2")]),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [
                                        new Ir.Related(Ir.Relation.Is, new Ir.Reference("#2", "that creature", "creature")),
                                        new Ir.HasKeywords(["Haste"])])),
                            Ir.Comparison.GreaterOrEqual,
                            1),
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [new Ir.Related(Ir.Relation.Is, ThisCard), new Ir.HasKeywords(["Haste"])])),
                            Ir.Comparison.Equal,
                            0)]),
                new Ir.PutCounters(ThisCard, new("haste", 1))),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [
                                        new Ir.Related(Ir.Relation.Is, new Ir.Reference("#2", "that creature", "creature")),
                                        new Ir.HasKeywords(["Flying"])])),
                            Ir.Comparison.GreaterOrEqual,
                            1),
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [new Ir.Related(Ir.Relation.Is, ThisCard), new Ir.HasKeywords(["Flying"])])),
                            Ir.Comparison.Equal,
                            0)]),
                new Ir.PutCounters(ThisCard, new("flying", 1))),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [
                                        new Ir.Related(Ir.Relation.Is, new Ir.Reference("#2", "that creature", "creature")),
                                        new Ir.HasKeywords(["FirstStrike"])])),
                            Ir.Comparison.GreaterOrEqual,
                            1),
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [new Ir.Related(Ir.Relation.Is, ThisCard), new Ir.HasKeywords(["FirstStrike"])])),
                            Ir.Comparison.Equal,
                            0)]),
                new Ir.PutCounters(ThisCard, new("first strike", 1))),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [
                                        new Ir.Related(Ir.Relation.Is, new Ir.Reference("#2", "that creature", "creature")),
                                        new Ir.HasKeywords(["DoubleStrike"])])),
                            Ir.Comparison.GreaterOrEqual,
                            1),
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [new Ir.Related(Ir.Relation.Is, ThisCard), new Ir.HasKeywords(["DoubleStrike"])])),
                            Ir.Comparison.Equal,
                            0)]),
                new Ir.PutCounters(ThisCard, new("double strike", 1))),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [
                                        new Ir.Related(Ir.Relation.Is, new Ir.Reference("#2", "that creature", "creature")),
                                        new Ir.HasKeywords(["Deathtouch"])])),
                            Ir.Comparison.GreaterOrEqual,
                            1),
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [new Ir.Related(Ir.Relation.Is, ThisCard), new Ir.HasKeywords(["Deathtouch"])])),
                            Ir.Comparison.Equal,
                            0)]),
                new Ir.PutCounters(ThisCard, new("deathtouch", 1))),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [
                                        new Ir.Related(Ir.Relation.Is, new Ir.Reference("#2", "that creature", "creature")),
                                        new Ir.HasKeywords(["Indestructible"])])),
                            Ir.Comparison.GreaterOrEqual,
                            1),
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [new Ir.Related(Ir.Relation.Is, ThisCard), new Ir.HasKeywords(["Indestructible"])])),
                            Ir.Comparison.Equal,
                            0)]),
                new Ir.PutCounters(ThisCard, new("indestructible", 1))),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [
                                        new Ir.Related(Ir.Relation.Is, new Ir.Reference("#2", "that creature", "creature")),
                                        new Ir.HasKeywords(["Lifelink"])])),
                            Ir.Comparison.GreaterOrEqual,
                            1),
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [new Ir.Related(Ir.Relation.Is, ThisCard), new Ir.HasKeywords(["Lifelink"])])),
                            Ir.Comparison.Equal,
                            0)]),
                new Ir.PutCounters(ThisCard, new("lifelink", 1))),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [
                                        new Ir.Related(Ir.Relation.Is, new Ir.Reference("#2", "that creature", "creature")),
                                        new Ir.HasKeywords(["Menace"])])),
                            Ir.Comparison.GreaterOrEqual,
                            1),
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [new Ir.Related(Ir.Relation.Is, ThisCard), new Ir.HasKeywords(["Menace"])])),
                            Ir.Comparison.Equal,
                            0)]),
                new Ir.PutCounters(ThisCard, new("menace", 1))),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [
                                        new Ir.Related(Ir.Relation.Is, new Ir.Reference("#2", "that creature", "creature")),
                                        new Ir.HasKeywords(["Reach"])])),
                            Ir.Comparison.GreaterOrEqual,
                            1),
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [new Ir.Related(Ir.Relation.Is, ThisCard), new Ir.HasKeywords(["Reach"])])),
                            Ir.Comparison.Equal,
                            0)]),
                new Ir.PutCounters(ThisCard, new("reach", 1))),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [
                                        new Ir.Related(Ir.Relation.Is, new Ir.Reference("#2", "that creature", "creature")),
                                        new Ir.HasKeywords(["Trample"])])),
                            Ir.Comparison.GreaterOrEqual,
                            1),
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [new Ir.Related(Ir.Relation.Is, ThisCard), new Ir.HasKeywords(["Trample"])])),
                            Ir.Comparison.Equal,
                            0)]),
                new Ir.PutCounters(ThisCard, new("trample", 1))),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [
                                        new Ir.Related(Ir.Relation.Is, new Ir.Reference("#2", "that creature", "creature")),
                                        new Ir.HasKeywords(["Vigilance"])])),
                            Ir.Comparison.GreaterOrEqual,
                            1),
                        new Ir.CountCondition(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [CardType.Creature],
                                    With: [new Ir.Related(Ir.Relation.Is, ThisCard), new Ir.HasKeywords(["Vigilance"])])),
                            Ir.Comparison.Equal,
                            0)]),
                new Ir.PutCounters(ThisCard, new("vigilance", 1)))));
}
