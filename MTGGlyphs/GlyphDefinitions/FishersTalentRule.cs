namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Fisher's Talent, held whole with what it means.</summary>
/// <exampledoc>Fisher's Talent</exampledoc>
[Fallback]
public class FishersTalentRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you would create a fish token, create a 3/3 blue shark creature token instead"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(You, new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Fish"]))),
            new Ir.Instead(
                new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Shark"], ["Blue"], 3, 3), new Ir.Special("ThatMany")))));
}
