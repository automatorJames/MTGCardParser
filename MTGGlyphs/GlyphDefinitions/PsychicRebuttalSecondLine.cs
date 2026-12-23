namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Psychic Rebuttal, held whole with what it means.</summary>
/// <exampledoc>Psychic Rebuttal</exampledoc>
[WholeLine]
public class PsychicRebuttalSecondLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["spell mastery — if there are two or more instant and/or sorcery cards in your graveyard, you may copy the spell countered this way. you may choose new targets for the copy"];

    // Folded into the line above: the copy is made there, before the counter.
    public Ir.IrNode Means => Nothing;
}
