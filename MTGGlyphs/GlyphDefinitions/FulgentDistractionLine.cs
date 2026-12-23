namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fulgent Distraction, held whole with what it means.</summary>
/// <exampledoc>Fulgent Distraction</exampledoc>
[WholeLine]
public class FulgentDistractionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose two target creatures. tap those creatures, then unattach all equipment from them"];

    // Both targets are tapped, and every Equipment on either comes off.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Tap(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), 2, Binding: "#1")),
            new Ir.Attach(new Ir.Reference("#1", "them", "creature"), null)));
}
