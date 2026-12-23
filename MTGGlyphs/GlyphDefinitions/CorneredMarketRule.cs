namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Cornered Market, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Cornered Market</exampledoc>
[Fallback]
public class CorneredMarketRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["players can't play nonbasic lands with the same name as a nontoken permanent"];

    // Players can't play nonbasic lands with the same name as a nontoken permanent: the spell rule's shape with Verb Play (Game.Forbidden reads the name with a context of its own).
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CantPlay(
            Player(Ir.PlayerKind.Players),
            "Play",
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [CardType.Land],
                    [Not(Supertype.Basic)],
                    With: [
                        new Ir.SharesCharacteristic(
                            "Name",
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent], [Not(TokenWord.Token)])))]))));
}
