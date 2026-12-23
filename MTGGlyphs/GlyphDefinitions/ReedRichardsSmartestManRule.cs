namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Reed Richards, Smartest Man, held whole with what it means.</summary>
/// <exampledoc>Reed Richards, Smartest Man</exampledoc>
[Fallback]
public class ReedRichardsSmartestManRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the first time you would draw a card each turn except the first card you draw during each of your draw steps, you draw four cards instead"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(You, new Ir.Draw(You, 1), new Ir.DrawCircumstance("FirstEachTurnExceptFirstDraw")),
            new Ir.Instead(new Ir.Draw(You, 4))));
}
