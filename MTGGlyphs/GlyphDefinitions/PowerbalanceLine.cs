namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Powerbalance, held whole with what it means.</summary>
/// <exampledoc>Powerbalance</exampledoc>
[WholeLine]
public class PowerbalanceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent casts a spell, you may reveal the top card of your library. if you do, you may cast that card without paying its mana cost if the two spells have the same mana value"];

    // Cast from the library as it resolves.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            Player(Ir.PlayerKind.AnyOpponent),
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell]), Binding: "#1")),
        Steps(
            new Ir.Optional(
                new Ir.Reveal(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        1,
                        Binding: "#2")),
                You),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.OutcomeCondition(You, "Did"),
                        new Ir.CompareCount(
                            new Ir.CharacteristicOf(new Ir.Reference("#2", "it"), "ManaValue"),
                            Ir.Comparison.Equal,
                            new Ir.CharacteristicOf(new Ir.Reference("#1", "it"), "ManaValue"))]),
                new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#2", "that card"), Free: true), You))));
}
