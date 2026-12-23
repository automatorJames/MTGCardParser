namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Archon of Coronation, held whole with what it means.</summary>
/// <exampledoc>Archon of Coronation</exampledoc>
[WholeLine]
public class ArchonOfCoronationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as you're the monarch, damage doesn't cause you to lose life. (when a creature deals combat damage to you, its controller still becomes the monarch"];

    // Damage is dealt, without the loss of life.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.PlayerCant(You, "LoseLifeToDamage"), new Ir.HasDesignation(You, "Monarch"));
}
