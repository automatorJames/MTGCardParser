namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Keen Duelist, held whole with what it means.</summary>
/// <exampledoc>Keen Duelist</exampledoc>
[WholeLine]
public class KeenDuelistLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, you and target opponent each reveal the top card of your library. you each lose life equal to the mana value of the card revealed by the other player. you each put the card you revealed into your hand"];

    // Each loses for the other's card.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1,
                    Binding: "#1")),
            new Ir.Reveal(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#3"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [Ir.Position.Top],
                        Zone: new("Library", new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#3"))),
                    1,
                    Binding: "#2")),
            new Ir.LoseLife(You, new Ir.CharacteristicOf(new Ir.Reference("#2", "it"), "ManaValue")),
            new Ir.LoseLife(
                new Ir.Reference("#3", "they", "opponent"),
                new Ir.CharacteristicOf(new Ir.Reference("#1", "it"), "ManaValue")),
            new Ir.ChangeZone(new Ir.Reference("#1", "it"), new("Hand", You)),
            new Ir.ChangeZone(new Ir.Reference("#2", "it"), new("Hand", new Ir.Reference("#3", "they", "opponent")))));
}
