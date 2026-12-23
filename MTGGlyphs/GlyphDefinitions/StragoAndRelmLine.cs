namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Strago and Relm, held whole with what it means.</summary>
/// <exampledoc>Strago and Relm</exampledoc>
[WholeLine]
public class StragoAndRelmLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["sketch and lore — {2}{r}, {t}: target opponent exiles cards from the top of their library until they exile an instant, sorcery, or creature card. you may cast that card without paying its mana cost. if you cast a creature spell this way, it gains haste and \"at the beginning of the end step, sacrifice this creature.\" activate only as a sorcery"];

    public override Joiner Joiner => Joiner.None;

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.FlavorAbility(
                "sketch and lore",
                new Ir.ActivatedAbility(
                    [new Ir.PayMana(["{2}", "{r}"]), new Ir.TapSelf()],
                    Steps(
                        new Ir.RevealUntil(
                            new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                            "Exile",
                            new("Library", Player(Ir.PlayerKind.ThatPlayer)),
                            new Ir.PlayerAction(
                                Player(Ir.PlayerKind.ThatPlayer),
                                "Exile",
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery, CardType.Creature])])))),
                        new Ir.Optional(
                            new Ir.PlayCard(
                                You,
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Those,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery, CardType.Creature])]),
                                    Binding: "#3"),
                                Free: true),
                            You),
                        new Ir.Conditional(
                            new Ir.OutcomeCondition(You, "Did"),
                            new Ir.Conditional(
                                new Ir.IsKind(new Ir.Reference("#3", "it"), [CardType.Creature]),
                                Steps(
                                    new Ir.Pump(new Ir.Reference("#3", "it"), Keywords: [new("Haste")]),
                                    new Ir.GrantAbility(
                                        new Ir.Reference("#3", "it"),
                                        new Ir.TriggeredAbility(
                                            new Ir.PhaseEvent(new("EndStep", "Beginning")),
                                            new Ir.Sacrifice(You, ThisCard))))))))),
            new Ir.ActivationLimits([new("SorcerySpeed")])]);
}
