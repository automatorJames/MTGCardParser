namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fasting, held whole with what it means.</summary>
/// <exampledoc>Fasting</exampledoc>
[WholeLine]
public class FastingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you would begin your draw step, you may skip that step instead. if you do, you gain 2 life"];

    // Optional step-skip replacement handled in Game.StaticallySkipped.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.PhaseEvent(new("DrawStep", "Beginning", You)),
            new Ir.Instead(new Ir.Optional(Steps(new Ir.Skip(Phase: new("DrawStep", Whose: You)), new Ir.GainLife(You, 2)), You))));
}
