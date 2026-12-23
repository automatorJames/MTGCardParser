namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Anowon, the Ruin Thief, held whole with what it means.</summary>
/// <exampledoc>Anowon, the Ruin Thief</exampledoc>
[WholeLine]
public class AnowonTheRuinThiefLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more rogues you control deal combat damage to a player, that player mills a card for each 1 damage dealt to them. if the player mills at least one creature card this way, you draw a card. (to mill a card, a player puts the top card of their library into their graveyard"];

    // Whenever one or more rogues you control deal combat damage to a player, that player mills that many cards. if a creature card was milled this way, draw a card.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CreatureType.Rogue], Controller: YouControl),
                new Ir.Special("OneOrMore"),
                Binding: "#1"),
            ["DealsCombatDamageToAPlayer"]),
        Steps(
            new Ir.Mill(new Ir.Reference(null, "that player"), new Ir.Special("ThatMany")),
            new Ir.Conditional(
                new Ir.WasAffectedThisWay(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [CardType.Creature])),
                    "Milled"),
                new Ir.Draw(You, 1))));
}
