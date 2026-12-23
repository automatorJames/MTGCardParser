namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Witchbane Orb, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Witchbane Orb</exampledoc>
[Dependent]
public class WitchbaneOrbEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy all curses attached to you"];

    public Ir.IrNode Means => new Ir.Destroy(
        new Ir.ObjectSelector(
            Ir.Quantifier.All,
            new([CreatureType.Curse], With: [new Ir.Related(Ir.Relation.AttachedTo, You)]),
            Binding: "#1"));
}
