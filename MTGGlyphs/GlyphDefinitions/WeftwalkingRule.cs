namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Weftwalking, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Weftwalking</exampledoc>
[Fallback]
public class WeftwalkingRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the first spell each player casts during each of their turns may be cast without paying its mana cost"];

    // Any player's standing free cast, read from the caster's side: their first spell this turn, during their own turn (Game.FreeCastGrant).
    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.Optional(
            new Ir.PlayCard(
                Player(Ir.PlayerKind.AnyPlayer),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [Ir.ObjectKind.Spell],
                        [SpellOrdinal.First, SpellTurnScope.EachTurn],
                        With: [
                            new Ir.CastBy(
                                Player(Ir.PlayerKind.ThatPlayer),
                                "Cast",
                                During: new("Turn", Whose: Player(Ir.PlayerKind.ThatPlayer)))])),
                Free: true),
            Player(Ir.PlayerKind.AnyPlayer)));
}
