namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Commander's Plate, held whole with what it means.</summary>
/// <exampledoc>Commander's Plate</exampledoc>
[Fallback]
public class CommandersPlateRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["equipped creature gets +3/+3 and has protection from each color that's not in your commander's color identity"];

    // Without a commander: read as "equipped creature gets +3/+3.".
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped]), Binding: "#1"),
            3,
            3));
}
