namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Hivis of the Scale, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Hivis of the Scale</exampledoc>
[Dependent]
public class HivisOfTheScaleEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["gain control of target dragon for as long as you control hivis and hivis remains tapped"];

    public Ir.IrNode Means => new Ir.GainControl(
        You,
        new Ir.ObjectSelector(Ir.Quantifier.Target, new([CreatureType.Dragon])),
        new Ir.While(new Ir.And([new Ir.Controls(You, ThisCard), new Ir.ObjectIs(ThisCard, [TapState.Tapped], Tense: "Is")])));
}
