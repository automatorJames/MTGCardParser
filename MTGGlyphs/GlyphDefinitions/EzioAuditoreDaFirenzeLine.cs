namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ezio Auditore da Firenze, held whole with what it means.</summary>
/// <exampledoc>Ezio Auditore da Firenze</exampledoc>
[WholeLine]
public class EzioAuditoreDaFirenzeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever ezio deals combat damage to a player, you may pay {w}{u}{b}{r}{g} if that player has 10 or less life. when you do, that player loses the game"];

    // Paid as it resolves, that player's life looked at then.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        new Ir.Conditional(
            new Ir.CompareCount(new Ir.LifeTotal(new Ir.Reference(null, "that player")), Ir.Comparison.LessOrEqual, 10),
            Steps(
                new Ir.Optional(new Ir.PayCost(new Ir.PayMana(["{w}", "{u}", "{b}", "{r}", "{g}"]), You), You),
                new Ir.WhenDone(You, new Ir.GameOutcome(new Ir.Reference(null, "that player"), "Lose")))));
}
