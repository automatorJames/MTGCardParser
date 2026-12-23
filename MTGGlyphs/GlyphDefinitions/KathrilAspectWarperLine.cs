namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Kathril, Aspect Warper, held whole with what it means.</summary>
/// <exampledoc>Kathril, Aspect Warper</exampledoc>
[WholeLine]
public class KathrilAspectWarperLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when kathril enters, put a flying counter on any creature you control if a creature card in your graveyard has flying. repeat this process for first strike, double strike, deathtouch, hexproof, indestructible, lifelink, menace, reach, trample, and vigilance. then put a +1/+1 counter on kathril for each counter put on a creature this way"];

    // Each +1/+1 counter goes on beside the counter it is for.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Conditional(
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [new Ir.HasKeywords(["Flying"])],
                            Zone: new("Graveyard", You)))),
                Steps(
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)),
                        new("flying", 1)),
                    new Ir.PutCounters(ThisCard, new("+1/+1", 1)))),
            new Ir.Conditional(
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [new Ir.HasKeywords(["First strike"])],
                            Zone: new("Graveyard", You)))),
                Steps(
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)),
                        new("first strike", 1)),
                    new Ir.PutCounters(ThisCard, new("+1/+1", 1)))),
            new Ir.Conditional(
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [new Ir.HasKeywords(["Double strike"])],
                            Zone: new("Graveyard", You)))),
                Steps(
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)),
                        new("double strike", 1)),
                    new Ir.PutCounters(ThisCard, new("+1/+1", 1)))),
            new Ir.Conditional(
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [new Ir.HasKeywords(["Deathtouch"])],
                            Zone: new("Graveyard", You)))),
                Steps(
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)),
                        new("deathtouch", 1)),
                    new Ir.PutCounters(ThisCard, new("+1/+1", 1)))),
            new Ir.Conditional(
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [new Ir.HasKeywords(["Hexproof"])],
                            Zone: new("Graveyard", You)))),
                Steps(
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)),
                        new("hexproof", 1)),
                    new Ir.PutCounters(ThisCard, new("+1/+1", 1)))),
            new Ir.Conditional(
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [new Ir.HasKeywords(["Indestructible"])],
                            Zone: new("Graveyard", You)))),
                Steps(
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)),
                        new("indestructible", 1)),
                    new Ir.PutCounters(ThisCard, new("+1/+1", 1)))),
            new Ir.Conditional(
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [new Ir.HasKeywords(["Lifelink"])],
                            Zone: new("Graveyard", You)))),
                Steps(
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)),
                        new("lifelink", 1)),
                    new Ir.PutCounters(ThisCard, new("+1/+1", 1)))),
            new Ir.Conditional(
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [new Ir.HasKeywords(["Menace"])],
                            Zone: new("Graveyard", You)))),
                Steps(
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)),
                        new("menace", 1)),
                    new Ir.PutCounters(ThisCard, new("+1/+1", 1)))),
            new Ir.Conditional(
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [new Ir.HasKeywords(["Reach"])],
                            Zone: new("Graveyard", You)))),
                Steps(
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)),
                        new("reach", 1)),
                    new Ir.PutCounters(ThisCard, new("+1/+1", 1)))),
            new Ir.Conditional(
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [new Ir.HasKeywords(["Trample"])],
                            Zone: new("Graveyard", You)))),
                Steps(
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)),
                        new("trample", 1)),
                    new Ir.PutCounters(ThisCard, new("+1/+1", 1)))),
            new Ir.Conditional(
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [new Ir.HasKeywords(["Vigilance"])],
                            Zone: new("Graveyard", You)))),
                Steps(
                    new Ir.PutCounters(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)),
                        new("vigilance", 1)),
                    new Ir.PutCounters(ThisCard, new("+1/+1", 1))))));
}
