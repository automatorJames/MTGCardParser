namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Estrid, the Masked, held whole with what it means.</summary>
/// <exampledoc>Estrid, the Masked</exampledoc>
[WholeLine]
public class EstridTheMaskedLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−1]: create a white aura enchantment token named mask attached to another target permanent. the token has enchant permanent and umbra armor"];

    // As Preston Garvey's settlement.
    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -1,
        new Ir.CreateTokens(
            new Ir.TokenSpec(
                ["Enchantment"],
                ["Aura"],
                ["White"],
                Name: "Mask",
                Keywords: [new("TotemArmor")],
                Abilities: [new Ir.EnchantAbility(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent])))],
                AttachedTo: new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Permanent]), Other: true, Binding: "#1")),
            1));
}
