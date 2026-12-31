using System.Reflection;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Play;

namespace MTGWorld.Server;

/// <summary>
/// A part of the game that stands on its own: bounties, drafts, a shop of one's own. A class that implements this is found
/// by itself, wherever in this assembly it is, and made once; its constructor may ask for whatever AddWorld registers, but
/// must not go to the database yet. Nothing else needs to know of it.
/// </summary>
public interface IWorldModule
{
    /// <summary>What its part of <see cref="PlayerView.Parts"/> is called, in the client too.</summary>
    string Key { get; }

    /// <summary>
    /// SQL that makes its tables where they are missing, run with the others'. Every table is called World-something and refers to
    /// WorldPlayer with "on delete cascade", so that a forgotten game leaves nothing behind.
    /// </summary>
    string Tables => null;

    /// <summary>Its addresses, under /api/world. A <see cref="RefusedException"/> reaches the player in its own words.</summary>
    void Map(RouteGroupBuilder world) { }

    /// <summary>What the client is told of it with everything else the player has, or null for nothing.</summary>
    object View(int player) => null;

    /// <summary>Something was done, and is written down for good: the work it belonged to is committed.</summary>
    void On(Deed deed) { }

    /// <summary>
    /// Something is being done, and what comes of it belongs to the same work: it is committed with it or not at all. If this throws, the
    /// deed isn't done either.
    /// </summary>
    void With(Work w, Deed deed) { }

    /// <summary>
    /// The player is getting up from a duel that is over, and nothing of it is settled or cleared away yet. It may come after the match has told of
    /// its end by itself, or before that, if the player is quick: it is for whoever has to look at how the table was left.
    /// </summary>
    void Over(MatchRegistry matches, MatchStatus status) { }

    /// <summary>Who someone met by this key (<see cref="Challenge.Rival"/>) is, if the module knows them: what they duel with isn't for the page to say. Null for anyone else.</summary>
    Challenge Meet(int player, Challenge with) => null;

    /// <summary>Whether a match is one of its own, still to be played out: such a one is put by and resumed as duels on the road are, where others without an ante are thrown out.</summary>
    bool Keeps(string match) => false;

    /// <summary>In whose game a match of its own is played, or null for any other: nobody else is let near it.</summary>
    int? Whose(string match) => null;
}

/// <summary>All the modules there are, made when first asked for: they may need the very things that need them.</summary>
public sealed class Modules(IServiceProvider services)
{
    readonly Lazy<IReadOnlyList<IWorldModule>> _all = new(() =>
    {
        IReadOnlyList<IWorldModule> all = [.. services.GetServices<IWorldModule>()];
        return all.CountBy(x => x.Key).FirstOrDefault(x => x.Value > 1) is { Key: { } twice } ? throw new InvalidOperationException($"Two modules are called {twice}.") : all;
    });

    public IReadOnlyList<IWorldModule> All => _all.Value;

    public static void Register(IServiceCollection services, IEnumerable<Assembly> assemblies)
    {
        foreach (var type in assemblies.SelectMany(x => x.GetTypes()).Where(x => x is { IsClass: true, IsAbstract: false } && x.IsAssignableTo(typeof(IWorldModule))))
        {
            services.AddSingleton(type);
            services.AddSingleton(x => (IWorldModule)x.GetRequiredService(type));
        }
    }

    /// <summary>What each module has to say of a player. One that falls over is left out, and doesn't keep the player from their game.</summary>
    public Dictionary<string, object> Parts(int player)
    {
        var parts = new Dictionary<string, object>();
        foreach (var x in All)
            Try(x, () => { if (x.View(player) is { } part) parts[x.Key] = part; });
        return parts;
    }

    /// <summary>Tells every module what was done. The deed is done whatever they make of it.</summary>
    public void Tell(Deed deed)
    {
        foreach (var x in All)
            Try(x, () => x.On(deed));
    }

    /// <summary>Lets every module do its part of what is being done.</summary>
    public void Join(Work w, Deed deed)
    {
        foreach (var x in All)
            x.With(w, deed);
    }

    /// <summary>Lets every module look at how a duel was left.</summary>
    public void Over(MatchRegistry matches, MatchStatus status)
    {
        foreach (var x in All)
            Try(x, () => x.Over(matches, status));
    }

    /// <summary>Whom a challenge is really with, by whichever module knows them, or as it stands.</summary>
    public Challenge Meet(int player, Challenge with) => All.Select(x => x.Meet(player, with)).FirstOrDefault(x => x is not null) ?? with;

    /// <summary>Whether any module claims a match. One that falls over is taken to, as a match thrown out is lost.</summary>
    public bool Keep(string match) => All.Any(x =>
    {
        var kept = true;
        Try(x, () => kept = x.Keeps(match));
        return kept;
    });

    /// <summary>In whose game a match is played, by whichever module knows it. One that falls over knows nothing.</summary>
    public int? Whose(string match)
    {
        int? player = null;
        foreach (var x in All)
            Try(x, () => player ??= x.Whose(match));
        return player;
    }

    static void Try(IWorldModule module, Action act)
    {
        try
        {
            act();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"The module {module.Key} fell over: {ex}");
        }
    }
}

public static class WorldServices
{
    /// <summary>
    /// The overworld's own services: the store, the market, the rules, the ledger, the calendar, the duels and the modules. What
    /// they stand on (the deck catalog, the card catalog and the match registry) is for the caller to register.
    /// </summary>
    public static IServiceCollection AddWorld(this IServiceCollection services, string connectionString, params Assembly[] more)
    {
        services.AddSingleton<MTGDuel.Server.Cards.CardPool>();
        services.AddSingleton<Calendar>();
        services.AddSingleton<ICalendar>(x => x.GetRequiredService<Calendar>());
        services.AddSingleton<Printings>();
        services.AddSingleton<Formats>();
        services.AddSingleton<CupDecks>();
        services.AddSingleton<Precons>();
        services.AddSingleton<Modules>();
        services.AddSingleton(x => new WorldStore(connectionString, x.GetRequiredService<Printings>(), x.GetRequiredService<Modules>()));
        // Only cards the engine can run are traded, or found.
        services.AddSingleton(x =>
        {
            var (store, pool) = (x.GetRequiredService<WorldStore>(), x.GetRequiredService<MTGDuel.Server.Cards.CardPool>());
            return new Market(() => store.Values().Where(v => pool.Card(v.Name) is not null), x.GetRequiredService<ICalendar>(), pool.Card);
        });
        services.AddSingleton<Ledger>();
        services.AddSingleton<Strays>();
        services.AddSingleton<WorldGame>();
        services.AddSingleton<Duels>();
        Modules.Register(services, [typeof(IWorldModule).Assembly, .. more]);
        return services;
    }
}
