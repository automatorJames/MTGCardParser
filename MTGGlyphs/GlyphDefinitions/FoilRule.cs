namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Foil, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Foil</exampledoc>
[Fallback]
public class FoilRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may discard an island card and another card rather than pay this spell's mana cost"];

    public Ir.IrNode Means => new Ir.AlternativeCost(
        new Ir.CompoundCost(
            [
                new Ir.ActionCost(new Ir.Discard(You, 1, new(Qualifiers: [CreatureType.Island]))),
                new Ir.ActionCost(new Ir.Discard(You, 1))]),
        "ThisSpellsManaCost");
}
