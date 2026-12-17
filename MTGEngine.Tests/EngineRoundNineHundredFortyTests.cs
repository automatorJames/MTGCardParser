using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and forty, from Sonnet subagent playtests with library decks: Biogenic Upgrade's doubling
/// found no "those creatures"; Chandra, Flameshaper's "choose one" of three exiled cards let all three be played; Sidisi,
/// Regent of the Mire's "sacrifice a creature with mana value X" was never offered; Sinister Hideout's surveil was labelled
/// "KeywordAction"; and the bot aimed Biogenic Upgrade at the opponent's creatures.
/// </summary>
public sealed class EngineRoundNineHundredFortyTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Picks the last candidate a choice offers (the first for anything else), so a test can see who chose.</summary>
    sealed class Agent(bool last = false) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when last => DecisionResponse.Of(targets.Candidates.TakeLast(Math.Max(1, targets.Min))),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            ChooseNumber number => new DecisionResponse(Number: number.Max),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (game.State.Object(id) is { Zone: Zone.Battlefield, Tapped: true })
            game.Emit(new Untapped(id));
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), first ?? new Agent(), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Lands(Game game, string basic, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(basic), P0);
    }

    [Fact]
    public void Biogenic_upgrade_doubles_the_counters_it_distributed()
    {
        var game = Started();
        Lands(game, "Forest", 6);
        var bears = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Named("Grizzly Bears"), P0)).ToList();
        var other = Put(game, Cards.Named("Grizzly Bears"), P0);
        game.Emit(new CountersChanged(other, "+1/+1", 1));
        var upgrade = Put(game, Cards.Named("Biogenic Upgrade"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == upgrade), P0);
        Settle(game);
        // Three counters among the three targets, then each target's doubled; the bear that wasn't a target keeps its one.
        Assert.Equal(6, bears.Sum(b => game.State.Object(b).CountersOf("+1/+1")));
        Assert.Equal(1, game.State.Object(other).CountersOf("+1/+1"));
    }

    [Fact]
    public void The_bot_aims_biogenic_upgrade_at_its_own_creatures()
    {
        var game = Started(new HeuristicAgent(1, yesChance: 1));
        Lands(game, "Forest", 6);
        var mine = Put(game, Cards.Named("Grizzly Bears"), P0);
        var theirs = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Named("Grizzly Bears"), P1)).ToList();
        var upgrade = Put(game, Cards.Named("Biogenic Upgrade"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == upgrade), P0);
        Settle(game);
        Assert.True(game.State.Object(mine).CountersOf("+1/+1") > 0);
        Assert.All(theirs, t => Assert.Equal(0, game.State.Object(t).CountersOf("+1/+1")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Chandra_flameshaper_lets_only_the_chosen_card_be_played(bool last)
    {
        var game = Started(new Agent(last));
        var chandra = Put(game, Cards.Named("Chandra, Flameshaper"), P0);
        game.Emit(new CountersChanged(chandra, "loyalty", 5));
        var top = game.State.Player(P0).Library.Take(3).ToList();
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == chandra && x.Text.StartsWith("[+2]", StringComparison.Ordinal)), P0);
        Settle(game);
        Assert.All(top, x => Assert.Equal(Zone.Exile, game.State.Object(x).Zone));
        var playable = game.LegalActions(P0).Where(a => a is PlayLand { Card: var c } && top.Contains(c) || a is CastSpell { Card: var s } && top.Contains(s)).ToList();
        var chosen = last ? top[2] : top[0];
        var played = Assert.Single(playable);
        Assert.Equal(chosen, played is PlayLand land ? land.Card : ((CastSpell)played).Card);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sidisi_returns_a_creature_one_mana_value_above_the_one_sacrificed(bool fits)
    {
        var game = Started();
        var sidisi = Put(game, Cards.Named("Sidisi, Regent of the Mire"), P0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), P0); // mana value 2
        var returning = Put(game, Cards.Named(fits ? "Gray Ogre" : "Serra Angel"), P0, Zone.Graveyard); // 3 or 5
        var ability = game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == sidisi);
        if (!fits)
        {
            // A bear's mana value plus one is three: Serra Angel can't come back, and the ability isn't offered.
            Assert.Null(ability);
            return;
        }
        Assert.NotNull(ability);
        game.Take(ability, P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(returning).Zone);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_filter_lands_black_counts_toward_a_spells_cost(bool islandForTheFilter)
    {
        var game = Started();
        Lands(game, "Swamp", 2);
        Put(game, Cards.Named("Sinister Hideout"), P0);
        Put(game, Cards.Named("Crypt of the Eternals"), P0);
        if (islandForTheFilter)
            Lands(game, "Island", 1);
        var meathook = Put(game, Cards.Named("Meathook Massacre II"), P0, Zone.Hand);
        // {B}{B}{B}{B} with X as 0: two Swamps, the Hideout, and the Crypt's {1}, {T} filter paid by the Island. Without
        // the Island the Crypt can give only its own {C} (or filter itself away), and there's no fourth black.
        Assert.Equal(islandForTheFilter, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == meathook));
    }

    [Fact]
    public void Sinister_hideouts_surveil_is_offered_by_its_text()
    {
        var game = Started();
        var hideout = Put(game, Cards.Named("Sinister Hideout"), P0);
        Lands(game, "Island", 4);
        var surveil = game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == hideout && x.Text.Contains("urveil", StringComparison.Ordinal));
        Assert.DoesNotContain("KeywordAction", surveil.Text);
    }
}
