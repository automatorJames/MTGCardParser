namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Glissa Sunseeker, held whole with what it means.</summary>
/// <exampledoc>Glissa Sunseeker</exampledoc>
[WholeLine]
public class GlissaSunseekerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: destroy target artifact if its mana value is equal to the amount of unspent mana you have"];

    // Agadeem Occultist's form: the target's mana value against the mana in its controller's pool.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        new Ir.Conditional(
            new Ir.CompareCount(
                new Ir.CharacteristicOf(new Ir.Reference(null, "its"), "ManaValue"),
                Ir.Comparison.Equal,
                new Ir.UnspentMana(You)),
            new Ir.Destroy(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Artifact]), Binding: "#1"))));
}
