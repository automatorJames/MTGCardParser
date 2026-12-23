namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Quarum Trench Gnomes, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Quarum Trench Gnomes</exampledoc>
[Dependent]
public class QuarumTrenchGnomesEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if target plains is tapped for mana, it produces colorless mana instead of white mana"];

    // Held on the target plains for as long as it stays (indefinitely): white mana it makes as it's tapped becomes colorless.
    public Ir.IrNode Means => new Ir.GrantAbility(
        new Ir.ObjectSelector(Ir.Quantifier.Target, new([LandType.Plains]), Binding: "#1"),
        new Ir.StaticAbility(new Ir.ManaProductionChange(ThisCard, Instead: "Colorless", Of: "{w}")));
}
