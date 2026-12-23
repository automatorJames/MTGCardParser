namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of North Star, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>North Star</exampledoc>
[Dependent]
public class NorthStarEffect2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for one spell this turn, you may spend mana as though it were mana of any type to pay that spell's mana cost"];

    // For one spell this turn, you may spend mana as though it were mana of any type to cast it.
    public Ir.IrNode Means => new Ir.Lasting(
        new Ir.SpendManaAsThough(
            You,
            AsThough: "Type",
            For: [new("Cast", new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Spell], [SpellOrdinal.Next]), 1))]),
        new Ir.ThisTurn());
}
