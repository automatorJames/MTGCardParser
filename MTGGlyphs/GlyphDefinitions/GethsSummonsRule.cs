namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Geth's Summons, held whole with what it means.</summary>
/// <exampledoc>Geth's Summons</exampledoc>
[Fallback]
public class GethsSummonsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["corrupted — for each opponent who has three or more poison counters as you cast this spell, put up to one target creature card from that player's graveyard onto the battlefield under your control"];

    // One opponent: a card from their graveyard if they had three or more poison counters as it was cast.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.HasCountersCondition(
                Player(Ir.PlayerKind.AnyOpponent),
                new("poison", new Ir.Bound(3, Ir.Comparison.GreaterOrEqual)),
                Tense: nameof(Ir.ControlledWhen.AsCast)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", Player(Ir.PlayerKind.AnyOpponent))),
                    1,
                    true),
                new("Battlefield"),
                UnderControlOf: You)));
}
