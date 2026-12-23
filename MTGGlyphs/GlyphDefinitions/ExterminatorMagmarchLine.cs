namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Exterminator Magmarch, held whole with what it means.</summary>
/// <exampledoc>Exterminator Magmarch</exampledoc>
[WholeLine]
public class ExterminatorMagmarchLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast an instant or sorcery spell that targets only a single nonland permanent an opponent controls, if another opponent controls one or more nonland permanents that spell could target, choose one of those permanents. copy that spell. the copy targets the chosen permanent"];

    // There is no other opponent in a two-player game.
    public Ir.IrNode Means => Nothing;
}
