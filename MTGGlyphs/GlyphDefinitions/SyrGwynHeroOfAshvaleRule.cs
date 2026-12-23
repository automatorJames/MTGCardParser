namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Syr Gwyn, Hero of Ashvale, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Syr Gwyn, Hero of Ashvale</exampledoc>
[Fallback]
public class SyrGwynHeroOfAshvaleRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["equipment you control have equip knight {0}"];

    // Puresteel Paladin's grant, the equip ability being Steelclaw Lance's "equip Knight".
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Equipment], Controller: YouControl), Binding: "#1"),
            Keywords: [new("Equip", Cost: new Ir.PayMana(["{0}"]), Parameter: "knight")]));
}
