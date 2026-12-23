namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Abilities with a cost, an amount or a quality of their own, alone or among others: "with ward {3}", "with flying and protection from red".</summary>
/// <exampledoc>Hall of Storm Giants</exampledoc>
/// <examplecapture>with ward {3}</examplecapture>
[Dependent]
public class WithAbilities : Glyph
{
    public override Nib[] Nibs => ["with", Prop(Abilities)];

    public OneOf<ManyOf<KeywordAbility>, KeywordAbility> Abilities { get; set; }
}
