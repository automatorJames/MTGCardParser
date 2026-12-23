namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tom, Bert, and William, held whole with what it means.</summary>
/// <exampledoc>Tom, Bert, and William</exampledoc>
[WholeLine]
public class TomBertAndWilliamLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when ", Nib.This, " die, if they were a creature, return them to the battlefield. they're an artifact. (they're no longer a creature"];

    // TomBertAndWilliamRule.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Dies"]),
        Steps(new Ir.ChangeZone(ThisCard, new("Battlefield")), new Ir.Animate(ThisCard, Types: ["Artifact"])),
        new Ir.ObjectIs(ThisCard, [CardType.Creature], Tense: "Was"));
}
