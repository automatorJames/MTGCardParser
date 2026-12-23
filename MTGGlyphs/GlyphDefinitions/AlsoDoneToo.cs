namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Two effects joined by a plain "and", each a clause of its own: "put a +1/+1 counter on this creature for each feather vote and draw a card for each quill vote". Tried last, after everything that knows what its "and" joins; <see cref="AlsoDone"/> is the same with a comma.</summary>
/// <exampledoc>Messenger Jays</exampledoc>
/// <examplecapture>put a +1/+1 counter on this creature for each feather vote and draw a card for each quill vote</examplecapture>
[TokenizationOrder(-101)]
public class AlsoDoneToo : Glyph
{
    public override Nib[] Nibs => [Prop(First), "and", Prop(Second)];

    public DynamicGlyph First { get; set; }
    public DynamicGlyph Second { get; set; }
}
