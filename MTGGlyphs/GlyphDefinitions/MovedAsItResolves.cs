namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A spell just cast that won't go to the graveyard as it resolves: "exile it instead of putting it into a graveyard as it resolves", "exile that card with a dream counter on it instead of putting it into your graveyard as it resolves".</summary>
/// <exampledoc>Goliath Daydreamer</exampledoc>
/// <examplecapture>exile it instead of putting it into a graveyard as it resolves</examplecapture>
public class MovedAsItResolves : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => [Prop(Moving), Pattern("instead of putting it into (?:a|your|its owner's) graveyard as it resolves")];

    public DestroyTarget Moving { get; set; }
}
