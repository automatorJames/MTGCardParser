namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"{b} or one mana of the chosen color": a fixed mana or one of a color chosen as the permanent entered (the Gates and the Thriving lands), either one as the player chooses.</summary>
/// <exampledoc>Black Dragon Gate</exampledoc>
/// <examplecapture>{b} or one mana of the chosen color</examplecapture>
[Dependent]
public class ManaOrChosenColor : Glyph
{
    public override Nib[] Nibs => [Prop(Mana), "or", Prop(Chosen)];

    public ManaCost Mana { get; set; }
    public ManaOfAnyColor Chosen { get; set; }
}
