namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Shadow of the Goblin, held whole with what it means.</summary>
/// <exampledoc>Shadow of the Goblin</exampledoc>
[WholeLine]
public class ShadowOfTheGoblinLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["undying vengeance — whenever you play a land or cast a spell from anywhere other than your hand, this enchantment deals 1 damage to each opponent"];

    // A land played or a spell cast from anywhere but your hand (Triggers: PlaysALandOrCastsASpellNotFromHand).
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "UndyingVengeance",
        new Ir.TriggeredAbility(
            new Ir.PlayerEvent(You, "PlaysALandOrCastsASpellNotFromHand"),
            new Ir.DealDamage(ThisCard, [new(1, Player(Ir.PlayerKind.EachOpponent))])));
}
