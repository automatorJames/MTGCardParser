namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What is left out of all permanents: (destroy all creatures) "except for" this one, (destroy all permanents) "except for artifacts and lands".</summary>
/// <exampledoc>Scourglass</exampledoc>
/// <examplecapture>except for artifacts and lands</examplecapture>
[Dependent]
public class ExceptForKinds : Glyph
{
    public override Nib[] Nibs => [Alt("except for", "except"), Prop(Spared)];

    [InPassing]
    public OneOf<This, ThisCreature, ShortNameObject, ManyOf<PluralKind>, PluralKind, Permanents, AffectedThisWay, ThatCard> Spared { get; set; }
}
