namespace MTGEngine.Core;

/// <summary>The keywords whose rules the engine carries out, so the interpret report counts a keyword line executable only when it is.</summary>
public static class Keywords
{
    public static readonly ImmutableHashSet<string> Supported =
    [
        // Combat and evasion, read by the combat rules and damage.
        "Flying", "Reach", "Trample", "Vigilance", "Haste", "FirstStrike", "DoubleStrike", "Deathtouch", "Lifelink", "Menace", "Defender",
        "Indestructible", "Hexproof", "Shroud", "Infect", "Fear", "Intimidate", "Shadow", "Horsemanship", "Skulk", "Banding", "Landwalk",
        // Casting.
        "Flash", "Paradigm", "Compleated", "Kicker", "Multikicker", "Bargain", "Epic", "Exploit", "Ascend", "Storied", "Haunt", "Soulbond", "Mutate", "Emerge", "Conspire", "Replicate", "Harmonize", "Prowl", "WebSlinging", "Support", "Amass", "ReadAhead", "Cipher", "Teamwork", "Empower", "Ripple", "Renown", "Impending", "Venture", "Convoke", "Flashback", "Buyback", "Affinity", "Rebound", "Madness", "Suspend", "Foretell",
        "Cleave", "Evoke", "Dash", "Plot", "Entwine", "Storm", "Delve", "Improvise", "Spree", "Tiered", "Offspring", "Warp", "Awaken", "Bestow", "Overload", "Escape", "Retrace", "SplitSecond", "Casualty", "Cascade", "Dredge", "Sneak", "Surge", "Spectacle", "Mayhem", "Escalate", "Gift", "Blitz", "JumpStart", "Prototype", "Splice", "Miracle",
        // Expanded into abilities (see KeywordAbilities).
        "Equip", "Cycling", "Typecycling", "Unearth", "Craft", "Champion", "Hideaway", "Reconfigure", "BattleCry", "ForMirrodin", "Mobilize", "Enlist", "Afterlife", "Provoke", "Increment", "Training", "Amplify", "Recover", "Devour", "Tribute", "LevelUp", "Crew", "Prowess", "Exalted", "Flanking", "Bushido", "Bloodthirst", "Ward", "Echo", "CumulativeUpkeep", "Vanishing", "Fading", "Soulshift", "Fabricate", "Backup", "StartYourEngines", "Renown", "Sunburst", "Learn", "Ninjutsu",
        "Scavenge", "Embalm", "Eternalize", "Transmute", "Modular", "Unleash", "Mentor", "Evolve", "Extort", "Clash", "Rampage",
        "Saddle", "Station", "Riot", "Afflict", "Annihilator", "Outlast", "Decayed", "Reinforce", "Ingest", "Graft", "Incubate", "Earthbend",
        "Scry", "Surveil", "Investigate", "Proliferate", "Fateseal", "Populate", "Bolster", "Explore", "Adapt",
        // Read where they apply.
        "Protection", "Devoid", "Changeling", "Wither", "Toxic", "Persist", "Undying", "TotemArmor", "Phasing",
        "Swampwalk", "Islandwalk", "Forestwalk", "Mountainwalk", "Plainswalk", "Desertwalk",
        // Cast face down, turned face up for their cost.
        "Morph", "Megamorph", "Disguise",
        // Two-faced cards.
        "Daybound", "Nightbound", "Disturb",
        // Split cards: both halves at once, or the second half from the graveyard.
        "Fuse", "Aftermath",
        // Expanded into an attack trigger (KeywordAbilities).
        "Firebending",
        // Expanded into an enters trigger that makes a token and attaches (KeywordAbilities).
        "JobSelect", "LivingWeapon",
    ];

    /// <summary>
    /// Whether <paramref name="protectedObj"/> has protection from <paramref name="source"/>: from a color, all colors,
    /// multicolored, everything, or a card type or creature type ("from artifacts", "from goblins").
    /// </summary>
    public static bool ProtectedFrom(GameState state, GameObject protectedObj, Characteristics traits, GameObject source)
    {
        if (source is null || !traits.HasKeyword("Protection"))
            return false;
        var theirs = Characteristics.Of(state, source, withStatics: false);
        foreach (var keyword in traits.Keywords.Where(x => x.StartsWith("ProtectionFrom", StringComparison.Ordinal)))
        {
            var quality = keyword["ProtectionFrom".Length..];
            var holds = quality switch
            {
                "Everything" => true,
                "AllColors" or "EachColor" => theirs.Colors.Count > 0,
                "Multicolored" => theirs.Colors.Count > 1,
                "Monocolored" => theirs.Colors.Count == 1,
                "Colorless" => theirs.Colors.Count == 0,
                "TheChosenColor" => Colors.OfName(protectedObj.Chosen("Color")) is { } chosen && theirs.Colors.Contains(chosen),
                _ when Colors.OfName(quality) is { } color => theirs.Colors.Contains(color),
                // "From zombies" is a zombie's, "from faeries" a faerie's, "from mercenaries" a mercenary's: either reading of "-ies".
                _ => Singular(quality) is var kind && (theirs.Types.Contains(kind) || theirs.Subtypes.Contains(kind))
                    || quality.EndsWith("ies") && theirs.Subtypes.Contains(quality[..^1]),
            };
            if (holds)
                return true;
        }
        return false;
    }

    static string Singular(string plural) =>
        plural.EndsWith("ies") ? plural[..^3] + "y" : plural.EndsWith("ves") ? plural[..^3] + "f" : plural.EndsWith('s') ? plural[..^1] : plural;

    /// <summary>The land type a landwalk keyword names ("Swampwalk" → "Swamp"); null for none.</summary>
    public static string Landwalk(string keyword) =>
        keyword.EndsWith("walk", StringComparison.Ordinal) && keyword.Length > 4 && keyword != "Landwalk" ? keyword[..^4] : null;

    /// <summary>Whether the engine carries out <paramref name="keyword"/> (in any spelling the IR uses).</summary>
    public static bool Handles(string keyword) => Supported.Contains(CardDefinition.Normalize(keyword));
}
