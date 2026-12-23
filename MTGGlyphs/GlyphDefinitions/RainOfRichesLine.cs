namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rain of Riches, held whole with what it means.</summary>
/// <exampledoc>Rain of Riches</exampledoc>
[WholeLine]
public class RainOfRichesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the first spell you cast each turn that mana from a treasure was spent to cast has cascade. (when you cast the spell, exile cards from the top of your library until you exile a nonland card that costs less. you may cast it without paying its mana cost. put the exiled cards on the bottom in a random order"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Spell],
                    [SpellOrdinal.First, SpellCountPeriod.EachTurn, new("ManaFromTreasure", Vocabulary: "SpellStatus")],
                    With: [new Ir.CastBy(You, "Cast")])),
            Keywords: [new("Cascade")]));
}
