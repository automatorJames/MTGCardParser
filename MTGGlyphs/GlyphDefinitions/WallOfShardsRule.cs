namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Wall of Shards, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Wall of Shards</exampledoc>
[Fallback]
public class WallOfShardsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["cumulative upkeep—an opponent gains 1 life"];

    public Ir.IrNode Means => new Ir.KeywordLine([new("CumulativeUpkeep", Cost: new Ir.ActionCost(new Ir.GainLife(Player(Ir.PlayerKind.AnyOpponent), 1)))]);
}
