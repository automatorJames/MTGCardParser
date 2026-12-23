namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lifestream's Blessing, held whole with what it means.</summary>
/// <exampledoc>Lifestream's Blessing</exampledoc>
[WholeLine]
public class LifestreamsBlessingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["draw x cards, where x is the greatest power among creatures you controlled as you cast this spell. if this spell was cast from exile, you gain twice x life"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.LetVariable(
            Steps(
                new Ir.Draw(You, new Ir.Variable("X")),
                new Ir.Conditional(
                    new Ir.WasCast(ThisCard, null, new("Exile")),
                    new Ir.GainLife(You, new Ir.Product(new Ir.Variable("X"), 2)))),
            "X",
            new Ir.Special("GreatestPowerAsCast")));
}
