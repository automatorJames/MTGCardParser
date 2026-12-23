namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mari, the Killing Quill, held whole with what it means.</summary>
/// <exampledoc>Mari, the Killing Quill</exampledoc>
[WholeLine]
public class MariTheKillingQuillLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["assassins, mercenaries, and rogues you control have deathtouch and \"whenever this creature deals combat damage to a player, you may remove a hit counter from a card that player owns in exile. if you do, draw a card and create two treasure tokens"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        Steps(
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CreatureType.Assassin, CreatureType.Mercenary, CreatureType.Rogue], Controller: YouControl)),
                Keywords: [new("Deathtouch")]),
            new Ir.GrantAbility(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CreatureType.Assassin, CreatureType.Mercenary, CreatureType.Rogue], Controller: YouControl)),
                new Ir.TriggeredAbility(
                    new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
                    new Ir.Conditional(
                        new Ir.CompareCount(
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        With: [new Ir.WithCounters(new("hit", 1))],
                                        Zone: new("Exile", new Ir.Reference(null, "that player"))))),
                            Ir.Comparison.GreaterOrEqual,
                            1),
                        Steps(
                            new Ir.Optional(
                                new Ir.RemoveCounters(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Any,
                                        new(
                                            [Ir.ObjectKind.Card],
                                            With: [new Ir.WithCounters(new("hit", 1))],
                                            Zone: new("Exile", new Ir.Reference(null, "that player")))),
                                    new("hit", 1)),
                                You),
                            new Ir.Conditional(
                                new Ir.OutcomeCondition(You, "Did"),
                                Steps(new Ir.Draw(You, 1), new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Treasure"), 2)))))))));
}
