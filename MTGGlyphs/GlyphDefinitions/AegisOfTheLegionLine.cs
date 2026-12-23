namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Aegis of the Legion, held whole with what it means.</summary>
/// <exampledoc>Aegis of the Legion</exampledoc>
[WholeLine]
public class AegisOfTheLegionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever equipped creature mentors a creature, put a shield counter on that creature. (if that creature would be dealt damage or destroyed, remove a shield counter from it instead"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])),
            ["Mentors"]),
        new Ir.PutCounters(new Ir.Reference(null, "that creature"), new("shield", 1)));
}
