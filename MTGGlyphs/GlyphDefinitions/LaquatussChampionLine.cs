namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Laquatus's Champion, held whole with what it means.</summary>
/// <exampledoc>Laquatus's Champion</exampledoc>
[WholeLine]
public class LaquatussChampionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature leaves the battlefield, that player gains 6 life"];

    // Linked abilities (rule 607): "that player" is the player the enters ability targeted (its binding #2), noted on the permanent as that ability went on the stack, not this creature's controller.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["LeavesTheBattlefield"]),
        new Ir.GainLife(new Ir.Reference("#2", "that player", "player"), 6));
}
