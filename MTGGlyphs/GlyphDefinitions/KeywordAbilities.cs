namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Abilities of one keyword: "equip abilities", "an equip ability".</summary>
/// <exampledoc>Ronin, Shadow Stalker</exampledoc>
/// <examplecapture>equip abilities</examplecapture>
[Dependent]
public class KeywordAbilities : Glyph
{
    public override Nib[] Nibs => [Opt(Pattern("an?")), Prop(Keyword), Alt("abilities", "ability")];

    public OneOf<Keyword?, AbilityKindWord?> Keyword { get; set; }
}
