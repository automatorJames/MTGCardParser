namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Timesifter, held whole with what it means.</summary>
/// <exampledoc>Timesifter</exampledoc>
[WholeLine]
public class TimesifterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each upkeep, each player exiles the top card of their library. the player who exiled the card with the greatest mana value takes an extra turn after this one. if two or more players' cards are tied for greatest, the tied players repeat this process until the tie is broken"];

    // Top cards exiled each upkeep; the bigger takes an extra turn, a tie goes again.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", Player(Ir.PlayerKind.EachPlayer))),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1,
                    Binding: "#mine")),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.AnyOpponent))),
                    1,
                    Binding: "#theirs")),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.CharacteristicOf(new Ir.Reference("#mine", "the card"), "ManaValue"),
                    Ir.Comparison.Greater,
                    new Ir.CharacteristicOf(new Ir.Reference("#theirs", "the card"), "ManaValue")),
                new Ir.ExtraTurn(You, true)),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.CharacteristicOf(new Ir.Reference("#mine", "the card"), "ManaValue"),
                    Ir.Comparison.Less,
                    new Ir.CharacteristicOf(new Ir.Reference("#theirs", "the card"), "ManaValue")),
                new Ir.ExtraTurn(Player(Ir.PlayerKind.AnyOpponent), true)),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.CharacteristicOf(new Ir.Reference("#mine", "the card"), "ManaValue"),
                    Ir.Comparison.Equal,
                    new Ir.CharacteristicOf(new Ir.Reference("#theirs", "the card"), "ManaValue")),
                new Ir.Repeat())));
}
