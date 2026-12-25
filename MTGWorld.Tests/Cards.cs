using MTGDuel.Server;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

/// <summary>The real cards with their real prices, and the real database, read once for all the tests.</summary>
public sealed class Cards
{
    public WorldStore Store { get; }
    public DeckCatalog Decks { get; }
    public CardPool Pool { get; }
    public Market Market { get; }
    public WorldGame Game { get; }

    public Cards()
    {
        var settings = new DuelSettings();
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "MTGCardParser.sln")))
            root = Path.GetDirectoryName(root);
        settings.ResolveAgainst(Path.Combine(root, "MTGWorld.Server"));
        Store = new WorldStore(settings.LibraryConnectionString);
        Decks = new DeckCatalog(settings.RulesPath, settings.DecksFolder);
        Decks.Add(Duels.Format, Duels.Decks);
        Pool = new CardPool(Decks, new CardCatalog(settings.AssetsRoot));
        Market = new Market(Store.Values().Where(x => Pool.Card(x.Name) is not null));
        Game = new WorldGame(Store, Market, Pool);
    }
}

[CollectionDefinition(Name)]
public sealed class WithCards : ICollectionFixture<Cards>
{
    public const string Name = "cards";
}
