namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Fisher's Talent, held whole with what it means.</summary>
/// <exampledoc>Fisher's Talent</exampledoc>
[Fallback]
public class FishersTalentSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you would create a shark token, create an 8/8 blue octopus creature token instead"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(You, new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Shark"]))),
            new Ir.Instead(
                new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Octopus"], ["Blue"], 8, 8), new Ir.Special("ThatMany")))));
}
