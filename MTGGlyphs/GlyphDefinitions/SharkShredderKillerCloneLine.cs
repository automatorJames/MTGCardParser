namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Shark Shredder, Killer Clone, held whole with what it means.</summary>
/// <exampledoc>Shark Shredder, Killer Clone</exampledoc>
[WholeLine]
public class SharkShredderKillerCloneLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever shark shredder deals combat damage to a player, put up to one target creature card from that player's graveyard onto the battlefield under your control. it enters tapped and attacking that player"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", Player(Ir.PlayerKind.ThatPlayer))),
                1,
                true),
            new("Battlefield"),
            true,
            You,
            ["Attacking"]));
}
