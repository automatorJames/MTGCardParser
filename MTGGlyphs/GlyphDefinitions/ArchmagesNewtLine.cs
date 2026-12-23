namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Archmage's Newt, held whole with what it means.</summary>
/// <exampledoc>Archmage's Newt</exampledoc>
[WholeLine]
public class ArchmagesNewtLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature deals combat damage to a player, target instant or sorcery card in your graveyard gains flashback until end of turn. the flashback cost is equal to its mana cost. that card gains flashback {0} until end of turn instead if this creature is saddled. (you may cast that card from your graveyard for its flashback cost. then exile it"];

    // Flashback {0} instead if this creature is saddled; otherwise its mana cost.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
                Steps(
                    new Ir.Pump(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])],
                                Zone: new("Graveyard", You)),
                            Binding: "#1"),
                        Keywords: [new("Flashback")],
                        Duration: new Ir.UntilPhase(new("EndOfTurn"))),
                    new Ir.Conditional(
                        new Ir.ObjectIs(ThisCard, [PermanentDesignation.Saddled]),
                        new Ir.Pump(
                            new Ir.Reference("#1", "that card"),
                            Keywords: [new("Flashback", Cost: new Ir.PayMana(["{0}"]))],
                            Duration: new Ir.UntilPhase(new("EndOfTurn")))))),
            new Ir.StaticAbility(new Ir.KeywordCostIsManaCost("Flashback", ThisCard))]);
}
