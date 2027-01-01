namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Soul Snare, held whole with what it means.</summary>
/// <exampledoc>Soul Snare</exampledoc>
[Fallback]
public class SoulSnareRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{w}, sacrifice this enchantment: exile target creature that's attacking you or a planeswalker you control"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{w}"]), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
        new Ir.Exile(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [CardType.Creature],
                    With: [
                        new Ir.InCombatWith(
                            new Ir.Union([You, new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Planeswalker], Controller: YouControl))], Ir.Connective.Or),
                            "Attacking")]),
                Binding: "#2")));
}
