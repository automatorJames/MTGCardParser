namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Creatures blocking this one, by number: "at least one creature is blocking this creature".</summary>
/// <exampledoc>Grizzled Wolverine</exampledoc>
/// <examplecapture>at least one creature is blocking this creature</examplecapture>
[Dependent]
public class IsBlockingThis : Glyph
{
    public override Nib[] Nibs => [Prop(Count), Plural("creature"), Pattern("is|are"), "blocking", Prop(Blocked)];

    public OneOf<AtLeastQuantity, AtLeastCount> Count { get; set; }

    public OneOf<This, ThisCreature> Blocked { get; set; }
}
