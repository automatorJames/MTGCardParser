namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wild-Magic Sorcerer, held whole with what it means.</summary>
/// <exampledoc>Wild-Magic Sorcerer</exampledoc>
[WholeLine]
public class WildMagicSorcererLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the first spell you cast from exile each turn has cascade. (when you cast your first spell from exile, exile cards from the top of your library until you exile a nonland card that costs less. you may cast it without paying its mana cost. put the exiled cards on the bottom in a random order"];

    // As Maelstrom Nexus, of the spells cast from exile.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Spell],
                    [SpellOrdinal.First, SpellCountPeriod.EachTurn],
                    With: [new Ir.CastBy(You, "Cast"), new Ir.CastFrom(new("Exile"))])),
            Keywords: [new("Cascade")]));
}
