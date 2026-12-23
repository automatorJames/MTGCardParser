namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Zenos yae Galvus, held whole with what it means.</summary>
/// <exampledoc>Zenos yae Galvus // Shinryu, Transcendent Rival</exampledoc>
[WholeLine]
public class ZenosYaeGalvusLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when the chosen creature leaves the battlefield, transform zenos yae galvus"];

    // The reference is bound to the creature the enters trigger chose (#1), so the trigger watches that creature (Game.NoteLinked, Triggers.Subject).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(new Ir.Reference("#1", "the chosen creature", "creature"), ["LeavesTheBattlefield"]),
        new Ir.Transform(ThisCard));
}
