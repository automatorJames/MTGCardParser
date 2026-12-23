namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A characteristic of what the step before handled: "the mana value of the discarded card".</summary>
/// <exampledoc>Argentum Masticore</exampledoc>
/// <examplecapture>the mana value of the discarded card</examplecapture>
[Dependent]
[YieldsTo(typeof(Amount))]
public class OfHandled : Glyph
{
    public override Nib[] Nibs => ["the", Prop(Characteristic), "of", Prop(Object)];

    public Characteristic Characteristic { get; set; }

    public HandledObject Object { get; set; }
}
