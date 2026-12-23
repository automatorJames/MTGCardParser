namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Azure Fleet Admiral, held whole with what it means.</summary>
/// <exampledoc>Azure Fleet Admiral</exampledoc>
[Fallback]
public class AzureFleetAdmiralRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature can't be blocked by creatures the monarch controls"];

    // The blockers are the defending player's.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CombatRestriction(ThisCard, ["BeBlocked"]),
        new Ir.HasDesignation(Player(Ir.PlayerKind.DefendingPlayer), "Monarch"));
}
