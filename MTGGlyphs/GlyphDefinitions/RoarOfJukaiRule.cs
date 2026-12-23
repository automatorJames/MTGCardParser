namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Roar of Jukai, held whole with what it means.</summary>
/// <exampledoc>Roar of Jukai</exampledoc>
[Fallback]
public class RoarOfJukaiRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["splice onto arcane—an opponent gains 5 life"];

    // Splice with an opponent gaining 5 life as its cost.
    public Ir.IrNode Means => new Ir.KeywordLine([new("Splice", Cost: new Ir.ActionCost(new Ir.GainLife(Player(Ir.PlayerKind.EachOpponent), 5)))]);
}
