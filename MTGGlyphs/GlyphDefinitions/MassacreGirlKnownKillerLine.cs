namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Massacre Girl, Known Killer, held whole with what it means.</summary>
/// <exampledoc>Massacre Girl, Known Killer</exampledoc>
[WholeLine]
public class MassacreGirlKnownKillerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature an opponent controls dies, if its toughness was less than 1, draw a card"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                Binding: "#1"),
            ["Dies"]),
        new Ir.Draw(You, 1),
        new Ir.CompareCount(new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "Toughness"), Ir.Comparison.Less, 1));
}
