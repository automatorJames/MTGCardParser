namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Parker Luck, held whole with what it means.</summary>
/// <exampledoc>Parker Luck</exampledoc>
[WholeLine]
public class ParkerLuckLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, two target players each reveal the top card of their library. they each lose life equal to the mana value of the card revealed by the other player. then they each put the card they revealed into their hand"];

    // At your end step, two target players reveal top card of library, each loses life equal to the other's card's mana value, then puts their revealed card into hand.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        Steps(
            new Ir.Reveal(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#p1"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", new Ir.Reference("#p1", "that player"))),
                    1,
                    Binding: "#c1")),
            new Ir.Reveal(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#p2"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", new Ir.Reference("#p2", "that player"))),
                    1,
                    Binding: "#c2")),
            new Ir.LoseLife(
                new Ir.Reference("#p1", "that player"),
                new Ir.CharacteristicOf(new Ir.Reference("#c2", "that card"), "ManaValue")),
            new Ir.LoseLife(
                new Ir.Reference("#p2", "that player"),
                new Ir.CharacteristicOf(new Ir.Reference("#c1", "that card"), "ManaValue")),
            new Ir.ChangeZone(new Ir.Reference("#c1", "that card"), new("Hand", new Ir.Reference("#p1", "that player"))),
            new Ir.ChangeZone(new Ir.Reference("#c2", "that card"), new("Hand", new Ir.Reference("#p2", "that player")))));
}
