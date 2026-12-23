namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A permanent or a player being dealt at least so much damage at once: "this creature is dealt 3 or more damage", "an opponent is dealt 3 or more damage by a single source".</summary>
/// <exampledoc>Innocent Bystander</exampledoc>
/// <examplecapture>this creature is dealt 3 or more damage</examplecapture>
[Dependent]
public class IsDealtSoMuchDamage : Glyph
{
    public override Nib[] Nibs => [Prop(Dealt), Pattern("(?:is|are) dealt"), Prop(Bound), "damage", Prop(BySingleSource)];

    public OneOf<PermanentPhrase, IndefinitePermanent, WhichPlayer?, ShortName> Dealt { get; set; }
    public NumericBound Bound { get; set; }
    [RegexPattern("by a single source")]
    public bool BySingleSource { get; set; }
}
