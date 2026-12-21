namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A permission that holds only in turns you attacked with something: "during any turn you attacked with this creature, you may play that card", "during any turn you attacked with a token, you may play that card", "during any turn you attacked with three or more creatures, you may play that card".</summary>
/// <exampledoc>Goblin Researcher</exampledoc>
/// <examplecapture>during any turn you attacked with this creature, you may play that card</examplecapture>
public class DuringAnyTurnYouAttackedWith : Glyph
{
    public override Nib[] Nibs => ["during any turn you attacked with", Prop(What), ",", Prop(Subject), Prop(Predicate)];

    public OneOf<ThisObject, PermanentsThreshold, IndefinitePermanent> What { get; set; }
    [Optional]
    public Subject Subject { get; set; }
    [TypeFilter(typeof(IPredicate))]
    public DynamicGlyph Predicate { get; set; }
}
