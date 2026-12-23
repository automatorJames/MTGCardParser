namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Unless one of two things is so, a card shown or a permanent held: "unless you revealed a dragon card this way or you control a dragon".</summary>
/// <exampledoc>Temple of the Dragon Queen</exampledoc>
/// <examplecapture>unless you revealed a dragon card this way or you control a dragon</examplecapture>
[Dependent]
public class UnlessRevealedOrControl : Glyph
{
    public override Nib[] Nibs => ["unless you revealed", Pattern("an?"), Prop(Revealed), "card this way or you control", Pattern("an?"), Prop(Controlled)];

    public PermanentKind Revealed { get; set; }
    public PermanentKind Controlled { get; set; }
}
