namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Not being of a kind, for a time or as long as it stands: "isn't a creature until end of turn", "isn't legendary", "isn't a human".</summary>
/// <exampledoc>Weeping Angel</exampledoc>
/// <examplecapture>isn't a creature until end of turn</examplecapture>
[Dependent]
public class IsntOfKind : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => [Alt("isn't", "aren't"), Opt(Pattern("an?")), Prop(Kind), Prop(Duration)];

    public CardAspect Kind { get; set; }

    [Optional]
    public EffectDuration Duration { get; set; }
}
