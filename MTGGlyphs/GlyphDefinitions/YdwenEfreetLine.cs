namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ydwen Efreet, held whole with what it means.</summary>
/// <exampledoc>Ydwen Efreet</exampledoc>
[WholeLine]
public class YdwenEfreetLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature blocks, flip a coin. if you lose the flip, remove this creature from combat and it can't block this turn. creatures it was blocking that had become blocked by only this creature this combat become unblocked"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Blocks"]),
        Steps(
            new Ir.FlipCoin(You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "LostFlip"),
                Steps(
                    new Ir.RemoveFromCombat(ThisCard, Unblock: true),
                    new Ir.CombatRestriction(ThisCard, ["Block"], Duration: new Ir.ThisTurn())))));
}
