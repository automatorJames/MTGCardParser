namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Svella, Ice Shaper, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Svella, Ice Shaper</exampledoc>
[Dependent]
public class SvellaIceShaperEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["create a colorless snow artifact token named icy manalith with \"{t}: add one mana of any color"];

    // The snow supertype has no TokenSpec slot.
    public Ir.IrNode Means => new Ir.CreateTokens(
        new Ir.TokenSpec(
            ["Artifact"],
            Colors: ["Colorless"],
            Name: "icy manalith",
            Abilities: [new Ir.ActivatedAbility([new Ir.TapSelf()], new Ir.AddMana([new Ir.ManaChoice(1, "AnyColor")]))]),
        1);
}
