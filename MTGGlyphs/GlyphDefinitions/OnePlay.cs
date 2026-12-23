namespace MTGGlyphs.GlyphDefinitions;

/// <summary>One card a player may play or cast, with its verb: "play a land", "play a historic land", "cast a permanent spell with mana value 3 or less".</summary>
/// <exampledoc>Kagha, Shadow Archdruid</exampledoc>
/// <examplecapture>play a land</examplecapture>
[Dependent]
public class OnePlay : Glyph
{
    public override Nib[] Nibs => [Prop(Verb), Prop(What)];

    public PlayVerb Verb { get; set; }

    public OneOf<IndefiniteSpell, IndefinitePermanent> What { get; set; }
}
