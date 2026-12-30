using MTGDuel.Server.Play;
using MTGEngine.Core;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>What the overworld's equipment does in a duel for whoever wears it (gear.jsonl): each thing runs, for its wearer alone, and does what it says.</summary>
public sealed class WornTests(Corpus corpus) : IClassFixture<Corpus>
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    sealed class Passing : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo { Prompt: var asked } when asked.StartsWith(Game.KeepPrompt) => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    /// <summary>A game in which the first player wears these, and the second has those in play.</summary>
    Game Wearing(string[] worn, params string[] theirs)
    {
        Deck Deck(string name) => new(name, corpus.Catalog.Cards([new("Grizzly Bears", 20), new("Forest", 20)]));
        return Game.Start([Deck("A"), Deck("B")], [new Passing(), new Passing()], 3, mulligans: true,
            ahead: [new SeatAhead(2, Worn: worn).Start(corpus.Catalog), new SeatAhead(2, InPlay: theirs).Start(corpus.Catalog)]);
    }

    static GameObject Find(Game game, string name) => game.State.Battlefield.First(x => x.Card.Name == name);
    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    [Fact]
    public void Everything_that_can_be_worn_runs()
    {
        var names = File.ReadLines(Path.Combine(corpus.Settings.DecksFolder, "gear.jsonl")).Where(x => x.Length > 0).Select(x => System.Text.Json.JsonDocument.Parse(x).RootElement.GetProperty("Name").GetString()).ToList();
        Assert.InRange(names.Count, 20, 100);
        Assert.All(names, x => Assert.False(string.IsNullOrEmpty(corpus.Catalog.Worn(x)?.Text), x));
        var game = Wearing([.. names]);
        Assert.Equal(names.Count, game.State.Emblems.Count(x => x.Controller == P0));
        Assert.DoesNotContain(game.State.Emblems, x => x.Controller == P1);
        game.Run(6);
    }

    [Theory]
    [InlineData("Hematite Talisman", "Shivan Dragon", 3, 2)]
    [InlineData("Hematite Talisman", "Air Elemental", 3, 3)]
    [InlineData("Hematite Talisman", "Goblin Piker", 1, 0)]
    [InlineData("Wooden Stake", "Scathe Zombies", 3, 1)]
    [InlineData("Wooden Stake", "Shivan Dragon", 3, 3)]
    [InlineData("Wolfhunter's Quiver", "Lightning Hounds", 3, 1)]
    [InlineData("Heavy Arbalest", "Air Elemental", 4, 3)]
    [InlineData("Heavy Arbalest", "Scathe Zombies", 4, 4)]
    [InlineData("Viridian Claw", "Clockwork Beast", 4, 2)]
    [InlineData("Sword of Fire and Ice", "Air Elemental", 4, 3)]
    [InlineData("Sword of Fire and Ice", "Shivan Dragon", 4, 3)]
    [InlineData("Sword of Fire and Ice", "Scathe Zombies", 4, 4)]
    [InlineData("Urza's Armor", "Scathe Zombies", 4, 3)]
    public void A_ward_takes_something_off_every_blow_from_its_sort(string worn, string from, int dealt, int hurts)
    {
        var game = Wearing([worn], from, "Grizzly Bears");
        for (var i = 1; i <= 2; i++)
        {
            game.DealDamage(Find(game, from).Id, TargetRef.Of(P0), dealt, combat: i == 2);
            Assert.Equal(20 - hurts * i, Life(game, P0));
        }
        // The other one isn't kept from anything.
        game.DealDamage(Find(game, from).Id, TargetRef.Of(P1), dealt, combat: false);
        Assert.Equal(20 - dealt, Life(game, P1));
    }

    [Fact]
    public void The_ivory_tower_pays_for_a_full_hand_at_the_wearers_upkeep_only()
    {
        var game = Wearing(["Ivory Tower"]);
        game.Run(2);
        Assert.Equal((23, 20), (Life(game, P0), Life(game, P1)));
    }

    [Fact]
    public void What_a_player_wears_is_said_of_them_and_is_no_rule_of_the_house()
    {
        var game = Wearing(["Darksteel Plate"], "Grizzly Bears");
        var said = Assert.Single(game.Log.OfType<HouseRuled>());
        Assert.Equal(("Darksteel Plate", P0, "Creatures you control get +0/+1."), (said.Name, said.Wearer, said.Text));
        Assert.Equal(2, Characteristics.Of(game.State, Find(game, "Grizzly Bears")).Toughness);
        Assert.Throws<ArgumentException>(() => new SeatAhead(Worn: ["A Large Cake"]).Start(corpus.Catalog));

    }
}
