namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Monstrous Emergence, held whole with what it means.</summary>
/// <exampledoc>Monstrous Emergence</exampledoc>
[WholeLine]
public class MonstrousEmergenceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as an additional cost to cast this spell, choose a creature you control or reveal a creature card from your hand"];

    // Behold a creature, written out; the one beheld is bound for the damage.
    public Ir.IrNode Means => new Ir.AdditionalCost(
        ThisCard,
        new Ir.ActionCost(
            new Ir.KeywordAction(
                [new("Behold")],
                Objects: new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#beheld"))));
}
