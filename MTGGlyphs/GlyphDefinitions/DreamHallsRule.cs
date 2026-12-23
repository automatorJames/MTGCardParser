namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Dream Halls, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Dream Halls</exampledoc>
[Fallback]
public class DreamHallsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["rather than pay the mana cost for a spell, its controller may discard a card that shares a color with that spell"];

    // Granted alternative cost for every player's spells (no caster named): discard a card sharing a color with the spell being cast (the cost's context is the spell).
    public Ir.IrNode Means => new Ir.AlternativeCost(
        new Ir.ActionCost(
            new Ir.Discard(You, 1, new(With: [new Ir.SharesCharacteristic("Color", new Ir.Reference(null, "ThisSpell"))]))),
        "Mana",
        Spells: new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell])));
}
