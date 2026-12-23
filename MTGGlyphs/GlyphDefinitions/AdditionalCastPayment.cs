namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An extra cost paid to cast a spell a permission allows: "by sacrificing a creature in addition to paying its other costs", "by exiling three other cards from your graveyard in addition to paying its other costs".</summary>
/// <exampledoc>Maestros Ascendancy</exampledoc>
/// <examplecapture>by sacrificing a creature in addition to paying its other costs</examplecapture>
[Dependent]
public class AdditionalCastPayment : Glyph
{
    public override Nib[] Nibs => ["by", Prop(Payment), "in addition to paying", Alt("its", "their"), "other costs"];

    public OneOf<Sacrifice, DestroyTarget, PayLifeOrEnergy> Payment { get; set; }
}
