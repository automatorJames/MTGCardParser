namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Looking at what was exiled face down and playing it: "you may look at and play that card this turn", "you may look at and play those cards for as long as they remain exiled".</summary>
/// <exampledoc>Headliner Scarlett</exampledoc>
/// <examplecapture>you may look at and play that card this turn</examplecapture>
public class LookAndPlay : Glyph
{
    public override Nib[] Nibs => ["you may look at and", Prop(Play)];

    public OneOf<PlayCardWithAnyMana, PlayCard> Play { get; set; }
}
