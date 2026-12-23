namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What a spell gets for having this mana spent on it: "if that mana is spent on a creature spell, it gains haste", "if any of that mana is spent on …".</summary>
/// <exampledoc>Hall of the Bandit Lord</exampledoc>
/// <examplecapture>if that mana is spent on a creature spell, it gains haste</examplecapture>
public class ManaSpentOn : Glyph
{
    public override Nib[] Nibs => ["if", Prop(Any), Alt("that mana", "this mana"), Alt("is spent on", "is spent to cast"), Prop(Spell), ",", Prop(Effect)];

    [RegexPattern("any of")]
    public bool Any { get; set; }
    public IndefiniteSpell Spell { get; set; }
    public DynamicGlyph Effect { get; set; }
}
