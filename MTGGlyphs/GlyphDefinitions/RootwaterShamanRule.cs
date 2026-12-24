namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Rootwater Shaman, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Rootwater Shaman</exampledoc>
[Fallback]
public class RootwaterShamanRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may cast aura spells with enchant creature as though they had flash"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CastAsThoughFlash(new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], [CreatureType.Aura], With: [new Ir.HasKeywords(["Enchant creature"])]))));
}
