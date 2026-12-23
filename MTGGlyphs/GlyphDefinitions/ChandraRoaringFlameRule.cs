namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Chandra, Roaring Flame, held whole with what it means.</summary>
/// <exampledoc>Chandra, Roaring Flame</exampledoc>
[Fallback]
public class ChandraRoaringFlameRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player dealt damage this way gets an emblem with \"at the beginning of your upkeep, this emblem deals 3 damage to you"];

    // Each opponent gets an emblem dealing them 3 damage each upkeep.
    public Ir.IrNode Means => new Ir.CreateEmblem(
        Player(Ir.PlayerKind.EachOpponent),
        new Ir.TriggeredAbility(new Ir.PhaseEvent(new("Upkeep", "Beginning", You)), new Ir.DealDamage(ThisCard, [new(3, You)])));
}
