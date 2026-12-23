namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An amount said without counting: "the damage dealt", "that damage", "the chosen number".</summary>
public enum KnownAmount
{
    [RegexPattern(@"the (?:amount of )?damage dealt")]
    DamageDealt,

    [RegexPattern(@"that damage", @"the damage")]
    ThatDamage,

    [RegexPattern(@"the (?:last )?chosen number")]
    ChosenNumber,

    [RegexPattern(@"the amount of \{e\} you have")]
    EnergyYouHave,

    [RegexPattern(@"the amount of unspent mana you have")]
    UnspentMana
}
