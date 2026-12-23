namespace MTGGlyphs.GlyphDefinitions;

/// <summary>It having come onto the battlefield as yours: "if it entered under your control, …".</summary>
/// <exampledoc>Hallowed Respite</exampledoc>
/// <examplecapture>it entered under your control</examplecapture>
[Dependent]
public class EnteredUnderYourControl : Glyph
{
    public override Nib[] Nibs => [Prop(Permanent), "entered under your control"];

    public OneOf<It, PersonalPronoun, ThatCard> Permanent { get; set; }
}
