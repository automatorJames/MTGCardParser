namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Defensive Formation, held whole with what it means.</summary>
/// <exampledoc>Defensive Formation</exampledoc>
[WholeLine]
public class DefensiveFormationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["rather than the attacking player, you assign the combat damage of each creature attacking you. you can divide that creature's combat damage as you choose among any of the creatures blocking it"];

    // You divide the combat damage of each blocked creature attacking you among its blockers.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.DefenderAssignsCombatDamage(You));
}
