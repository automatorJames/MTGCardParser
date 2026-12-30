namespace MTGWorld.Server;

/// <summary>How the duel with Fennel's cousin went, null if nobody won it, and the coins Fennel gave the player for it.</summary>
public sealed record CousinView(bool? Won, int Coins);
public sealed record CousinDuel(string Place = null);

/// <summary>
/// The first duel of a new game (the client's src/world/systems/first.ts). A player begins without a coin. Fennel, whom they cut out of the brambles by
/// their parents' house, comes of a rich family, and promises them coins if they beat a pompous cousin. It is played as on the road but for no ante, and
/// nobody can get out of it; whoever loses is given half as much, so that they can buy better cards. All of that is once only.
/// </summary>
public sealed class FirstModule(WorldStore store, Duels duels) : IWorldModule
{
    /// <summary>What Fennel gives for beating the cousin, and for losing.</summary>
    public const int Prize = 200, Pity = 100;

    /// <summary>One of everything that is dear or looks it, in two colors, which is why it isn't as good as it is said to be. It has no protection from a color, and nothing that is only of use against one.</summary>
    public static readonly Rival Cousin = new("Peregrine", "Nothing but the Best",
        "1 Jade Monolith; 1 Savannah Lions; 3 Pearled Unicorn; 1 Mesa Pegasus; 3 Merfolk of the Pearl Trident; 1 Phantom Monster; 1 Air Elemental; 1 Serra Angel; 1 Mahamoti Djinn; 3 Obsianus Golem; 1 Holy Strength; 1 Flight; 3 Healing Salve; 2 Jump; 9 Plains; 8 Island");

    /// <summary>The life of the cousin's body, which gives them as much in a duel as the player has.</summary>
    const int Life = 16;

    public string Key => "first";

    public void Map(RouteGroupBuilder world) => world.MapPost("/players/{id:int}/cousin/duel", (int id, CousinDuel body) => Begin(id, body?.Place));

    public DuelView Begin(int player, string place)
    {
        if (Went(player) is not null)
            throw new RefusedException("Peregrine has played you once, and doesn\u2019t care to do it again.");
        return duels.Begin(player, new Challenge(Cousin.Name, Cousin.Name, 1, Life, Balance.Fun, Place: place), Cousin);
    }

    /// <summary>Fennel pays as the duel is settled, in the same work.</summary>
    public void With(Work w, Deed deed)
    {
        if (deed.Kind != "duel" || deed.Get<string>("kind") != Balance.Fun || deed.Subject != Cousin.Name || Went(w, deed.Player) is not null)
            return;
        var won = deed.Get<bool?>("won");
        var coins = won == true ? Prize : Pity;
        w.Coins(deed.Player, coins);
        w.Note(deed.Player, "pay", null, null, 0, coins);
        w.Deed(deed.Player, "cousin", Cousin.Name, coins, new { won });
    }

    static CousinView Went(Work w, int player) =>
        w.Single<Row>("select top 1 Count, json_value(Detail, '$.won') Won from WorldDeed where PlayerId = @player and Kind = 'cousin' order by DeedId", new { player }) is { } x ? new(x.Won is null ? null : x.Won == "true", x.Count) : null;
    CousinView Went(int player) => store.Together(w => Went(w, player));

    sealed record Row(int Count, string Won);

    public object View(int player) => Went(player);
}
