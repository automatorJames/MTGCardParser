namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Nethergoyf, held whole with what it means.</summary>
/// <exampledoc>Nethergoyf</exampledoc>
[Fallback]
public class NethergoyfRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["escape—{2}{b}, exile any number of other cards from your graveyard with four or more card types among them"];

    public Ir.IrNode Means => new Ir.KeywordLine(
        [
            new(
                "Escape",
                Cost: new Ir.CompoundCost(
                    [
                        new Ir.PayMana(["{2}", "{b}"]),
                        new Ir.ActionCost(new Ir.ExileFromGraveyardTotaling(4, Measure: "CardTypes"))]))]);
}
