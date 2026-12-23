namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Opal Titan, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Opal Titan</exampledoc>
[Fallback]
public class OpalTitanRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when an opponent casts a creature spell, if this permanent is an enchantment, it becomes a 4/4 giant creature with protection from each of that spell's colors"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            Player(Ir.PlayerKind.AnyOpponent),
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [CardType.Creature]))),
        new Ir.Animate(
            ThisCard,
            4,
            4,
            Subtypes: ["Giant"],
            Types: ["Creature"],
            Keywords: [new("Protection", Parameter: "each of that spell's colors")]),
        new Ir.IsKind(ThisCard, [CardType.Enchantment]));
}
