namespace MTGEngine.Core;

/// <summary>
/// Things players can't do while a permanent says so, or for a turn once an effect has: "players can't draw cards",
/// "each opponent can't draw more than one card each turn", "players can't search libraries", "players can't cycle
/// cards", "players can't activate planeswalkers' loyalty abilities", "you can't get poison counters", "players can't
/// pay life or sacrifice creatures to cast spells or activate abilities". Each is read where the action happens.
/// </summary>
public sealed partial class Game
{
    /// <summary>The actions a "players can't …" names that the engine reads.</summary>
    public static readonly ImmutableHashSet<string> BarredActions =
    [
        "DrawCards", "DrawMoreThanOne", "SearchLibraries", "CycleCards", "ActivateLoyaltyAbilities", "GetPoisonCounters", "GetCounters",
        "PayLifeOrSacrificeCreaturesAsCosts", "PayLifeOrSacrificeNonlandPermanentsAsCosts",
    ];

    /// <summary>Whether <paramref name="player"/> can't do <paramref name="action"/> now: a permanent's standing rule, or one an effect set up that hasn't run out.</summary>
    public bool Barred(PlayerId player, string action)
    {
        if (State.LifeGainBanList.Any(x => x.Action == action && x.Players.Contains(player)))
            return true;
        foreach (var (effect, source) in Characteristics.ActiveStatics(State))
            if (effect is PlayerCant { Duration: null } cant && cant.Action == action
                && Resolver.Players(State, cant.Player ?? new PlayerSelector(PlayerKind.EachPlayer), source.Controller, source.Id).Contains(player))
                return true;
        return false;
    }

    /// <summary>Whether <paramref name="player"/> can't draw another card now: none at all, or no more than the one already drawn this turn.</summary>
    bool CantDraw(PlayerId player) =>
        Barred(player, "DrawCards")
        || Barred(player, "DrawMoreThanOne") && State.ThisTurnEventList.OfType<Drew>().Any(x => x.Player == player && x.Card is not null);

    /// <summary>Whether <paramref name="player"/> can't pay life as a cost ("players can't pay life or sacrifice creatures to cast spells or activate abilities").</summary>
    public bool CantPayLife(PlayerId player) =>
        Barred(player, "PayLifeOrSacrificeCreaturesAsCosts") || Barred(player, "PayLifeOrSacrificeNonlandPermanentsAsCosts");

    /// <summary>Whether <paramref name="player"/> can't sacrifice <paramref name="permanent"/> as a cost: a creature, or a nonland permanent, under those rules.</summary>
    public bool CantSacrificeAsCost(PlayerId player, GameObject permanent)
    {
        if (permanent is null)
            return false;
        var traits = Characteristics.Of(State, permanent);
        return traits.IsCreature && Barred(player, "PayLifeOrSacrificeCreaturesAsCosts")
            || !traits.Types.Contains("Land") && Barred(player, "PayLifeOrSacrificeNonlandPermanentsAsCosts");
    }

    /// <summary>True while a spell's or ability's costs are being paid, so a sacrifice chosen then is one made as a cost.</summary>
    public bool PayingCosts { get; private set; }

    /// <summary>Runs <paramref name="pay"/> as the paying of a cost.</summary>
    T AsCost<T>(Func<T> pay)
    {
        var outer = PayingCosts;
        PayingCosts = true;
        try { return pay(); }
        finally { PayingCosts = outer; }
    }
}
