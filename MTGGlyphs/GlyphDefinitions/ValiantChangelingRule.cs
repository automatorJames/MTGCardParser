namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Valiant Changeling, held whole with what it means.</summary>
/// <exampledoc>Valiant Changeling</exampledoc>
[Fallback]
public class ValiantChangelingRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this effect can't reduce the amount of mana this spell costs by more than {5}"];

    // The cap of {5} is the whole generic part of its {5}{W}{W} cost, which a reduction can't go past anyway, so the second sentence changes nothing.
    public Ir.IrNode Means => Nothing;
}
