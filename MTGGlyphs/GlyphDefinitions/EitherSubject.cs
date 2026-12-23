namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Two permanents of which either will do, each said in full: "this creature or a dragon you control", "enchanted creature or another modified creature you control", "an attacking creature you control or a blocking creature an opponent controls".</summary>
/// <exampledoc>Dragon-Kami's Egg</exampledoc>
/// <examplecapture>this creature or a dragon you control</examplecapture>
[Dependent]
public class EitherSubject : Glyph
{
    public override Nib[] Nibs => [Prop(First), "or", Prop(Second)];

    public OneOf<ThisCreature, This, EnchantedPermanent, IndefinitePermanent> First { get; set; }

    public OneOf<SpellOf, IndefinitePermanent> Second { get; set; }
}
