namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Knights of the Black Rose, held whole with what it means.</summary>
/// <exampledoc>Knights of the Black Rose</exampledoc>
[Fallback]
public class KnightsOfTheBlackRoseRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent becomes the monarch, if you were the monarch as the turn began, that player loses 2 life and you gain 2 life"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(Player(Ir.PlayerKind.AnyOpponent), "BecomesTheMonarch"),
        Steps(new Ir.LoseLife(Player(Ir.PlayerKind.ThatPlayer), 2), new Ir.GainLife(You, 2)),
        new Ir.HasDesignation(You, "MonarchAsTheTurnBegan"));
}
