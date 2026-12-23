namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Indominus Rex, Alpha, held whole with what it means.</summary>
/// <exampledoc>Indominus Rex, Alpha</exampledoc>
[WholeLine]
public class IndominusRexAlphaLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as indominus rex enters, discard any number of creature cards. it enters with a flying counter on it if a card discarded this way has flying. the same is true for first strike, double strike, deathtouch, hexproof, haste, indestructible, lifelink, menace, reach, trample, and vigilance"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.AsEventHappens(
            new Ir.ObjectEvent(ThisCard, ["Enters"]),
            Steps(
                new Ir.Discard(You, new Ir.Special("AnyNumber"), new(Qualifiers: [CardType.Creature])),
                new Ir.Conditional(
                    new Ir.ThereAre(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                [Ir.AffectedThisWay.DiscardedThisWay],
                                With: [new Ir.HasKeywords(["Flying"])]))),
                    new Ir.PutCounters(ThisCard, new("flying", 1))),
                new Ir.Conditional(
                    new Ir.ThereAre(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                [Ir.AffectedThisWay.DiscardedThisWay],
                                With: [new Ir.HasKeywords(["FirstStrike"])]))),
                    new Ir.PutCounters(ThisCard, new("first strike", 1))),
                new Ir.Conditional(
                    new Ir.ThereAre(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                [Ir.AffectedThisWay.DiscardedThisWay],
                                With: [new Ir.HasKeywords(["DoubleStrike"])]))),
                    new Ir.PutCounters(ThisCard, new("double strike", 1))),
                new Ir.Conditional(
                    new Ir.ThereAre(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                [Ir.AffectedThisWay.DiscardedThisWay],
                                With: [new Ir.HasKeywords(["Deathtouch"])]))),
                    new Ir.PutCounters(ThisCard, new("deathtouch", 1))),
                new Ir.Conditional(
                    new Ir.ThereAre(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                [Ir.AffectedThisWay.DiscardedThisWay],
                                With: [new Ir.HasKeywords(["Hexproof"])]))),
                    new Ir.PutCounters(ThisCard, new("hexproof", 1))),
                new Ir.Conditional(
                    new Ir.ThereAre(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                [Ir.AffectedThisWay.DiscardedThisWay],
                                With: [new Ir.HasKeywords(["Haste"])]))),
                    new Ir.PutCounters(ThisCard, new("haste", 1))),
                new Ir.Conditional(
                    new Ir.ThereAre(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                [Ir.AffectedThisWay.DiscardedThisWay],
                                With: [new Ir.HasKeywords(["Indestructible"])]))),
                    new Ir.PutCounters(ThisCard, new("indestructible", 1))),
                new Ir.Conditional(
                    new Ir.ThereAre(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                [Ir.AffectedThisWay.DiscardedThisWay],
                                With: [new Ir.HasKeywords(["Lifelink"])]))),
                    new Ir.PutCounters(ThisCard, new("lifelink", 1))),
                new Ir.Conditional(
                    new Ir.ThereAre(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                [Ir.AffectedThisWay.DiscardedThisWay],
                                With: [new Ir.HasKeywords(["Menace"])]))),
                    new Ir.PutCounters(ThisCard, new("menace", 1))),
                new Ir.Conditional(
                    new Ir.ThereAre(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                [Ir.AffectedThisWay.DiscardedThisWay],
                                With: [new Ir.HasKeywords(["Reach"])]))),
                    new Ir.PutCounters(ThisCard, new("reach", 1))),
                new Ir.Conditional(
                    new Ir.ThereAre(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                [Ir.AffectedThisWay.DiscardedThisWay],
                                With: [new Ir.HasKeywords(["Trample"])]))),
                    new Ir.PutCounters(ThisCard, new("trample", 1))),
                new Ir.Conditional(
                    new Ir.ThereAre(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                [Ir.AffectedThisWay.DiscardedThisWay],
                                With: [new Ir.HasKeywords(["Vigilance"])]))),
                    new Ir.PutCounters(ThisCard, new("vigilance", 1))))));
}
