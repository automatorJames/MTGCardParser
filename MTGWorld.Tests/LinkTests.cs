using Microsoft.Extensions.DependencyInjection;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

[Collection(WithCards.Name)]
public sealed class LinkTests(Cards cards) : IDisposable
{
    readonly List<int> _begun = [];
    Links Links => cards.Services.GetRequiredService<Links>();
    static readonly Threatening Gate = new("attacker/12/3", 12, "Fernwood", "Overdue Craw Wurm", "Craw Wurm");

    int Begin()
    {
        var x = cards.Game.Begin(4, 7);
        _begun.Add(x.Id);
        return x.Id;
    }

    public void Dispose()
    {
        foreach (var id in _begun)
            Assert.True(cards.Store.End(id));
    }

    static LinksView Part(PlayerView x) => Assert.IsType<LinksView>(x.Parts["links"]);

    /// <summary>A duel as it is written down: how, with whom and whose deck.</summary>
    void Duel(int player, bool won, string rival = "Craw Wurm", string foe = "the Overdue Craw Wurm") =>
        cards.Ledger.Add(player, "duel", rival, 1, new { won, foe });

    [Fact]
    public void Beating_whoever_threatens_a_town_makes_a_friend_of_it()
    {
        var id = Begin();
        Assert.Empty(Part(cards.Game.Open(id)).Towns);
        Assert.Equal(new ThreatView("attacker/12/3", 12, "The Overdue Craw Wurm", false), Part(Links.Threaten(id, Gate)).Threat);
        // Neither losing to them, nor beating another with the same deck, nor another altogether.
        Duel(id, false);
        Duel(id, true, foe: "the Craw Wurm");
        Duel(id, true, "Juggernaut", "the Juggernaut");
        Assert.Equal(0, Links.Count(cards.Store, id));
        Duel(id, true);
        var part = Part(cards.Game.Open(id));
        Assert.Equal((12, "Fernwood", "defended"), part.Towns.Select(x => (x.Town, x.Name, x.How)).Single());
        Assert.True(part.Threat.Done);
        // Told of again, they are still beaten; and giving up on one who is beaten loses nothing.
        Assert.True(Part(Links.Threaten(id, Gate)).Threat.Done);
        Assert.Single(Part(Links.Late(id)).Towns);
        Assert.Equal(1, cards.Ledger.Count(id, "link", "Fernwood"));
    }

    [Fact]
    public void A_town_nobody_came_to_is_a_friend_no_more()
    {
        var id = Begin();
        Assert.True(cards.Store.Together(w => Links.Make(w, id, 12, "Fernwood", "bounty")));
        Assert.True(cards.Store.Together(w => Links.Make(w, id, 15, "Mosswood", "bounty")));
        Assert.False(cards.Store.Together(w => Links.Make(w, id, 15, "Mosswood", "bounty")));
        Links.Threaten(id, Gate);
        var left = Part(Links.Late(id));
        Assert.Equal([15], left.Towns.Select(x => x.Town));
        Assert.Null(left.Threat);
        Duel(id, true);
        Assert.Equal(1, Links.Count(cards.Store, id));
        Assert.Equal(1, cards.Ledger.Count(id, "unlink", "Fernwood"));
    }

    [Fact]
    public void Only_someone_with_a_deck_can_threaten_anyone()
    {
        var id = Begin();
        foreach (var bad in new[] { Gate with { Rival = "Nobody" }, Gate with { Key = null }, Gate with { Foe = "" }, Gate with { Name = null } })
            Assert.Throws<RefusedException>(() => Links.Threaten(id, bad));
        Assert.Throws<RefusedException>(() => Links.Threaten(int.MaxValue, Gate));
    }
}
