namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Obscura Ascendancy, held whole with what it means.</summary>
/// <exampledoc>Obscura Ascendancy</exampledoc>
[WholeLine]
public class ObscuraAscendancyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a spell, if its mana value is equal to 1 plus the number of soul counters on this enchantment, put a soul counter on this enchantment, then create a 2/2 white spirit creature token with flying"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell]), Binding: "#1")),
        Steps(
            new Ir.PutCounters(ThisCard, new("soul", 1)),
            new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Spirit"], ["White"], 2, 2, Keywords: [new("Flying")]), 1)),
        new Ir.CompareCount(
            new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "ManaValue"),
            Ir.Comparison.Equal,
            new Ir.Adjusted(
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Counter],
                            [new("soul", Vocabulary: "CounterKind")],
                            With: [new Ir.Related(Ir.Relation.On, ThisCard)]))),
                Adjustment: 1)));
}
