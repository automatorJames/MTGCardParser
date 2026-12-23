namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card nobody chooses, from somewhere: "a card at random from your graveyard", "a card at random exiled with this enchantment", "a card at random in your graveyard".</summary>
/// <exampledoc>Omenpath Journey</exampledoc>
/// <examplecapture>a card at random exiled with this enchantment</examplecapture>
[Dependent]
[Referent]
[Singular]
public class CardAtRandom : Glyph
{
    public override Nib[] Nibs => ["a card at random", Prop(That), Prop(Place)];

    [RegexPattern("that was")]
    public bool That { get; set; }

    public OneOf<InPlayersZone, ExiledWithSource> Place { get; set; }
}
