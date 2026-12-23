namespace MTGGlyphs.GlyphDefinitions;

/// <summary>One of the things something isn't: "a kraken", "leviathan" further down the list, "enchanted".</summary>
/// <exampledoc>Summon: Leviathan</exampledoc>
/// <examplecapture>a kraken</examplecapture>
[Dependent]
public class AspectWithArticle : Glyph
{
    public override Nib[] Nibs => [Opt(Pattern("an?")), Prop(Aspect)];

    public CardAspect Aspect { get; set; }
}
