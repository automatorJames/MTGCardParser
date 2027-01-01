using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "During your turn, you may cast instant and sorcery spells from your graveyard by paying 1 life in addition to their other costs" (Festival
/// of Embers), "once each turn, you may cast a creature spell with power 2 or less from the top of your library" (Assemble the Players): a
/// permission to play cards from somewhere is what may be played and from where, and beside it what else is paid and how often. The first is
/// read alone, what is paid as an ability's cost, and they are put together, so that any cost goes with any permission.
/// </summary>
public static class PermissionApart
{
    static readonly Regex _once = new(@"^once each turn, (?=you may (?:play|cast) )", RegexOptions.IgnoreCase);
    static readonly Regex _onceOnYours = new(@"^once during each of your turns, (?=you may play )", RegexOptions.IgnoreCase);
    static readonly Regex _paying = new(@"(?<=\bmay (?:play|cast) [^."";]*? from [^."";]*?) by (?<cost>[^."";]+?) (?<how>in addition to|rather than) (?:paying )?(?:its|their) (?:other|mana) costs?\b", RegexOptions.IgnoreCase);
    static readonly Regex _oneOf = new(@"\b(?<=may (?:play [^."";]*?)?)cast an? (?<what>[^."";]*?\b)spell\b(?=[^."";]* from )", RegexOptions.IgnoreCase);
    static readonly Regex _landOr = new(@"\bplay a land from (?<place>your graveyard|the top of your library|among [^."";,]+?) or cast an? (?<what>[^."";]*?\b)spell\b(?<which>[^."";]*?) from \k<place>", RegexOptions.IgnoreCase);
    static readonly Regex _shares = new(@"\bspells from (?<place>[^."";]+?) if (?:it shares|they share) (?<what>[^."";]+)", RegexOptions.IgnoreCase);
    // Whose cards in exile, as the grammar says it.
    static readonly (Regex Said, string Known)[] _exiled =
    [
        (new(@"\bcards in exile (?<whose>your opponents|you) own(?= with )", RegexOptions.IgnoreCase), "cards ${whose} own in exile"),
        (new(@"\bcards you exiled that have (?<which>\w+ counters on them)", RegexOptions.IgnoreCase), "cards a player owns in exile with ${which}"),
        (new(@"\bplay cards you don't own (?<which>with \w+ counters on them) from exile\b", RegexOptions.IgnoreCase), "play lands and cast spells from among cards your opponents own in exile ${which}"),
    ];
    static readonly Regex _yourExiling = new(@"\bcards you exiled that have ", RegexOptions.IgnoreCase);
    static readonly Regex _mana = new(@"(?<=\bmay (?:play|cast) [^."";]*? from [^."";]*?),? and (?:you may spend mana(?<snow> from snow sources)? as though it were mana of any (?<as>color|type)|mana of any (?<as>type) can be spent) to cast (?:those spells|that spell|them|it)\b", RegexOptions.IgnoreCase);
    static readonly Regex _then = new(@"(?<=\byou may (?:play|cast) [^."";]+)\. if you do, it gains (?<given>""[^""]+"")$", RegexOptions.IgnoreCase);
    static readonly Regex _gerund = new(@"(?<=^| and )(?<verb>[a-z]+ing)\b(?: (?=(?:\{[^}]+\})+(?: and |$)))?", RegexOptions.IgnoreCase);

    static readonly Dictionary<string, string> _verbs = new(StringComparer.OrdinalIgnoreCase)
    {
        ["paying"] = "pay", ["removing"] = "remove", ["sacrificing"] = "sacrifice", ["discarding"] = "discard", ["exiling"] = "exile", ["foraging"] = "forage",
        ["tapping"] = "tap", ["returning"] = "return", ["revealing"] = "reveal", ["putting"] = "put", ["collecting"] = "collect", ["blighting"] = "blight",
    };

    /// <summary>Whether it gives what is played an ability: "if you do, it gains '…'".</summary>
    public static bool Gives(string text) => text is not null && _then.IsMatch(text);

    /// <param name="read">A line's abilities, if all of it is read.</param>
    public static List<Ability> Read(string text, Func<string, List<Ability>> read)
    {
        if (string.IsNullOrEmpty(text))
            return null;
        var said = Regex.Replace(text, @" ?\([^()]*\)", "");
        var once = _once.IsMatch(said);
        var paying = _paying.Matches(said) is [var one] ? one : null;
        var land = _landOr.IsMatch(said);
        var known = _exiled.Aggregate(said, (x, phrase) => phrase.Said.Replace(x, phrase.Known));
        if (!once && paying is null && !land && known == said && !Gives(said))
            return null;
        var bare = paying is null ? known : said.Remove(paying.Index, paying.Length);
        var mana = _mana.Match(bare);
        if (mana.Success)
            bare = bare.Remove(mana.Index, mana.Length);
        // "If you do, it gains '…'": what is played this way.
        Ability gains = null;
        if (_then.Match(bare) is { Success: true } then)
        {
            if (read(then.Groups["given"].Value.Trim('"')) is not [var alone])
                return null;
            (gains, bare) = (alone, bare[..then.Index] + ".");
        }
        if (land && _onceOnYours.IsMatch(bare))
            (once, bare) = (true, _onceOnYours.Replace(bare, "during your turn, "));
        bare = _landOr.Replace(bare, x => $"play lands and cast {Several(x.Groups["what"].Value)}spells{x.Groups["which"].Value} from {x.Groups["place"].Value}");
        if (once)
            bare = _oneOf.Replace(_once.Replace(bare, ""), x => $"cast {Several(x.Groups["what"].Value)}spells");
        bare = _shares.Replace(bare, "spells that share ${what} from ${place}");
        if (Costs(paying, read) is var (paid, unread) && unread || read(bare) is not { } abilities)
            return null;
        // Of the abilities the line reads as, the one that gives the permission.
        var given = 0;
        var whole = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
        {
            if ((node as MayPlayFrom ?? (node is PlayCard played ? StandingPermissions.Permission(played) : null)) is not { Using: null } permission)
                return node;
            given++;
            // "Cards you exiled that have fetch counters on them" (Haldan, Avid Arcanist): not those another player exiled.
            if (_yourExiling.IsMatch(said) && permission.Among is ObjectSelector { Filter: { } filter } among)
                permission = permission with { Among = among with { Filter = filter with { With = [.. filter.With ?? [], new Related(Relation.ExiledWith, new PlayerSelector(PlayerKind.You))] } } };
            return paid is null ? permission : permission with { Using = paid };
        })).ToList();
        if (given != 1)
            return null;
        if (once)
            whole.Insert(whole.FindIndex(x => NodeWalker.Nodes(x).Any(y => y is MayPlayFrom)) + 1, new ActivationLimits([new Timing(nameof(TimingKind.OnceEachTurn))], ForCasting: true));
        whole = whole.Select(x => x is EffectLine { Effect: Optional { Effect: MayPlayFrom standing } } ? new StaticAbility(standing) : x).ToList();
        if (mana.Success)
        {
            if (whole.OfType<StaticAbility>().Select(x => x.Effect as MayPlayFrom).FirstOrDefault(x => x is not null) is not { Among: ObjectSelector { } among })
                return null;
            whole.Add(new StaticAbility(new SpendManaAsThough(new PlayerSelector(PlayerKind.You), mana.Groups["snow"].Success ? "Snow" : null,
                mana.Groups["as"].Value.Equals("color", StringComparison.OrdinalIgnoreCase) ? "Color" : "Type", [new Playable("Cast", among with { Binding = null })])));
        }
        if (gains is not null)
            whole.Add(new StaticAbility(new PlayedThisWayGains(gains)));
        return whole;
    }

    // "An instant or sorcery spell" is one of the instant and sorcery spells.
    static string Several(string what) => Regex.Replace(what, @"\bor\b", "and");

    /// <summary>What is paid, read as the cost of an ability; whether something is paid that isn't read.</summary>
    static (Cost Paid, bool Unread) Costs(Match paying, Func<string, List<Ability>> read)
    {
        if (paying is null)
            return (null, false);
        var cost = _gerund.Replace(paying.Groups["cost"].Value, x => _verbs.TryGetValue(x.Groups["verb"].Value, out var verb) ? x.Value.EndsWith(' ') ? "" : verb : x.Value);
        // "Paying {b}{b} and sacrificing two creatures".
        cost = Regex.Replace(cost, @"(?<=^(?:\{[^}]+\})+) and ", ", ");
        if (read($"{cost}: draw a card.") is not [ActivatedAbility { Costs: { Count: > 0 } costs }])
            return (null, true);
        var parts = costs.Select(x => x is ActionCost { Action: PayCost { Cost: { } plain } } ? plain : x).ToList();
        // Mana paid is paid in place of the mana cost.
        var more = paying.Groups["how"].Value.StartsWith("in addition", StringComparison.OrdinalIgnoreCase);
        return more == parts.Any(x => x is PayMana) ? (null, true) : (parts is [var alone] ? alone : new CompoundCost(parts), false);
    }
}
