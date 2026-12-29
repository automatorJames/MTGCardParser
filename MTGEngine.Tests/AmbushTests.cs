using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>A creature that can be cast at instant speed waits, on the opponent's turn, till the attackers are declared: for the bot's own choice (<see cref="SearchOptions.Lurks"/>) and for its rollouts' player (<see cref="Ambush"/>).</summary>
public sealed class AmbushTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>Casts what it can in its first main phase and attacks with everything.</summary>
    sealed class Attacking : IDecisionMaker
    {
        readonly HeuristicAgent _rest = new(1);

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseAction { Paying: null } action => action.Options.FindIndex(x => x is CastSpell) is var spell and >= 0 && state.StackIsEmpty && state.Step == Step.Main1 && state.ActivePlayer == action.Player ? DecisionResponse.Choose(spell) : DecisionResponse.Pass,
            ChooseAttackers attackers => new DecisionResponse(Objects: [.. attackers.Candidates]),
            _ => _rest.Decide(state, decision),
        };
    }

    /// <summary>Does nothing, and keeps the position after the attackers are declared.</summary>
    sealed class Watching : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();
        public GameState Attack { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (state.Step == Step.DeclareAttackers && decision is ChooseAction)
                Attack ??= state;
            return _rest.Decide(state, decision);
        }
    }

    static SearchAgent Bot(int seed, bool lurks = true, bool ambush = false) =>
        new(new HeuristicAgent(seed, restrain: true), new SearchOptions(Rollouts: 16, Horizon: 1, Seed: seed, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s, ambush: ambush), HoldTricks: true, HoldInstants: true, Lurks: lurks));

    static CardDefinition Named(string name) => name is "Forest" or "Plains" or "Island" or "Swamp" or "Mountain" ? Cards.Basic(name) : Cards.Named(name);

    static ObjectId Put(Game game, string card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Named(card), owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    /// <summary>The first player's turn, its attackers ready and so many of its lands; the second player, whose turn it isn't, holds the card with the mana for it.</summary>
    static Game Board(IDecisionMaker second, string held, string land, int lands, int life, string[] attackers, string cast = null, string castLand = "Swamp", params string[] own)
    {
        var colors = land.Split('+');
        var deck = Cards.DeckOf("A", (Cards.Basic(colors[0]), 40));
        var game = GameExtensions.Started(deck, deck, new Attacking(), second, 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Hand.ToList())
                game.MoveToZone(card, Zone.Library);
        for (var n = 0; n < lands; n++)
            Put(game, colors[n % colors.Length], P1, Zone.Battlefield);
        for (var n = 0; n < 3; n++)
            Put(game, castLand, P0, Zone.Battlefield);
        foreach (var attacker in attackers)
            Put(game, attacker, P0, Zone.Battlefield);
        foreach (var creature in own)
            Put(game, creature, P1, Zone.Battlefield);
        Put(game, held, P1, Zone.Hand);
        if (cast is not null)
            Put(game, cast, P0, Zone.Hand);
        if (life < 20)
            game.Emit(new LifeChanged(P1, life - 20, "test"));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        return game;
    }

    /// <summary>The step of the turn in which the second player cast its card; null for not at all.</summary>
    static Step? CastAt(Game game)
    {
        var from = game.Log.Count;
        game.PlayTurn(P0);
        Step? now = null;
        foreach (var e in game.Log.Skip(from))
            if (e is StepBegan begun)
                now = begun.Step;
            else if (e is SpellCast cast && cast.Item.Controller == P1)
                return now;
        return null;
    }

    static int Count(int seeds, Func<int, bool> happens) => Enumerable.Range(1, seeds).AsParallel().WithDegreeOfParallelism(6).Count(happens);

    // Appendage Amalgam (3/2, flash) was cast in answer to a creature spell in the opponent's first main phase, and the attack was made around it.
    [Theory]
    [InlineData("Appendage Amalgam", "Swamp"), InlineData("Growing Dread", "Forest+Island"), InlineData("Twist Reality", "Island")]
    public void A_creature_that_blocks_as_well_later_waits_for_the_attack(string held, string land)
    {
        int Early(bool lurks) => Count(10, seed => CastAt(Board(Bot(seed, lurks), held, land, 3, 12, ["Goblin Piker", "Hill Giant"], held == "Twist Reality" ? null : "Goblin Piker", "Mountain")) < Step.DeclareAttackers);
        Assert.Equal(0, Early(true));
        if (held == "Appendage Amalgam")
            Assert.InRange(Early(false), 1, 10);
    }

    // What does something at once isn't held back by that rule: a creature given up for an edict, a creature tapped before it attacks, a card that would be discarded.
    [Theory]
    [InlineData("Appendage Amalgam", "Swamp", "Diabolic Edict"), InlineData("Floodpits Drowner", "Island", "Goblin Piker"), InlineData("Appendage Amalgam", "Swamp", "Mind Rot")]
    public void What_gains_something_now_is_weighed_now(string held, string land, string cast)
    {
        var bot = Bot(1);
        CastAt(Board(bot, held, land, 3, 12, held == "Floodpits Drowner" ? ["Hill Giant"] : [], cast, cast == "Goblin Piker" ? "Mountain" : "Swamp", "Craw Wurm"));
        Assert.Equal(0, bot.Stats.Lurked);
    }

    // The rollouts' player: a block that kills, one that lives, one that keeps it alive (without, it is dead by the end of the turn); else at the end of the turn, as without.
    [Theory]
    [InlineData("Appendage Amalgam", "Swamp", 20, "Raging Goblin", Step.DeclareAttackers), InlineData("Appendage Amalgam", "Swamp", 20, "Craw Wurm", Step.End), InlineData("Appendage Amalgam", "Swamp", 6, "Craw Wurm", Step.DeclareAttackers)]
    [InlineData("Appendage Amalgam", "Swamp", 20, "Storm Crow", Step.End), InlineData("Twist Reality", "Island", 20, "Raging Goblin", Step.DeclareAttackers), InlineData("Growing Dread", "Forest+Island", 20, "Raging Goblin", Step.DeclareAttackers)]
    public void The_rollouts_player_casts_a_blocker_once_the_attack_is_made(string held, string land, int life, string attacker, Step at)
    {
        Assert.Equal(10, Count(10, seed => CastAt(Board(new HeuristicAgent(seed, instantChance: 0, ambush: true), held, land, 3, life, [attacker])) == at));
        Assert.Equal(10, Count(10, seed => CastAt(Board(new HeuristicAgent(seed, instantChance: 0), held, land, 3, life, [attacker])) == (life == 6 ? null : Step.End)));
    }

    // "When it dies this turn, manifest dread" (Turn Inside Out) brings no blocker now.
    [Fact]
    public void Only_what_is_there_to_block_is_an_ambush()
    {
        var watching = new Watching();
        var game = Board(watching, "Turn Inside Out", "Mountain", 3, 20, ["Raging Goblin"]);
        var cards = new[] { "Appendage Amalgam", "Twist Reality", "Growing Dread", "Lightning Bolt" }.Select(x => (Name: x, Id: Put(game, x, P1, Zone.Hand))).Prepend(("Turn Inside Out", game.State.Player(P1).Hand[0])).ToList();
        game.PlayTurn(P0);
        Assert.Contains(watching.Attack.Battlefield, x => x.Attacking);
        Assert.Equal([0, 2, 2, 2, 0], cards.Select(x => Ambush.Worth(watching.Attack, P1, x.Item2, Named(x.Item1))));
    }
}
