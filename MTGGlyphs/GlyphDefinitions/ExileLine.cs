namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Exile, held whole with what it means.</summary>
/// <exampledoc>Exile</exampledoc>
[WholeLine]
public class ExileLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " target nonwhite attacking creature. you gain life equal to its toughness"];

    // (the card's name stands for the verb)
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], [Not(ManaColor.White), CombatState.Attacking]),
                    Binding: "#1")),
            new Ir.GainLife(You, new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "Toughness"))));
}
