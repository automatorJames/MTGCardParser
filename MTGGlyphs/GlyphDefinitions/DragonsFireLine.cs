namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dragon's Fire, held whole with what it means.</summary>
/// <exampledoc>Dragon's Fire</exampledoc>
[WholeLine]
public class DragonsFireLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as an additional cost to cast this spell, you may reveal a dragon card from your hand or choose a dragon you control"];

    // You may behold a dragon as you cast it.
    public Ir.IrNode Means => new Ir.AdditionalCost(
        ThisCard,
        new Ir.ActionCost(
            new Ir.Optional(
                new Ir.KeywordAction(
                    [new("Behold")],
                    Objects: new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Dragon]))),
                You)));
}
