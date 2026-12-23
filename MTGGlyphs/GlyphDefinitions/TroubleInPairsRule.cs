namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Trouble in Pairs, held whole with what it means.</summary>
/// <exampledoc>Trouble in Pairs</exampledoc>
[Fallback]
public class TroubleInPairsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent attacks you with two or more creatures, draws their second card each turn, or casts their second spell each turn, you draw a card"];

    // Count creatures attacking you, or the opponent drawing their second card or casting their second spell on any turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EitherEvent(
            [
                new Ir.PlayerEvent(Player(Ir.PlayerKind.AnyOpponent), "AttacksYouWithTwoOrMoreCreatures"),
                new Ir.PlayerEvent(Player(Ir.PlayerKind.AnyOpponent), "DrawsSecondCardEachTurn"),
                new Ir.SpellCastEvent(
                    Player(Ir.PlayerKind.AnyOpponent),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Spell], [SpellOrdinal.Second, SpellCountPeriod.EachTurn])))]),
        new Ir.Draw(You, 1));
}
