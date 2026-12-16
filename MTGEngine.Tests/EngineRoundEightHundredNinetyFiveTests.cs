using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and ninety-five, from a live-playtest report: a player's triggered abilities that
/// triggered together went on the stack in the order the engine noticed them, with no choice. 603.3b: the active
/// player puts theirs on the stack in any order they choose, then the other player theirs. Each player with two or more
/// that differ is now asked which resolves first, then which next; copies of one ability of the same card aren't.
/// </summary>
public sealed class EngineRoundEightHundredNinetyFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Answers the trigger-order question with <paramref name="order"/> (or the first option), and remembers what it was offered.</summary>
    sealed class Orderer(Func<ChooseOne, int> order = null) : IDecisionMaker
    {
        public List<ChooseOne> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseOne one when one.Prompt == Game.TriggerOrderPrompt:
                    Asked.Add(one);
                    return DecisionResponse.Choose(order?.Invoke(one) ?? 0);
                case ChooseTargets targets:
                    return DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1)));
                case YesNo:
                    return new DecisionResponse(Yes: true);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first, IDecisionMaker second)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), first, second, 0);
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

    /// <summary>The sources of the triggered abilities in the order they resolved, from the log.</summary>
    static List<string> ResolvedFrom(Game game, int since)
    {
        var items = game.Log.Skip(since).OfType<Triggered>().ToDictionary(x => x.Item.Id, x => x.Item.Description);
        return game.Log.Skip(since).OfType<Resolved>().Where(x => items.ContainsKey(x.StackId)).Select(x => items[x.StackId]).ToList();
    }

    /// <summary>Gremlin Tamer and Erratic Apparition (both Eerie) on P0's side, then an enchantment entering: two different triggers at once.</summary>
    static (Game Game, Orderer Me, int Since) Eerie(Func<ChooseOne, int> order = null, bool twoTamers = false)
    {
        var me = new Orderer(order);
        var game = Started(me, new Orderer());
        Put(game, Cards.Named("Gremlin Tamer"), P0);
        Put(game, twoTamers ? Cards.Named("Gremlin Tamer") : Cards.Named("Erratic Apparition"), P0);
        Settle(game);
        var since = game.Log.Count;
        Put(game, Cards.Named("Fear of Surveillance"), P0);
        Settle(game);
        return (game, me, since);
    }

    [Fact]
    public void The_controller_chooses_which_of_its_triggers_resolves_first()
    {
        var (game, me, since) = Eerie(one => one.Options.FindIndex(x => x.StartsWith("Erratic Apparition", StringComparison.Ordinal)));
        var asked = Assert.Single(me.Asked);
        Assert.Equal(P0, asked.Player);
        Assert.Equal(2, asked.Options.Count);
        Assert.Contains(asked.Options, x => x.StartsWith("Gremlin Tamer", StringComparison.Ordinal));
        Assert.Equal(["Erratic Apparition trigger", "Gremlin Tamer trigger"], ResolvedFrom(game, since));
    }

    [Fact]
    public void The_other_choice_resolves_the_other_first()
    {
        var (game, _, since) = Eerie(one => one.Options.FindIndex(x => x.StartsWith("Gremlin Tamer", StringComparison.Ordinal)));
        Assert.Equal(["Gremlin Tamer trigger", "Erratic Apparition trigger"], ResolvedFrom(game, since));
    }

    [Fact]
    public void Copies_of_one_ability_arent_asked_about()
    {
        var (game, me, since) = Eerie(twoTamers: true);
        Assert.Empty(me.Asked);
        Assert.Equal(2, ResolvedFrom(game, since).Count);
    }

    [Fact]
    public void A_lone_trigger_isnt_asked_about()
    {
        var me = new Orderer();
        var game = Started(me, new Orderer());
        Put(game, Cards.Named("Gremlin Tamer"), P0);
        Settle(game);
        Put(game, Cards.Named("Fear of Surveillance"), P0);
        Settle(game);
        Assert.Empty(me.Asked);
    }

    [Fact]
    public void Each_player_orders_only_their_own_and_the_active_players_go_on_the_stack_first()
    {
        // Both players control a Gremlin Tamer and an Erratic Apparition; an enchantment entering on each side at once
        // ("whenever an enchantment you control enters") triggers two abilities for each player.
        var me = new Orderer();
        var them = new Orderer();
        var game = Started(me, them);
        foreach (var player in (PlayerId[])[P0, P1])
        {
            Put(game, Cards.Named("Gremlin Tamer"), player);
            Put(game, Cards.Named("Erratic Apparition"), player);
        }
        Settle(game);
        var since = game.Log.Count;
        var mine = Put(game, Cards.Named("Fear of Surveillance"), P0);
        var theirs = Put(game, Cards.Named("Fear of Surveillance"), P1);
        Settle(game);
        Assert.Equal(P0, Assert.Single(me.Asked).Player);
        Assert.Equal(P1, Assert.Single(them.Asked).Player);
        // APNAP: the active player's go on the stack first, so the other player's resolve first.
        var controllers = game.Log.Skip(since).OfType<Triggered>().Select(x => x.Item.Controller).ToList();
        Assert.Equal([P0, P0, P1, P1], controllers);
        _ = (mine, theirs);
    }

    [Fact]
    public void The_heuristic_bot_keeps_the_order_they_triggered_in()
    {
        var bot = new HeuristicAgent(1);
        var asked = new ChooseOne(P0, Game.TriggerOrderPrompt, ["Gremlin Tamer", "Erratic Apparition"]);
        var game = Started(new Orderer(), new Orderer());
        // The last noticed resolves first: the order the engine stacked them in before players were asked.
        Assert.Equal(1, bot.Decide(game.State, asked).Index);
    }
}
