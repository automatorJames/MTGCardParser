namespace MTGGlyphs.GlyphDefinitions;

/// <summary>One kind of card a player may play or cast, with its verb unless it shares the one before: "play lands", "cast spells", "cast creature spells", "(cast artifact spells and) colorless spells".</summary>
/// <exampledoc>Future Sight</exampledoc>
/// <examplecapture>play lands</examplecapture>
[Dependent]
[YieldsTo(typeof(BlockedObject))]
public class PlayPermission : Glyph
{
    public override Nib[] Nibs => [Prop(Verb), Prop(What)];

    [Optional]
    public PlayVerb? Verb { get; set; }
    public OneOf<ThisCreature, ThatCard, PlayableCards, PluralKind, PlayableLands> What { get; set; }
}

/// <summary>Lands restricted by a qualifier in a play permission.</summary>
/// <exampledoc>Isu the Abominable</exampledoc>
/// <examplecapture>snow lands</examplecapture>
[Dependent]
public class PlayableLands : Glyph
{
    public override Nib[] Nibs => [Prop(Qualifier), "lands"];

    public TargetQualifier Qualifier { get; set; }
}
