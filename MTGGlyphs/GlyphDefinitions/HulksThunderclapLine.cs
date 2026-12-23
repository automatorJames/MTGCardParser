namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Hulk's Thunderclap, held whole with what it means.</summary>
/// <exampledoc>Hulk's Thunderclap</exampledoc>
[WholeLine]
public class HulksThunderclapLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as an additional cost to cast this spell, you may behold a gamma creature. (you may choose a gamma creature you control or reveal a gamma creature card from your hand"];

    public Ir.IrNode Means => new Ir.AdditionalCost(
        ThisCard,
        new Ir.ActionCost(
            new Ir.Optional(
                new Ir.KeywordAction(
                    [new("Behold")],
                    Objects: new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Gamma]))),
                You)));
}
