namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Enduring Angel, held whole with what it means.</summary>
/// <exampledoc>Enduring Angel // Angelic Enforcer</exampledoc>
[WholeLine]
public class EnduringAngelLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if your life total would be reduced to 0 or less, instead transform this creature and your life total becomes 3. then if this creature didn't transform this way, you lose the game"];

    // Life to 0 or less: it transforms and life becomes 3.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.TransformsInsteadOfDying(ThisCard, 3));
}
