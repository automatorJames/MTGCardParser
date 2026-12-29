using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>Which of two of the opponent's creatures is the better one to aim at, where that is beyond doubt (<see cref="BetterTargets"/>), and that the search bot takes it.</summary>
public sealed class BotTargetTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static CardDefinition Named(string name) => name is "Forest" or "Plains" or "Island" or "Swamp" or "Mountain" ? Cards.Basic(name) : Cards.Named(name);

    static ObjectId Put(Game game, string card, PlayerId owner, Core.Zone zone = Core.Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Named(card), owner, owner, Core.Zone.Hand)));
        if (zone != Core.Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    /// <summary>The first player's third turn, with empty hands but for one card and with so many lands of each kind it may need.</summary>
    static Game Board(IDecisionMaker first, string hand, int lands = 2, int plains = 0)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 40));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Hand.ToList())
                game.MoveToZone(card, Core.Zone.Library);
        for (var n = 0; n < lands; n++)
            foreach (var land in new[] { "Mountain", "Swamp", "Island" })
                Put(game, land, P0);
        for (var n = 0; n < plains; n++)
            Put(game, "Plains", P0);
        Put(game, hand, P0, Core.Zone.Hand);
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        return game;
    }

    /// <summary>A creature as told: "face-down Craw Wurm", "tapped Hill Giant", "Grizzly Bears with a +1/+1 counter", "Hill Giant under Pacifism".</summary>
    static ObjectId Creature(Game game, string told, PlayerId owner)
    {
        var card = told;
        bool Is(string word)
        {
            var is_ = card.Contains(word, StringComparison.Ordinal);
            card = card.Replace(word, "", StringComparison.Ordinal);
            return is_;
        }
        var (down, tapped, big, sheltered, grown, stunned, shield, hurt, held, mine, bat) = (Is("face-down "), Is("tapped "), Is(" with three +1/+1 counters"), Is(" under Sheltered by Ghosts"), Is(" with a +1/+1 counter"), Is(" with a stun counter"), Is(" with a shield counter"), Is(" with 2 damage"), Is(" under Pacifism"), Is("own "), Is(" with a Baseball Bat"));
        owner = mine ? P0 : owner;
        var id = Put(game, card, owner);
        if (down)
        {
            game.Emit(new ChoiceRecorded(id, "Manifested", "true"));
            game.Emit(new TurnedFace(id, FaceDown: true));
        }
        if (tapped)
            game.Emit(new Tapped(id));
        foreach (var (put, kind) in new[] { (grown, "+1/+1"), (stunned, "stun"), (shield, "shield") })
            if (put)
                game.Emit(new CountersChanged(id, kind, 1));
        if (big)
            game.Emit(new CountersChanged(id, "+1/+1", 3));
        if (sheltered)
            game.Emit(new Attached(Put(game, "Sheltered by Ghosts", P1), id));
        if (hurt)
            game.Emit(new DamageDealt(null, TargetRef.Of(id), 2, false));
        if (held)
            game.Emit(new Attached(Put(game, "Pacifism", P0), id));
        if (bat)
            game.Emit(new Attached(Put(game, "Baseball Bat", P1), id));
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static bool Better(string spell, string one, string other)
    {
        var game = Board(null, spell);
        var pair = new[] { one, other }.Select(x => TargetRef.Of(Creature(game, x, P1))).ToImmutableList();
        var card = Named(spell);
        // (What the spell, its arrival or its first door aims at; an aura spell has no slot.)
        var slot = card.IsAura ? null : card.Abilities.SelectMany(NodeWalker.Nodes).OfType<ObjectSelector>().First(x => x.Quantifier == Quantifier.Target);
        var prompt = new ChooseTargets(P0, "Choose a target", pair, 1, 1, game.State.Player(P0).Hand.Single(), slot);
        return BetterTargets.Better(game.State, prompt, pair[0], pair[1]);
    }

    [Theory]
    // The report: of two face down, the one with the counter.
    [InlineData("Vengeful Possession", "face-down Hill Giant with a +1/+1 counter", "face-down Craw Wurm")]
    // (Whatever they are.)
    [InlineData("Murder", "face-down Fear of Lost Teeth with a +1/+1 counter", "face-down Serra Angel")]
    [InlineData("Vengeful Possession", "Craw Wurm", "Hill Giant")]
    // Three damage kills both.
    [InlineData("Scorching Dragonfire", "Inquisitive Glimmer", "Elite Vanguard")]
    [InlineData("Scorching Dragonfire", "Hill Giant", "Grizzly Bears")]
    [InlineData("Murder", "Serra Angel", "Wind Drake")]
    [InlineData("Murder", "Inquisitive Glimmer", "Grizzly Bears")]
    [InlineData("Murder", "Hill Giant", "tapped Hill Giant")]
    [InlineData("Murder", "Hill Giant", "Hill Giant under Pacifism")]
    [InlineData("Murder", "Grizzly Bears with a Baseball Bat", "Grizzly Bears")]
    [InlineData("Murder", "Hill Giant", "Hill Giant with a stun counter")]
    [InlineData("Murder", "Hill Giant with a +1/+1 counter", "Hill Giant")]
    [InlineData("Fear of Immobility", "Craw Wurm", "Hill Giant")]
    [InlineData("Stay Hidden, Stay Silent", "Craw Wurm", "Hill Giant")]
    [InlineData("Unable to Scream", "Craw Wurm", "Hill Giant")]
    [InlineData("Bottomless Pool // Locker Room", "Hill Giant with a +1/+1 counter", "Hill Giant")]
    public void The_better_of_two_targets_is_told_where_it_is_beyond_doubt(string spell, string better, string lesser)
    {
        Assert.True(Better(spell, better, lesser));
        Assert.False(Better(spell, lesser, better));
    }

    [Theory]
    // Alike.
    [InlineData("Murder", "Hill Giant", "Hill Giant")]
    // Each better in something.
    [InlineData("Murder", "Hill Giant", "Wind Drake")]
    [InlineData("Murder", "Craw Wurm", "Inquisitive Glimmer")]
    [InlineData("Murder", "tapped Craw Wurm", "Hill Giant")]
    [InlineData("Murder", "Craw Wurm under Pacifism", "Hill Giant")]
    // The effect doesn't deal with it, or not as well.
    [InlineData("Scorching Dragonfire", "Craw Wurm", "Hill Giant")]
    [InlineData("Murder", "Darksteel Myr with three +1/+1 counters", "Hill Giant")]
    [InlineData("Murder", "Craw Wurm with a shield counter", "Hill Giant")]
    // Ward is to be paid.
    [InlineData("Murder", "Hill Giant under Sheltered by Ghosts", "Hill Giant")]
    // It does something as it dies.
    [InlineData("Murder", "Fear of Lost Teeth with a +1/+1 counter", "Elite Vanguard")]
    // A tap does nothing to what is tapped, and a spell that costs less for a tapped creature isn't the same spell.
    [InlineData("Seized from Slumber", "Craw Wurm", "tapped Hill Giant")]
    // What one face down hides isn't known, neither whether it's more nor that it's less.
    [InlineData("Vengeful Possession", "Hill Giant", "face-down Craw Wurm")]
    [InlineData("Vengeful Possession", "face-down Craw Wurm", "face-down Raging Goblin")]
    // Its abilities taken, the counters stay.
    [InlineData("Unable to Scream", "face-down Hill Giant with a +1/+1 counter", "face-down Craw Wurm")]
    // Back in hand, a card isn't judged by its body.
    [InlineData("Bottomless Pool // Locker Room", "Craw Wurm", "Hill Giant")]
    // Its own creatures.
    [InlineData("Murder", "own Craw Wurm", "own Hill Giant")]
    [InlineData("Murder", "own Craw Wurm", "Hill Giant")]
    [InlineData("Murder", "Craw Wurm", "own Hill Giant")]
    public void Nothing_is_said_where_there_is_doubt(string spell, string one, string other)
    {
        Assert.False(Better(spell, one, other));
        Assert.False(Better(spell, other, one));
    }

    /// <summary>Says how good each play is by the creature it's aimed at, and by the creatures left at the end where that is asked.</summary>
    sealed class Says(Func<GameObject, double> at, Func<GameState, double> left = null) : IPolicy
    {
        public (double Value, double[] Options) Evaluate(SearchAgent search, Game game, PlayerId player, IReadOnlyList<Plan> plans, ImmutableList<LegalAction> actions) =>
            (0.5, [.. plans.Select(x => x.Targets is [{ Object: { } id }, ..] ? at(game.State.Object(id)) : 0.2)]);

        public double Value(GameState state, PlayerId player) => left?.Invoke(state) ?? 0.5;
    }

    // Vengeful Possession took a face-down 2/2 for the turn, 41.4% to 41.3% for the 3/3 beside it.
    [Theory]
    [InlineData(0, 0.01, true), InlineData(16, 0.01, true)]
    // Clearly the better score: what the rollouts see there stands.
    [InlineData(0, 0.05, false), InlineData(16, 0.05, false)]
    public void The_better_creature_is_taken_when_two_score_level(int rollouts, double ahead, bool turned)
    {
        ObjectId? Aimed(bool better, out ObjectId grown)
        {
            var bot = new SearchAgent(new HeuristicAgent(1, restrain: true), new SearchOptions(Rollouts: rollouts, Horizon: 1, Seed: 1, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s), HoldTricks: true, HoldInstants: true,
                Better: better, Policy: new Says(x => x.CountersOf("+1/+1") > 0 ? 0.5 : 0.5 + ahead), PolicyWeight: 1_000_000));
            var first = new First(bot);
            var game = Board(first, "Vengeful Possession");
            Creature(game, "face-down Elite Vanguard", P1);
            grown = Creature(game, "face-down Hill Giant with a +1/+1 counter", P1);
            game.PlayTurn(P0);
            Assert.Equal(better && turned ? 1 : 0, bot.Stats.Bettered);
            return first.Aimed;
        }
        Assert.NotEqual(Aimed(false, out var three), three);
        Assert.Equal(turned, Aimed(true, out three) == three);
    }

    // Played out by good players on eight deals, the choice went back to the 2/2: the worse of two targets isn't played out against the better one.
    [Theory]
    [InlineData(true), InlineData(false)]
    public void A_worse_target_isnt_played_out_against_the_better_one(bool better)
    {
        var bot = new SearchAgent(new HeuristicAgent(1, restrain: true), new SearchOptions(Rollouts: 16, Horizon: 1, Seed: 1, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s), HoldTricks: true, HoldInstants: true,
            Better: better, Policy: new Says(x => x.CountersOf("+1/+1") > 0 ? 0.5 : 0.51), PolicyWeight: 1_000_000, Strong: new(2, Within: 1, Plans: 9))) { StrongPlayer = s => new HeuristicAgent(s) };
        var first = new First(bot);
        var game = Board(first, "Vengeful Possession");
        var small = Creature(game, "face-down Elite Vanguard", P1);
        var grown = Creature(game, "face-down Hill Giant with a +1/+1 counter", P1);
        game.PlayTurn(P0);
        var aims = first.PlayedOut.SelectMany(x => x.Targets ?? []).Select(x => x.Object).ToList();
        if (better)
            Assert.DoesNotContain(small, aims);
        else
            Assert.True(aims.Contains(small) && aims.Contains(grown));
    }

    // What arrives and exiles something is aimed as it arrives, a choice of its own.
    [Fact]
    public void The_better_creature_goes_when_two_score_level_as_it_arrives()
    {
        string Exiled(bool better)
        {
            bool Gone(GameState state, string card) => state.Objects.Values.Any(x => x.Card.Name == card && x.Zone == Core.Zone.Exile);
            var bot = new SearchAgent(new HeuristicAgent(1, restrain: true), new SearchOptions(Rollouts: 16, Horizon: 1, Seed: 1, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s), HoldTricks: true, HoldInstants: true, Within: true,
                Better: better, Policy: new Says(_ => 0.5, x => Gone(x, "Grizzly Bears") ? 0.6 : Gone(x, "Hill Giant") ? 0.59 : 0.3), PolicyWeight: 0, ValueWeight: 1));
            var game = Board(bot, "Trapped in the Screen", plains: 3);
            foreach (var card in new[] { "Air Elemental", "Grizzly Bears", "Hill Giant" })
                Creature(game, card, P1);
            game.PlayTurn(P0);
            return game.State.Objects.Values.Single(x => x.Zone == Core.Zone.Exile).Card.Name;
        }
        Assert.Equal("Grizzly Bears", Exiled(false));
        Assert.Equal("Hill Giant", Exiled(true));
    }

    /// <summary>What a bot aims at first.</summary>
    sealed class First(SearchAgent inner) : IGameDecisionMaker
    {
        public ObjectId? Aimed { get; private set; }

        /// <summary>The plans of every choice that was played out.</summary>
        public List<Plan> PlayedOut { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision) => inner.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            var response = inner.Decide(game, decision);
            if (decision is ChooseAction && inner.LastPlayedOut is { } played)
                PlayedOut.AddRange(played.Plans.Select(x => x.Plan));
            if (decision is ChooseTargets && response.Targets is [{ Object: { } id }, ..])
                Aimed ??= id;
            return response;
        }
    }
}
