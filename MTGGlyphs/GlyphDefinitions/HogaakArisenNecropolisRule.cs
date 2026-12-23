namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Hogaak, Arisen Necropolis, held whole with what it means.</summary>
/// <exampledoc>Hogaak, Arisen Necropolis</exampledoc>
[Fallback]
public class HogaakArisenNecropolisRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you can't spend mana to cast this spell"];

    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.NoManaToCast());
}
