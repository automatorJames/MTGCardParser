namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Cards of one kind, of another, or one of each: "an aura card and/or an equipment card".</summary>
/// <exampledoc>Axgard Armory</exampledoc>
/// <examplecapture>an aura card and/or an equipment card</examplecapture>
[Dependent]
public class EitherWanted : Glyph
{
    public override Nib[] Nibs => [Prop(First), "and/or", Prop(Second)];

    public WantedCards First { get; set; }

    public WantedCards Second { get; set; }
}
