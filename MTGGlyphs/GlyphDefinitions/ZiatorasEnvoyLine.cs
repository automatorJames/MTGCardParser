namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ziatora's Envoy, held whole with what it means.</summary>
/// <exampledoc>Ziatora's Envoy</exampledoc>
[WholeLine]
public class ZiatorasEnvoyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature deals combat damage to a player, look at the top card of your library. you may play a land from the top of your library or cast a spell with mana value less than or equal to the damage dealt from the top of your library without paying its mana cost. if you don't, put that card into your hand"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1,
                    Binding: "#1")),
            new Ir.Optional(
                new Ir.ChoiceOf(
                    [
                        new Ir.PlayCard(
                            You,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([Ir.ObjectKind.Card], [CardType.Land, Ir.Position.Top], Zone: new("Library", You)),
                                1)),
                        new Ir.PlayCard(
                            You,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [Ir.ObjectKind.Card],
                                    [Ir.Position.Top],
                                    With: [
                                        new Ir.CharacteristicBound(
                                            ["ManaValue"],
                                            new Ir.AmountThisWay("DamageDealt"),
                                            Ir.Comparison.LessOrEqual)],
                                    Zone: new("Library", You)),
                                1),
                            Free: true)]),
                You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "DidNot"),
                new Ir.ChangeZone(new Ir.Reference("#1", "that card"), new("Hand", You)))));
}
