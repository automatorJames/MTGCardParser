namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Frodo, Sauron's Bane, held whole with what it means.</summary>
/// <exampledoc>Frodo, Sauron's Bane</exampledoc>
[WholeLine]
public class FrodoSauronsBaneLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{b}{b}{b}: if frodo is a scout, it becomes a halfling rogue with \"whenever this creature deals combat damage to a player, that player loses the game if the ring has tempted you four or more times this game. otherwise, the ring tempts you"];

    // As Figure of Destiny, the ability kept.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{b}", "{b}", "{b}"])],
        new Ir.Conditional(
            new Ir.ObjectIs(ThisCard, [CreatureType.Scout], Tense: "Is"),
            Steps(
                new Ir.Animate(ThisCard, Subtypes: ["Halfling", "Rogue"]),
                new Ir.GrantAbility(
                    ThisCard,
                    new Ir.TriggeredAbility(
                        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
                        new Ir.Conditional(
                            new Ir.CompareCount(new Ir.Special("TimesRingTempted"), Ir.Comparison.GreaterOrEqual, 4),
                            new Ir.GameOutcome(new Ir.Reference(null, "that player"), "Lose"),
                            new Ir.KeywordAction([new("TheRingTemptsYou")])))))));
}
