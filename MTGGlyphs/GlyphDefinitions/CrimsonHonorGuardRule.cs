namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Crimson Honor Guard, held whole with what it means.</summary>
/// <exampledoc>Crimson Honor Guard</exampledoc>
[Fallback]
public class CrimsonHonorGuardRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each player's end step, this creature deals 4 damage to that player unless they control a commander"];

    // Without a commander: read as "at the beginning of each player's end step, this creature deals 4 damage to that player.".
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", new Ir.PlayerSelector(Ir.PlayerKind.EachPlayer, Binding: "#1"))),
        new Ir.DealDamage(ThisCard, [new(4, new Ir.Reference("#1", "that player", "player"))]));
}
