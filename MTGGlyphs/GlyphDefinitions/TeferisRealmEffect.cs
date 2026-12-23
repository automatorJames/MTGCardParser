namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Teferi's Realm, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Teferi's Realm</exampledoc>
[Dependent]
public class TeferisRealmEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["that player chooses artifact, creature, land, or non-aura enchantment"];

    // The card type chosen by the player whose upkeep it is; a non-aura enchantment is an enchantment that isn't an aura (Choices.Matches).
    public Ir.IrNode Means => new Ir.ChooseOption(
        new Ir.Reference("#1", "that player", "player"),
        [CardType.Artifact, CardType.Creature, CardType.Land, new("NonAuraEnchantment", "CardType")]);
}
