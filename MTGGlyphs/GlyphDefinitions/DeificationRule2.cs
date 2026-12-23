namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Deification, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Deification</exampledoc>
/// <examplecapture>as long as you control a creature, if damage dealt to a planeswalker you control of the chosen type would result in all loyalty counters on it being removed, instead all but one of those counters are removed</examplecapture>
[Fallback]
public class DeificationRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as you control a creature, if damage dealt to a planeswalker you control of the chosen type would result in all loyalty counters on it being removed, instead all but one of those counters are removed"];

    // Chosen-type planeswalkers keep one loyalty through damage while you control a creature.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.KeepsOneLoyalty(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Planeswalker], Controller: YouControl, With: [new Ir.OfChosen("OfTheChosenType")]))),
        new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), 1), Connective: "AsLongAs"));
}
