namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Ice Cauldron, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ice Cauldron</exampledoc>
[Dependent]
public class IceCauldronEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["add this artifact's last noted type and amount of mana"];

    // {T}, remove a charge counter: add the noted mana, spendable only to cast the card it last exiled.
    public Ir.IrNode Means => new Ir.AddNotedMana();
}
