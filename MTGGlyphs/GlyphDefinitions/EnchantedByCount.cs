namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A number of Auras on a permanent, as a condition: "this creature is enchanted by exactly one aura", "… by exactly two auras", "… by three or more auras".</summary>
/// <exampledoc>Timber Paladin</exampledoc>
/// <examplecapture>this creature is enchanted by exactly two auras</examplecapture>
[Dependent]
public class EnchantedByCount : Glyph
{
    public override Nib[] Nibs => [Prop(Holder), "is enchanted by", Prop(Exactly), Prop(Count), Plural("aura")];

    public PermanentPhrase Holder { get; set; }
    [Optional]
    [RegexPattern("exactly")]
    public bool? Exactly { get; set; }
    public OneOf<AtLeastCount, Quantity?> Count { get; set; }
}
