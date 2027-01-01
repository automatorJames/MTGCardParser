namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Martyrdom, held as one literal: who gave the ability may activate it, and nobody else.</summary>
/// <exampledoc>Martyrdom</exampledoc>
[Fallback]
public class MartyrdomRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["only you may activate this ability"];

    public Ir.IrNode Means => new Ir.ActivationLimits([new("GiverOnly")]);
}
