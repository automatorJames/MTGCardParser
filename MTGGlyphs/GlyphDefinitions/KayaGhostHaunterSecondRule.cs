namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Kaya, Ghost Haunter, held whole with what it means.</summary>
/// <exampledoc>Kaya, Ghost Haunter</exampledoc>
[Fallback]
public class KayaGhostHaunterSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−1]: you get an emblem with, \"at the beginning of your upkeep, this emblem deals 3 damage to the owner of target haunted creature"];

    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -1,
        new Ir.CreateEmblem(
            You,
            new Ir.TriggeredAbility(
                new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
                new Ir.DealDamage(
                    ThisCard,
                    [
                        new(
                            3,
                            new Ir.PlayerSelector(
                                Ir.PlayerKind.OwnerOf,
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Target,
                                    new([CardType.Creature], [new("Haunted", Vocabulary: "PermanentDesignation")]),
                                    Binding: "#1")))]))));
}
