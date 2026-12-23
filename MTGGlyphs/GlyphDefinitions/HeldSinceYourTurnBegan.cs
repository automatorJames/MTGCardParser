namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Your having controlled this permanent since your most recent turn began, which "summoning sickness" asks of creatures.</summary>
/// <exampledoc>Rocket Launcher</exampledoc>
/// <examplecapture>you've controlled this artifact continuously since the beginning of your most recent turn</examplecapture>
[Dependent]
public class HeldSinceYourTurnBegan : Glyph
{
    public override Nib[] Nibs => ["you've controlled", Prop(Held), "continuously since the beginning of your most recent turn"];

    public OneOf<This, ThisCreature> Held { get; set; }
}
