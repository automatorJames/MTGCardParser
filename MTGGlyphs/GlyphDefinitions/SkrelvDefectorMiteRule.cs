namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Skrelv, Defector Mite, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Skrelv, Defector Mite</exampledoc>
[Fallback]
public class SkrelvDefectorMiteRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["it can't be blocked by creatures of that color this turn"];

    // "Creatures of that color": the color chosen as the ability resolved.
    public Ir.IrNode Means => new Ir.CombatRestriction(
        new Ir.Reference("#1", "it", "creature"),
        ["BeBlocked"],
        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], With: [new Ir.OfChosen("OfTheChosenColor")])),
        Duration: new Ir.ThisTurn());
}
