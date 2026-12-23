namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fevered Visions, held whole with what it means.</summary>
/// <exampledoc>Fevered Visions</exampledoc>
[WholeLine]
public class FeveredVisionsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each player's end step, that player draws a card. if the player is your opponent and has four or more cards in hand, this enchantment deals 2 damage to that player"];

    // The opponent whose end step it is, with four or more cards in hand.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.EachPlayer))),
        Steps(
            new Ir.Draw(Player(Ir.PlayerKind.ThatPlayer), 1),
            new Ir.DealDamage(
                ThisCard,
                [
                    new(
                        2,
                        new Ir.PlayerSelector(
                            Ir.PlayerKind.EachOpponent,
                            Where: new Ir.And(
                                [
                                    new Ir.ItsPhase(new("Turn", Whose: new Ir.Reference(null, "who"))),
                                    new Ir.HandSize(new Ir.Reference(null, "who"), new Ir.Bound(4, Ir.Comparison.GreaterOrEqual))])))])));
}
