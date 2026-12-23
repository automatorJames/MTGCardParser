namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Either of two things an effect may have acted on: "a permanent you controlled or a token", "an instant card or a card with flash".</summary>
/// <exampledoc>Break the Spell</exampledoc>
/// <examplecapture>a permanent you controlled or a token</examplecapture>
[Dependent]
public class EitherThing : Glyph
{
    public override Nib[] Nibs => [Prop(First), "or", Prop(Second)];

    public OneOf<OnceControlled, IndefinitePermanent, IndefiniteCard> First { get; set; }

    public OneOf<IndefinitePermanent, NarrowedCard> Second { get; set; }
}
