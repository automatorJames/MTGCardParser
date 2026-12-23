namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Osteomancer Adept, held whole with what it means.</summary>
/// <exampledoc>Osteomancer Adept</exampledoc>
[WholeLine]
public class OsteomancerAdeptLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: until end of turn, you may cast creature spells from your graveyard by foraging in addition to paying their other costs. if you cast a spell this way, that creature enters with a finality counter on it. (to forage, exile three cards from your graveyard or sacrifice a food. if a creature with a finality counter on it would die, exile it instead"];

    // Until end of turn: cast creature spells from your graveyard by foraging, entering with a finality counter.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.TapSelf()],
                Steps(
                    new Ir.Lasting(
                        new Ir.GrantAbility(
                            ThisCard,
                            new Ir.StaticAbility(
                                new Ir.MayPlayFrom(
                                    You,
                                    [
                                        new(
                                            "Cast",
                                            new Ir.ObjectSelector(
                                                Ir.Quantifier.Any,
                                                new([Ir.ObjectKind.Spell], [CardType.Creature])))],
                                    new("Graveyard", You),
                                    Using: new Ir.KeywordCost(new("Forage"))))),
                        new Ir.UntilPhase(new("EndOfTurn"))),
                    new Ir.Lasting(
                        new Ir.GrantAbility(
                            ThisCard,
                            new Ir.StaticAbility(
                                new Ir.EntersBattlefield(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([CardType.Creature], With: [new Ir.CastFrom(new("Graveyard", You))])),
                                    With: [new Ir.PutCounters(null, new("finality", 1))]))),
                        new Ir.UntilPhase(new("EndOfTurn"))))),
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.ObjectEvent(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([CardType.Creature], With: [new Ir.WithCounters(new("finality", 1))]),
                            Binding: "#1"),
                        ["Die"]),
                    new Ir.Exile(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([CardType.Creature], With: [new Ir.WithCounters(new("finality", 1))]),
                            Binding: "#1"))))]);
}
