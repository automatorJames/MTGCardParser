using Dapper;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using MTGDuel.Server;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Hubs;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>The real cards with their real prices, and the real database, read once for all the tests.</summary>
public sealed class Cards : IDisposable
{
    /// <summary>The game's services as the program puts them together, but for the matches: those go in a folder that is thrown away, and nobody is told of them.</summary>
    public ServiceProvider Services { get; }
    readonly string _folder = Path.Combine(Path.GetTempPath(), "mtgworld-tests", Guid.NewGuid().ToString("N"));
    public WorldStore Store { get; }
    public DeckCatalog Decks { get; }
    public CardPool Pool { get; }
    public Market Market { get; }
    public WorldGame Game { get; }
    public Ledger Ledger { get; }
    public ICalendar Calendar { get; }

    public Cards()
    {
        var settings = new DuelSettings();
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "MTGCardParser.sln")))
            root = Path.GetDirectoryName(root);
        settings.ResolveAgainst(Path.Combine(root, "MTGWorld.Server"));
        settings.MatchesFolder = Path.Combine(_folder, "matches");
        settings.LogsFolder = Path.Combine(_folder, "games");
        settings.ReportsFolder = Path.Combine(_folder, "reports");
        Decks = new DeckCatalog(settings.RulesPath, settings.DecksFolder);
        Decks.Add(Duels.Format, Duels.Decks);
        var engine = new EngineInfo("test");
        Services = new ServiceCollection().AddSingleton(settings).AddSingleton(engine).AddSingleton(Decks).AddSingleton(new CardCatalog(settings.AssetsRoot))
            .AddSingleton(new MatchRegistry(new(Decks), settings, new NoHub(), engine, null))
            .AddWorld(settings.LibraryConnectionString, typeof(Cards).Assembly).BuildServiceProvider();
        Services.GetRequiredService<PocketModule>().Often = 0;
        Store = Services.GetRequiredService<WorldStore>();
        Pool = Services.GetRequiredService<CardPool>();
        Market = Services.GetRequiredService<Market>();
        Game = Services.GetRequiredService<WorldGame>();
        Ledger = Services.GetRequiredService<Ledger>();
        Calendar = Services.GetRequiredService<ICalendar>();
        SweepUp();
    }

    /// <summary>A run that was killed never came to dropping its table: those whose program no longer runs, and in which there is nothing, go now.</summary>
    public void SweepUp()
    {
        using var db = Store.Open();
        foreach (var table in db.Query<string>("select name from sys.tables where name like 'WorldProbe[0-9]%'").ToList())
            if (int.TryParse(table["WorldProbe".Length..], out var id) && !Runs(id))
                db.Execute($"if object_id('{table}') is not null and not exists (select 1 from {table}) drop table {table}");

        static bool Runs(int id)
        {
            try
            {
                using var process = System.Diagnostics.Process.GetProcessById(id);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }
    }

    public void Dispose()
    {
        using (var db = Store.Open())
            db.Execute($"drop table {Probe.Table}");
        Services.Dispose();
        try
        {
            Directory.Delete(_folder, true);
        }
        catch (IOException)
        {
        }
    }
}

[CollectionDefinition(Name)]
public sealed class WithCards : ICollectionFixture<Cards>
{
    public const string Name = "cards";
}
