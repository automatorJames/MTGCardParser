namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Inspire Awe, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Inspire Awe</exampledoc>
[Fallback]
public class InspireAweRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["prevent all combat damage that would be dealt this turn except combat damage that would be dealt by enchanted creatures and enchantment creatures"];

    // The sources whose combat damage is prevented are creatures neither enchanted nor enchantment creatures, read as the damage would be dealt.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.PreventDamage(
            new Ir.Special("All"),
            "Combat",
            Source: new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Creature], [Not(AttachedBy.Enchanted), Not(CardType.Enchantment)])),
            Duration: new Ir.ThisTurn()));
}
