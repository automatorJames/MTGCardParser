using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>What the bot could cast as well once the opponent has blocked waits for that (<see cref="SearchOptions.Blocked"/>).</summary>
public sealed class AfterBlocksTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>The bot, and what it weighed in its declare attackers step with nothing on the stack. With <paramref name="sent"/>, all its creatures attack and nothing is cast before that.</summary>
    sealed class Watched(SearchAgent bot, bool sent) : IGameDecisionMaker
    {
        public List<string> Weighed { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision) => bot.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (sent && game.State.ActivePlayer == P0 && (decision is ChooseAttackers || game.State.Step < Step.DeclareAttackers && decision is ChooseAction { Paying: null }))
                return decision is ChooseAttackers all ? new DecisionResponse(Objects: [.. all.Candidates]) : DecisionResponse.Pass;
            var before = bot.LastSearch;
            var response = bot.Decide(game, decision);
            if (decision is ChooseAction { Paying: null } && game.State is { Step: Step.DeclareAttackers, StackIsEmpty: true, ActivePlayer: var active } && active == P0 && !ReferenceEquals(before, bot.LastSearch) && bot.LastSearch is { } weighed)
                Weighed.AddRange(weighed.Select(x => x.Item1));
            return response;
        }
    }

    static SearchAgent Bot(int seed, bool blocked, bool holdTricks = true, bool heldAuras = false) =>
        new(new HeuristicAgent(seed, restrain: true), new SearchOptions(Rollouts: 8, Horizon: 1, Seed: seed, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s), HoldTricks: holdTricks, HoldInstants: true, SaveTricks: holdTricks, Blocked: blocked, HeldAuras: heldAuras));

    static ObjectId Put(Game game, string card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card is "Forest" or "Plains" or "Island" or "Swamp" ? Cards.Basic(card) : Cards.Named(card), owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    /// <summary>The first player's turn with an attacker, the card in hand and the mana for it; the second player's creatures, untapped, and their life.</summary>
    static (List<string> Weighed, List<Step> Cast, Game Game) Play(SearchAgent bot, string card, string land, int life, string[] mine, params string[] theirs) =>
        Play(bot, new PassiveAgent(), false, card, land, life, mine, theirs);

    static (List<string> Weighed, List<Step> Cast, Game Game) Play(SearchAgent bot, IDecisionMaker other, bool sent, string card, string land, int life, string[] mine, params string[] theirs)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic(land), 40));
        var watched = new Watched(bot, sent);
        var game = GameExtensions.Started(deck, deck, watched, other, 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var held in game.State.Player(player).Hand.ToList())
                game.MoveToZone(held, Zone.Library);
        for (var n = 0; n < 4; n++)
            Put(game, land, P0, Zone.Battlefield);
        foreach (var creature in mine)
            Put(game, creature, P0, Zone.Battlefield);
        foreach (var creature in theirs)
            Put(game, creature, P1, Zone.Battlefield);
        Put(game, card, P0, Zone.Hand);
        if (other is Answering)
        {
            Put(game, "Murder", P1, Zone.Hand);
            for (var n = 0; n < 3; n++)
                Put(game, "Swamp", P1, Zone.Battlefield);
        }
        game.Emit(new LifeChanged(P1, life - 20, "test"));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        var from = game.Log.Count;
        game.PlayTurn(P0);
        var (step, cast) = (Step.Untap, new List<Step>());
        foreach (var e in game.Log.Skip(from))
            if (e is StepBegan began)
                step = began.Step;
            else if (e is SpellCast { Item.Controller: var who } && who == P0)
                cast.Add(step);
        return (watched.Weighed, cast, game);
    }

    static List<(List<string> Weighed, List<Step> Cast, Game Game)> Ten(Func<int, (List<string>, List<Step>, Game)> play) =>
        [.. Enumerable.Range(1, 10).AsParallel().WithDegreeOfParallelism(6).Select(play)];

    // The user's report 162736: the bot attacked, then cast Shardmage's Rescue, an aura with flash, on an attacker before the blocks.
    [Fact]
    public void An_aura_with_flash_waits_for_the_blocks()
    {
        int Early(bool blocked) => Ten(seed => Play(Bot(seed, blocked), new PassiveAgent(), true, "Shardmage's Rescue", "Plains", 12, ["Hill Giant", "Craw Wurm"], "Grizzly Bears", "Hill Giant")).Count(x => x.Cast.Contains(Step.DeclareAttackers) || x.Weighed.Any(w => w.Contains("Rescue")));
        Assert.Equal(0, Early(true));
        Assert.True(Early(false) > 0);
    }

    // Before the attack it's a choice as before, and is held as an instant is only with the switch for it.
    [Fact]
    public void Before_the_attack_an_aura_with_flash_is_held_only_when_asked()
    {
        int Before(bool held) => Ten(seed => Play(Bot(seed, true, heldAuras: held), "Shardmage's Rescue", "Plains", 12, ["Hill Giant", "Craw Wurm"], "Grizzly Bears", "Hill Giant")).Count(x => x.Cast.Any(step => step < Step.DeclareAttackers));
        Assert.Equal(0, Before(true));
        Assert.True(Before(false) > 0);
    }

    // It's still cast for the last points where nothing blocks: there is a choice after the blocks even when there are none.
    [Fact]
    public void What_waits_is_still_cast_for_the_win_when_nothing_blocks() =>
        Assert.All(Ten(seed => Play(Bot(seed, true), new PassiveAgent(), true, "Shardmage's Rescue", "Plains", 4, ["Hill Giant"])), x => Assert.True(x.Game.State.Player(P1).Lost && x.Cast is [Step.DeclareBlockers]));

    // Before the blocks a pump that would win if nothing blocked was taken for the win, whatever stood untapped across the table.
    [Fact]
    public void A_pump_that_wins_only_unblocked_waits_for_the_blocks()
    {
        bool Early(Step step) => step <= Step.DeclareAttackers;
        Assert.DoesNotContain(Ten(seed => Play(Bot(seed, true), new PassiveAgent(), true, "Shardmage's Rescue", "Plains", 4, ["Hill Giant"], "Grizzly Bears")), x => x.Cast.Any(Early));
        Assert.All(Ten(seed => Play(Bot(seed, false), new PassiveAgent(), true, "Shardmage's Rescue", "Plains", 4, ["Hill Giant"], "Grizzly Bears")), x => Assert.Contains(x.Cast, Early));
    }

    // Flying changes what can block, a tapped creature can't: those are weighed before the blocks as they were. What only fills its own hand waits.
    [Theory]
    [InlineData("Jump Scare", "Plains", "Hill Giant", true), InlineData("Giant Growth", "Forest", "Hill Giant", false)]
    [InlineData("Floodpits Drowner", "Island", "Hill Giant", true)]
    [InlineData("Shardmage's Rescue", "Plains", "Entity Tracker", false)] // draws a card, as good after the blocks (a user's report, of Cache Grab)
    public void What_changes_the_blocks_or_sets_something_off_is_weighed_before_them(string card, string land, string attacker, bool weighed)
    {
        string[] mine = attacker == "Hill Giant" ? ["Hill Giant"] : ["Hill Giant", attacker];
        Assert.Equal(weighed, Ten(seed => Play(Bot(seed, true, holdTricks: false), new PassiveAgent(), true, card, land, 12, mine, "Grizzly Bears")).Any(x => x.Weighed.Any(w => w.Contains(card.Split(' ')[0]))));
        Assert.Contains(Ten(seed => Play(Bot(seed, false, holdTricks: false), new PassiveAgent(), true, card, land, 12, mine, "Grizzly Bears")), x => x.Weighed.Any(w => w.Contains(card.Split(' ')[0])));
    }

    /// <summary>Casts Murder on the attacker as the attack is declared.</summary>
    sealed class Answering : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();
        readonly HeuristicAgent _aims = new(1);

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseAction { Paying: null } action when state.Step == Step.DeclareAttackers && state.StackIsEmpty && action.Options.FindIndex(x => x is CastSpell) is var murder and >= 0 => DecisionResponse.Choose(murder),
            ChooseTargets or ChooseAction { Paying: not null } => _aims.Decide(state, decision),
            _ => _rest.Decide(state, decision),
        };
    }

    [Fact]
    public void What_answers_the_stack_doesnt_wait()
    {
        var games = Ten(seed => Play(Bot(seed, true), new Answering(), true, "Shardmage's Rescue", "Plains", 12, ["Hill Giant"]));
        Assert.All(games, x => Assert.Contains(x.Game.Log, e => e is SpellCast { Item.Controller: var who } && who == P1));
        Assert.All(games, x => Assert.Equal([Step.DeclareAttackers], x.Cast));
    }
}
