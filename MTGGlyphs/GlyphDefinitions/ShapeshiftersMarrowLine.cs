namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Shapeshifter's Marrow, held whole with what it means.</summary>
/// <exampledoc>Shapeshifter's Marrow</exampledoc>
[WholeLine]
public class ShapeshiftersMarrowLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each opponent's upkeep, that player reveals the top card of their library. if it's a creature card, the player puts the card into their graveyard and this enchantment becomes a copy of that card. (if it does, it loses this ability"];

    // At each opponent's upkeep, they reveal top card of library; if creature card, put into graveyard and this becomes a copy of it.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", Player(Ir.PlayerKind.EachOpponent))),
        Steps(
            new Ir.Reveal(
                Player(Ir.PlayerKind.ThatPlayer),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.ThatPlayer))),
                    1,
                    Binding: "#1")),
            new Ir.Conditional(
                new Ir.IsKind(new Ir.Reference("#1", "it"), [CardType.Creature]),
                Steps(
                    new Ir.ChangeZone(new Ir.Reference("#1", "that card"), new("Graveyard", Player(Ir.PlayerKind.ThatPlayer))),
                    new Ir.BecomeCopy(ThisCard, new Ir.Reference("#1", "that card"), "Becomes")))));
}
