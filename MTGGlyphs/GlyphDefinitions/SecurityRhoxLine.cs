namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Security Rhox, held whole with what it means.</summary>
/// <exampledoc>Security Rhox</exampledoc>
[WholeLine]
public class SecurityRhoxLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may pay {r}{g} rather than pay this spell's mana cost. spend only mana produced by treasures to cast it this way"];

    // The treasure-only mana restriction is not represented.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.AlternativeCostOffer(
            new(
                new Ir.PayMana(["{r}", "{g}"]),
                "ThisSpellsManaCost",
                ManaFrom: new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Treasure])))));
}
