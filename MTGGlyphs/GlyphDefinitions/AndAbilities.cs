namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Abilities after what else something has: "with base power and toughness 1/1 and flying".</summary>
/// <exampledoc>Eccentric Apprentice</exampledoc>
/// <examplecapture>and flying</examplecapture>
[Dependent]
public class AndAbilities : Glyph
{
    public override Nib[] Nibs => ["and", Prop(Abilities)];

    public OneOf<ManyOf<KeywordAbility>, KeywordAbility> Abilities { get; set; }
}
