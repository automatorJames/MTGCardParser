namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Karlov Watchdog, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Karlov Watchdog</exampledoc>
[Fallback]
public class KarlovWatchdogRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["permanents your opponents control can't be turned face up during your turn"];

    // Asked where a permanent would be turned face up, by its controller or by an effect.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CantBeTurnedFaceUp(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Permanent], Controller: new(Player(Ir.PlayerKind.YourOpponents))))),
        new Ir.ItsPhase(new("Turn", Whose: You)));
}
