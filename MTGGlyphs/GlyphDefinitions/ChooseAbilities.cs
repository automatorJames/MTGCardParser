namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Choosing keyword abilities from a named list: "choose two abilities from among first strike, vigilance, and lifelink".</summary>
/// <exampledoc>Greymond, Avacyn's Stalwart</exampledoc>
/// <examplecapture>choose two abilities from among first strike, vigilance, and lifelink</examplecapture>
public class ChooseAbilities : Glyph, IPredicate
{
    public override Nib[] Nibs => ["choose", Prop(Count), Alt("abilities", "ability"), "from among", Prop(Abilities)];

    public Quantity Count { get; set; }
    public ManyOf<Keyword> Abilities { get; set; }
}
