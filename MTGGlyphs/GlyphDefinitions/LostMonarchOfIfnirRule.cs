namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Lost Monarch of Ifnir, held whole with what it means.</summary>
/// <exampledoc>Lost Monarch of Ifnir</exampledoc>
[Fallback]
public class LostMonarchOfIfnirRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your second main phase, if a player was dealt combat damage by a zombie this turn, mill three cards, then you may return a creature card from your graveyard to your hand"];

    // At the beginning of your second main phase, if a zombie dealt combat damage to a player this turn, mill three cards. then you may return a creature card from your graveyard to your hand.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("SecondMainPhase", "Beginning", You)),
        Steps(
            new Ir.Conditional(
                new Ir.Happened(
                    new Ir.ObjectEvent(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Zombie]), Binding: "#1"),
                        ["DealtCombatDamageToAPlayer"]),
                    "ThisTurn"),
                new Ir.Mill(You, 3)),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You))),
                    new("Hand", You)),
                You)),
        new Ir.Happened(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Zombie]), Binding: "#1"),
                ["DealtCombatDamageToAPlayer"]),
            "ThisTurn"));
}
