namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Nahiri, the Lithomancer, held whole with what it means.</summary>
/// <exampledoc>Nahiri, the Lithomancer</exampledoc>
[WholeLine]
public class NahiriTheLithomancerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−10]: create a colorless equipment artifact token named stoneforged blade. it has indestructible, \"equipped creature gets +5/+5 and has double strike,\" and equip {0}"];

    // The token's equipment abilities in full.
    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -10,
        new Ir.CreateTokens(
            new Ir.TokenSpec(
                ["Artifact"],
                ["Equipment"],
                ["Colorless"],
                Name: "Stoneforged Blade",
                Keywords: [new("Indestructible")],
                Abilities: [
                    new Ir.StaticAbility(
                        new Ir.Pump(
                            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])),
                            5,
                            5,
                            [new("DoubleStrike")])),
                    new Ir.KeywordLine([new("Equip", Cost: new Ir.PayMana(["{0}"]))])]),
            1));
}
