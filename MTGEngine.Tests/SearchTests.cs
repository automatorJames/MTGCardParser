using MTGEngine.Agents;
using MTGEngine.Agents.Lookahead;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>The searching agent picks the better of two plays the board evaluation can tell apart, and a game with it replays from its seed.</summary>
public sealed class SearchTests
{
    static readonly PlayerId Me = new(0);

    /// <summary>Four forests in play, a 4/4 and a 1/1 for four in hand and nothing else castable: mana for one of them.</summary>
    static Game OneOfTwo(IDecisionMaker me)
    {
        var forest = Cards.Basic("Forest");
        var big = Cards.Vanilla("Big", "{3}{G}", 4, 4);
        var small = Cards.Vanilla("Small", "{3}{G}", 1, 1);
        var huge = Cards.Vanilla("Huge", "{9}{G}", 9, 9);
        var game = GameExtensions.Started(
            Cards.DeckOf("A", (big, 1), (small, 1), (huge, 8), (forest, 10)),
            Cards.DeckOf("B", (huge, 10), (forest, 10)), me, new PassiveAgent());
        foreach (var card in game.State.Player(Me).Hand.Select(game.State.Object).Where(x => x.Card.Name == "Forest").ToList())
            game.MoveToZone(card.Id, Zone.Library);
        foreach (var name in new[] { "Big", "Small" })
            if (game.Find(name, Zone.Hand) is null)
                game.MoveToZone(game.Find(name).Id, Zone.Hand);
        foreach (var card in game.State.Player(Me).Library.Select(game.State.Object).Where(x => x.Card.Name == "Forest").Take(4).ToList())
            game.MoveToZone(card.Id, Zone.Battlefield, Me);
        return game;
    }

    [Fact]
    public void ItCastsTheBiggerCreatureWhenThereIsManaForOnlyOne()
    {
        var search = new SearchAgent(new PassiveAgent(), new SearchOptions(Rollouts: 24, Seed: 3));
        var game = OneOfTwo(search);
        Assert.NotNull(game.Find("Big", Zone.Hand));
        Assert.NotNull(game.Find("Small", Zone.Hand));

        game.Run(maxTurns: 1);

        Assert.NotNull(game.Find("Big", Zone.Battlefield));
        Assert.Null(game.Find("Small", Zone.Battlefield));
        Assert.True(search.Stats.Searched >= 1);
        Assert.Equal(0, search.Stats.FailedRollouts);
    }

    [Fact]
    public void ItAttacksWithEverythingWhenOnlyThatIsLethal()
    {
        // They're at 4 with a 5/5 to block; three 2/2s all attacking get two through for 4. The random agent's attack
        // (each 2/2 attacks only now and then, as none is safe from the 5/5) almost never does.
        var forest = Cards.Basic("Forest");
        var bear = Cards.Vanilla("Bear", "{1}{G}", 2, 2);
        var giant = Cards.Vanilla("Giant", "{4}{G}", 5, 5);
        var search = new SearchAgent(new RandomAgent(4), new SearchOptions(Rollouts: 32, Seed: 4));
        var game = GameExtensions.Started(
            Cards.DeckOf("A", (bear, 10), (forest, 10)),
            Cards.DeckOf("B", (giant, 10), (forest, 10)), search, new GreedyAgent(attacks: false, blocks: true));
        foreach (var card in game.State.Player(Me).Hand.Concat(game.State.Player(Me).Library).Select(game.State.Object).Where(x => x.Card.Name == "Bear").Take(3).ToList())
            game.MoveToZone(card.Id, Zone.Battlefield, Me);
        game.MoveToZone(game.State.Player(new PlayerId(1)).Hand.Concat(game.State.Player(new PlayerId(1)).Library).Select(game.State.Object).First(x => x.Card.Name == "Giant").Id, Zone.Battlefield, new PlayerId(1));
        game.Emit(new LifeChanged(new PlayerId(1), -16, "test"));

        game.Run(maxTurns: 1);

        Assert.True(game.State.Winner == Me, $"no win; attack plans chosen {search.Stats.AttackPlans}; last search: {string.Join("; ", search.LastSearch.Select(x => $"{x.Plan} {x.WinChance:F2}"))}");
    }

    [Fact]
    public void ItChoosesTheTargetThatWins()
    {
        // They're at 3 with a bear and a giant; a Bolt at the player wins. The fallback here would aim at whatever is
        // offered first, so the win comes from the search trying each likely target.
        var mountain = Cards.Basic("Mountain");
        var bear = Cards.Vanilla("Bear", "{1}{G}", 2, 2);
        var giant = Cards.Vanilla("Giant", "{4}{G}", 5, 5);
        var search = new SearchAgent(new PassiveAgent(), new SearchOptions(Rollouts: 24, Seed: 6, Combat: false));
        var game = GameExtensions.Started(
            Cards.DeckOf("A", (Cards.Named("Lightning Bolt"), 1), (mountain, 19)),
            Cards.DeckOf("B", (bear, 5), (giant, 5), (Cards.Basic("Forest"), 10)), search, new PassiveAgent());
        var them = new PlayerId(1);
        if (game.Find("Lightning Bolt", Zone.Hand) is null)
            game.MoveToZone(game.Find("Lightning Bolt").Id, Zone.Hand);
        game.MoveToZone(game.State.Player(Me).Hand.Select(game.State.Object).First(x => x.Card.Name == "Mountain").Id, Zone.Battlefield, Me);
        foreach (var name in new[] { "Bear", "Giant" })
            game.MoveToZone(game.State.Player(them).Hand.Concat(game.State.Player(them).Library).Select(game.State.Object).First(x => x.Card.Name == name).Id, Zone.Battlefield, them);
        game.Emit(new LifeChanged(them, -17, "test"));

        game.Run(maxTurns: 1);

        Assert.True(game.State.Winner == Me, $"no win; last search: {string.Join("; ", search.LastSearch.Select(x => $"{x.Plan} {x.WinChance:F2}"))}");
    }

    [Fact]
    public void PrunedWithALandToPlayNeitherPassingNorAManaAbilityIsACandidate()
    {
        // Two different lands in hand (so there's a search when both are weighed) and a forest in play whose mana ability is offered.
        var search = new SearchAgent(new PassiveAgent(), new SearchOptions(Rollouts: 8, Seed: 2, Prune: true, WiseLands: false));
        var game = GameExtensions.Started(
            Cards.DeckOf("A", (Cards.Basic("Forest"), 10), (Cards.Basic("Mountain"), 10)),
            Cards.DeckOf("B", (Cards.Basic("Forest"), 20)), search, new PassiveAgent());
        foreach (var name in new[] { "Forest", "Mountain" })
            if (game.Find(name, Zone.Hand) is null)
                game.MoveToZone(game.Find(name).Id, Zone.Hand);
        game.MoveToZone(game.State.Player(Me).Library.Select(game.State.Object).First(x => x.Card.Name == "Forest").Id, Zone.Battlefield, Me);

        game.Run(maxTurns: 1);

        Assert.True(search.Stats.Searched >= 1);
        Assert.All(search.LastSearch, x => Assert.StartsWith("play ", x.Plan));
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Controller == Me && x.Card.IsLand));
    }

    [Fact]
    public void AGameWithASearchingAgentReplaysFromItsSeed()
    {
        string Play()
        {
            var rng = new Random(7);
            var spells = Cards.All.Where(x => !x.IsLand).ToList();
            Deck Random(string name) => new(name, Enumerable.Range(0, 24).Select(_ => spells[rng.Next(spells.Count)])
                .Concat(Enumerable.Repeat(Cards.Basic("Forest"), 8)).Concat(Enumerable.Repeat(Cards.Basic("Mountain"), 8)).ToImmutableList());
            var game = Game.Start([Random("A"), Random("B")], [new SearchAgent(new RandomAgent(1), new SearchOptions(Rollouts: 8, Seed: 5)), new RandomAgent(2)], 7);
            game.Run(maxTurns: 4);
            return string.Join("\n", game.Log.Select(StructuralText.Of));
        }

        Assert.Equal(Play(), Play());
    }

    [Fact]
    public void TheTreeSearchCastsTheBiggerCreature()
    {
        var tree = new TreeSearchAgent(new PassiveAgent(), new TreeSearchOptions(Iterations: 24, Seed: 3, Parallelism: 1));
        var game = OneOfTwo(tree);

        game.Run(maxTurns: 1);

        var searched = string.Join("; ", tree.LastSearch.Select(x => $"{x.Move} {x.Visits} {x.WinChance:F3}"));
        Assert.True(game.Find("Big", Zone.Battlefield) is not null && game.Find("Small", Zone.Battlefield) is null, searched);
    }

    [Fact]
    public void TheTreeSearchAttacksWithEverythingWhenOnlyThatIsLethal()
    {
        var forest = Cards.Basic("Forest");
        var bear = Cards.Vanilla("Bear", "{1}{G}", 2, 2);
        var giant = Cards.Vanilla("Giant", "{4}{G}", 5, 5);
        var tree = new TreeSearchAgent(new RandomAgent(4), new TreeSearchOptions(Iterations: 48, Seed: 4));
        var game = GameExtensions.Started(
            Cards.DeckOf("A", (bear, 10), (forest, 10)),
            Cards.DeckOf("B", (giant, 10), (forest, 10)), tree, new GreedyAgent(attacks: false, blocks: true));
        foreach (var card in game.State.Player(Me).Hand.Concat(game.State.Player(Me).Library).Select(game.State.Object).Where(x => x.Card.Name == "Bear").Take(3).ToList())
            game.MoveToZone(card.Id, Zone.Battlefield, Me);
        game.MoveToZone(game.State.Player(new PlayerId(1)).Hand.Concat(game.State.Player(new PlayerId(1)).Library).Select(game.State.Object).First(x => x.Card.Name == "Giant").Id, Zone.Battlefield, new PlayerId(1));
        game.Emit(new LifeChanged(new PlayerId(1), -16, "test"));

        game.Run(maxTurns: 1);

        Assert.True(game.State.Winner == Me, $"no win; last search: {string.Join("; ", tree.LastSearch.Select(x => $"{x.Move} {x.Visits} {x.WinChance:F2}"))}");
    }

    [Fact]
    public void TheTreeSearchChoosesTheTargetThatWins()
    {
        var mountain = Cards.Basic("Mountain");
        var bear = Cards.Vanilla("Bear", "{1}{G}", 2, 2);
        var giant = Cards.Vanilla("Giant", "{4}{G}", 5, 5);
        var tree = new TreeSearchAgent(new PassiveAgent(), new TreeSearchOptions(Iterations: 24, Seed: 6, Parallelism: 1));
        var game = GameExtensions.Started(
            Cards.DeckOf("A", (Cards.Named("Lightning Bolt"), 1), (mountain, 19)),
            Cards.DeckOf("B", (bear, 5), (giant, 5), (Cards.Basic("Forest"), 10)), tree, new PassiveAgent());
        var them = new PlayerId(1);
        if (game.Find("Lightning Bolt", Zone.Hand) is null)
            game.MoveToZone(game.Find("Lightning Bolt").Id, Zone.Hand);
        game.MoveToZone(game.State.Player(Me).Hand.Select(game.State.Object).First(x => x.Card.Name == "Mountain").Id, Zone.Battlefield, Me);
        foreach (var name in new[] { "Bear", "Giant" })
            game.MoveToZone(game.State.Player(them).Hand.Concat(game.State.Player(them).Library).Select(game.State.Object).First(x => x.Card.Name == name).Id, Zone.Battlefield, them);
        game.Emit(new LifeChanged(them, -17, "test"));

        game.Run(maxTurns: 1);

        Assert.True(game.State.Winner == Me, $"no win; last search: {string.Join("; ", tree.LastSearch.Select(x => $"{x.Move} {x.Visits} {x.WinChance:F2}"))}");
    }

    /// <summary>Passive, but takes the last option of a mode choice: Boros Charm's double strike rather than its 4 damage.</summary>
    sealed class LastMode : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne one ? DecisionResponse.Choose(one.Options.Count - 1) : new PassiveAgent().Decide(state, decision);
    }

    [Fact]
    public void TheTreeSearchChoosesTheModeThatWins()
    {
        var tree = new TreeSearchAgent(new LastMode(), new TreeSearchOptions(Iterations: 32, Seed: 7, Parallelism: 1, RolloutPolicy: _ => new LastMode()));
        var game = GameExtensions.Started(
            Cards.DeckOf("A", (Cards.Named("Boros Charm"), 1), (Cards.Basic("Mountain"), 10), (Cards.Basic("Plains"), 9)),
            Cards.DeckOf("B", (Cards.Basic("Forest"), 20)), tree, new PassiveAgent());
        var them = new PlayerId(1);
        if (game.Find("Boros Charm", Zone.Hand) is null)
            game.MoveToZone(game.Find("Boros Charm").Id, Zone.Hand);
        foreach (var name in new[] { "Mountain", "Plains" })
            game.MoveToZone(game.State.Player(Me).Library.Select(game.State.Object).First(x => x.Card.Name == name).Id, Zone.Battlefield, Me);
        game.Emit(new LifeChanged(them, -16, "test"));

        game.Run(maxTurns: 1);

        Assert.True(game.State.Winner == Me, $"no win; last search: {string.Join("; ", tree.LastSearch.Select(x => $"{x.Move} {x.Visits} {x.WinChance:F2}"))}");
    }

    [Fact]
    public void TheFlatSearchChoosesTheModeThatWins()
    {
        var search = new SearchAgent(new LastMode(), new SearchOptions(Rollouts: 16, Seed: 7, Parallelism: 1, RolloutPolicy: _ => new LastMode()));
        var game = GameExtensions.Started(
            Cards.DeckOf("A", (Cards.Named("Boros Charm"), 1), (Cards.Basic("Mountain"), 10), (Cards.Basic("Plains"), 9)),
            Cards.DeckOf("B", (Cards.Basic("Forest"), 20)), search, new PassiveAgent());
        var them = new PlayerId(1);
        if (game.Find("Boros Charm", Zone.Hand) is null)
            game.MoveToZone(game.Find("Boros Charm").Id, Zone.Hand);
        foreach (var name in new[] { "Mountain", "Plains" })
            game.MoveToZone(game.State.Player(Me).Library.Select(game.State.Object).First(x => x.Card.Name == name).Id, Zone.Battlefield, Me);
        game.Emit(new LifeChanged(them, -16, "test"));

        game.Run(maxTurns: 1);

        Assert.True(game.State.Winner == Me, $"no win; last search: {string.Join("; ", search.LastSearch.Select(x => $"{x.Plan} {x.Rollouts} {x.WinChance:F2}"))}");
    }
}
