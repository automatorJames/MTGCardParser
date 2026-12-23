namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Loot Dispute, held whole with what it means.</summary>
/// <exampledoc>Loot Dispute</exampledoc>
[Fallback]
public class LootDisputeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you attack the player who has the initiative, create a treasure token"];

    // The player attacked, in a two-player game the defending player, has the initiative.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "AttacksAPlayer"),
        new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Treasure"), 1),
        new Ir.HasDesignation(Player(Ir.PlayerKind.DefendingPlayer), "Initiative"));
}
