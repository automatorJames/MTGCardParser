namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Imprison, held whole with what it means.</summary>
/// <exampledoc>Imprison</exampledoc>
[WholeLine]
public class ImprisonSecondLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever enchanted creature attacks or blocks, you may pay {1}. if you do, tap the creature, remove it from combat, and creatures it was blocking that had become blocked by only that creature this combat become unblocked. if you don't, destroy this aura"];

    // Out of combat for {1}, what it alone blocked unblocked; or the aura goes.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1"),
            ["AttacksOrBlocks"]),
        Steps(
            new Ir.Optional(new Ir.PayCost(new Ir.PayMana(["{1}"]), You), You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                Steps(
                    new Ir.Tap(new Ir.Reference("#1", "the creature", "creature")),
                    new Ir.RemoveFromCombat(new Ir.Reference("#1", "it", "creature"), true))),
            new Ir.Conditional(new Ir.OutcomeCondition(You, "DidNot"), new Ir.Destroy(ThisCard))));
}
