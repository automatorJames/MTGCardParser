using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>
/// Plays the duel service's bot never weighed, so that no thinking could find them (the games against Opus of 25 December): each a state in which the play
/// must be among the plans and, with the switch off, isn't.
/// </summary>
public sealed class BotListedPlansTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static CardDefinition Named(string name) => name is "Forest" or "Plains" or "Island" or "Swamp" or "Mountain" ? Cards.Basic(name) : Cards.Named(name);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    /// <summary>A game with empty hands, the first player's third turn, its creatures able to attack.</summary>
    static Game Board(string[] mine, string[] theirs, params string[] hand) => Board(new PassiveAgent(), mine, theirs, hand);

    static Game Board(IDecisionMaker first, string[] mine, string[] theirs, params string[] hand)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Island"), 20), (Cards.Basic("Swamp"), 20));
        var game = GameExtensions.Started(deck, deck, first, new PassiveAgent(), 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Hand.ToList())
                game.MoveToZone(card, Zone.Library);
        foreach (var (card, owner, zone) in mine.Select(x => (x, P0, Zone.Battlefield)).Concat(theirs.Select(x => (x, P1, Zone.Battlefield))).Concat(hand.Select(x => (x, P0, Zone.Hand))))
            Put(game, Named(card), owner, zone);
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        return game;
    }

    static ObjectId The(Game game, string name) => game.State.Objects.Values.First(x => x.Card.Name.StartsWith(name, StringComparison.Ordinal)).Id;

    /// <summary>The names of what each attack plan sends.</summary>
    static List<string> Attacks(Game game, bool tappers) =>
        CombatPlans.Attacks(game.State, P0, tappers: tappers).Select(x => string.Join(" + ", x.Select(id => game.State.Object(id).Card.Name).Order(StringComparer.Ordinal))).ToList();

    // Twitching Doll, a 2/2 that taps for a mana and once for tokens, stayed home turn after turn, though its power had grown: neither it nor it with another was weighed.
    // 072437-68b7b45bc6 T9: only the face-down 2/2, or nothing.
    [Fact]
    public void A_creature_that_taps_for_something_is_among_the_attacks_where_two_blockers_could_kill_it()
    {
        var game = Board(["Prodigal Sorcerer", "Hill Giant"], ["Raging Goblin", "Raging Goblin"]);
        Assert.DoesNotContain(Attacks(game, tappers: false), x => x.Contains("Prodigal Sorcerer"));
        Assert.Contains("Prodigal Sorcerer", Attacks(game, tappers: true));
        Assert.Contains("Hill Giant + Prodigal Sorcerer", Attacks(game, tappers: true));
        Assert.True(CombatPlans.RisksItsTap(game.State, P0, The(game, "Prodigal Sorcerer")));
        // Not where one blocker eats it.
        Assert.DoesNotContain(Attacks(Board(["Prodigal Sorcerer", "Hill Giant"], ["Hill Giant"]), tappers: true), x => x.Contains("Prodigal Sorcerer"));
    }

    // The same turn again: with the opponent's one creature held down by Stay Hidden, Stay Silent, the attack of all three wasn't listed, as it would have left nothing to block that creature with.
    [Fact]
    public void A_creature_that_stays_tapped_doesnt_swing_back()
    {
        var game = Board(["Grizzly Bears"], ["Serra Angel"]);
        var (bears, angel) = (The(game, "Grizzly Bears"), The(game, "Serra Angel"));
        ImmutableHashSet<ObjectId> all = [bears];
        game.Emit(new LifeChanged(P0, 4 - game.State.Player(P0).Life, "test"));
        Assert.True(CombatPlans.DeadOnTheSwingBack(game.State, P0, all, held: true));
        game.Emit(new Tapped(angel));
        // Tapped only: it untaps before it attacks.
        Assert.True(CombatPlans.DeadOnTheSwingBack(game.State, P0, all, held: true));
        game.Emit(new CountersChanged(angel, "stun", 1));
        Assert.False(CombatPlans.DeadOnTheSwingBack(game.State, P0, all, held: true));
        // Nor for the simple player that the look-aheads are played by, who kept a creature home for it.
        Assert.Equal(all, CombatPlans.KeepBlockers(game.State, P0, all));
        Assert.Equal(0, Restraint.Incoming(game.State, P0));
    }

    static List<string> Blocks(Game game, bool spare, params string[] attackers)
    {
        game.Emit(new TurnBegan(4, P1));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [.. attackers.Select(x => The(game, x))]));
        return CombatPlans.Blocks(game.State, P0, spare: spare).Select(x => string.Join(", ", x.Select(b => $"{game.State.Object(b.Blocker).Card.Name} on {game.State.Object(b.Attacker).Card.Name}"))).ToList();
    }

    // 073650 T6, 071907 T22: Innocuous Rat, which leaves a card behind, and a 0/2 with nothing left to it took no blow: nothing else could block, so there was no search.
    [Fact]
    public void A_block_with_a_creature_that_is_little_loss_is_weighed()
    {
        Assert.Equal([""], Blocks(Board(["Innocuous Rat"], ["Hill Giant"]), spare: false, "Hill Giant"));
        Assert.Equal(["", "Innocuous Rat on Hill Giant"], Blocks(Board(["Innocuous Rat"], ["Hill Giant"]), spare: true, "Hill Giant"));
        // One at a time, the cheapest on each attacker.
        var both = Blocks(Board(["Grizzly Bears"], ["Hill Giant", "Serra Angel"]), spare: true, "Hill Giant", "Serra Angel");
        Assert.Contains("Grizzly Bears on Hill Giant", both);
        Assert.DoesNotContain(both, x => x.Contains("Serra Angel"));
        // What is face down may still be turned up.
        var hidden = Board(["Grizzly Bears"], ["Hill Giant"]);
        hidden.Emit(new TurnedFace(The(hidden, "Grizzly Bears"), FaceDown: true));
        Assert.Equal([""], Blocks(hidden, spare: true, "Hill Giant"));
    }

    // Rip, Spawn Hunter and Arabella went on such blocks for a hair's difference: a creature worth keeping needs more of one than a Rat does.
    [Theory]
    [InlineData("Grizzly Bears", "Hill Giant", true)]
    [InlineData("Innocuous Rat", "Hill Giant", false)]
    [InlineData("Grizzly Bears", "Raging Goblin", false)]
    [InlineData("Hill Giant", "Hill Giant", false)]
    public void What_a_block_spends(string blocker, string attacker, bool spends)
    {
        var game = Board([blocker], [attacker]);
        var (mine, theirs) = (game.State.Battlefield.Single(x => x.Controller == P0).Id, game.State.Battlefield.Single(x => x.Controller == P1).Id);
        Assert.Equal(spends, CombatPlans.Spends(game.State, [(mine, theirs)]));
    }

    // 073508-d7f0806df0 T17: eight lands, Shattered Yard to unlock for five, and an Island kept in hand as the last card.
    [Fact]
    public void The_last_land_is_played_where_the_mana_has_a_use_beside_the_next_draw()
    {
        Game With(int lands, params string[] more)
        {
            var game = Board([.. Enumerable.Repeat("Island", lands), .. more], [], "Island");
            Put(game, Named("Hill Giant"), P0, Zone.Library);
            return game;
        }
        // Hill Giant's four mana and Prodigal Sorcerer's none: six are enough.
        Assert.True(Restraint.HoldLastLand(With(6, "Prodigal Sorcerer").State, P0));
        var room = With(8, "Glassworks // Shattered Yard");
        Assert.False(Restraint.HoldLastLand(room.State, P0));
        Assert.True(Restraint.HoldLastLand(room.State, P0, beside: false));
        Assert.True(Restraint.HoldLastLand(With(12, "Glassworks // Shattered Yard").State, P0));
    }

    // 072335-c2053b830e T8: a Forest was played with Unable to Scream ({U}) and Twist Reality ({1}{U}{U}) in hand and two Islands down.
    [Fact]
    public void The_land_played_is_one_that_pays_for_two_spells_at_once()
    {
        string Land(params string[] hand)
        {
            var game = Board(["Island", "Island", "Forest"], [], [.. hand, "Island", "Forest"]);
            game.Emit(new StepBegan(Step.Main1, P0));
            game.Emit(new PriorityGiven(P0));
            var options = game.LegalActions(P0);
            return Bot().Plans(game, new ChooseAction(P0, options)).Select(p => options[p.Action]).OfType<PlayLand>().Select(x => game.State.Object(x.Card).Card.Name).Single();
        }
        Assert.Equal("Island", Land("Unable to Scream", "Twist Reality"));
        Assert.Equal("Forest", Land("Unable to Scream", "Grizzly Bears", "Grizzly Bears"));
    }

    static SearchAgent Bot(Func<SearchOptions, SearchOptions> with = null)
    {
        var options = new SearchOptions(Rollouts: 8, Horizon: 1, Seed: 1, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s), HoldTricks: true, HoldInstants: true);
        return new SearchAgent(new HeuristicAgent(1, restrain: true), with?.Invoke(options) ?? options);
    }

    /// <summary>The bot, and what it weighed at each choice in its first main phase.</summary>
    sealed class Watched(SearchAgent bot) : IGameDecisionMaker
    {
        public List<string> Weighed { get; } = [];
        public string First { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision) => bot.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            var response = bot.Decide(game, decision);
            if (game.State.Step == Step.Main1 && decision is ChooseAction { Paying: null } choose)
            {
                Weighed.AddRange(bot.LastSearch.Select(x => $"{x.Plan} {x.WinChance:0.00}"));
                if (choose.Options[response.Index] is not PlayLand)
                    First ??= choose.Options[response.Index].ToString();
            }
            return response;
        }
    }

    // 073459-d7f0806df0 T23: with eleven mana it paid six to shuffle away a creature that was held down, and Shattered Yard's five, which with the attack won the game, were gone;
    // the door had waited for the second main phase, and was no rival.
    [Theory]
    [InlineData(5, false, false)]
    [InlineData(5, true, true)]
    // With mana for both there is no choice to make: it waits, as it did.
    [InlineData(9, true, false)]
    public void What_waits_for_the_second_main_phase_is_weighed_against_what_takes_its_mana(int lands, bool putOff, bool weighed)
    {
        var watched = new Watched(Bot(x => x with { PutOff = putOff }));
        var game = Board(watched, [.. Enumerable.Repeat("Mountain", lands), "Hill Giant", "Glassworks // Shattered Yard"], ["Grizzly Bears"], "Raging Goblin");
        game.PlayTurn(P0);
        Assert.Contains(watched.Weighed, x => x.Contains("Raging Goblin"));
        Assert.True(weighed == watched.Weighed.Any(x => x.Contains("Shattered Yard")), string.Join(" / ", watched.Weighed));
        Assert.DoesNotContain("unlock", watched.First);
    }

    // The same turn: what waits keeps its mana through combat. It went on turning a creature face up as combat began, and the end step that would have won the game had nothing in it.
    [Fact]
    public void The_mana_of_what_waits_isnt_spent_in_combat_on_something_worse()
    {
        for (var seed = 1; seed < 4; seed++)
        {
            var watched = new Watched(Bot(x => x with { Seed = seed }));
            // (And the land it draws.)
            var game = Board(watched, ["Mountain", "Mountain", "Mountain", "Island", "Hill Giant", "Stalked Researcher", "Glassworks // Shattered Yard"], ["Serra Angel", "Serra Angel", "Serra Angel"]);
            game.Emit(new TurnedFace(The(game, "Stalked Researcher"), FaceDown: true));
            game.Emit(new LifeChanged(P0, 3 - game.State.Player(P0).Life, "test"));
            game.Emit(new LifeChanged(P1, 1 - game.State.Player(P1).Life, "test"));
            game.PlayTurn(P0);
            Assert.True(game.State.Player(P1).Life <= 0, $"{watched.First}: {string.Join(" / ", watched.Weighed)}");
        }
    }

    // 072604-65c3e76be6 T10: Final Vengeance manifested a creature, and Enduring Courage, which gives each creature that enters haste and +2/+0, was cast after it: four damage less
    // for the same cards. The search weighs one play at a time, and what the rollouts' player does next was seldom the other.
    [Theory]
    [InlineData("Final Vengeance", "Enduring Courage", "Enduring Courage")]
    [InlineData("Enduring Courage", "Final Vengeance", "Enduring Courage")]
    // Nothing on the board tells these two apart by their order: the one chosen stays.
    [InlineData("Grizzly Bears", "Hill Giant", "Grizzly Bears")]
    [InlineData("Hill Giant", "Grizzly Bears", "Hill Giant")]
    public void Of_two_plays_the_one_the_other_profits_from_goes_first(string chosen, string other, string first)
    {
        var bot = Bot();
        var ordering = new Ordering(bot, chosen);
        var game = Board(ordering, ["Mountain", "Mountain", "Mountain", "Forest", "Swamp", "Mountain", "Disturbing Mirth"], ["Bashful Beastie"], chosen, other);
        game.PlayTurn(P0);
        Assert.True(ordering.First.StartsWith($"cast {first}", StringComparison.Ordinal), $"{ordering.First}: {bot.Orders} {bot.LastOrder}");
        Assert.Equal(first != chosen, bot.LastOrder is not null && ordering.First != ordering.Chosen);
    }

    /// <summary>At its first choice of a play, which of its plays the bot begins with where it has chosen one; the rest is passed.</summary>
    sealed class Ordering(SearchAgent bot, string chosen) : IGameDecisionMaker
    {
        readonly HeuristicAgent _otherwise = new(0);
        public string First { get; private set; }
        public string Chosen { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseAction { Paying: null } ? DecisionResponse.Pass : _otherwise.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (First is null && game.State.Step == Step.Main1 && decision is ChooseAction { Paying: null } choose)
            {
                // (Without the land it drew, which would go first either way.)
                var plans = bot.Plans(game, choose).Where(x => choose.Options[x.Action] is not PlayLand).ToList();
                var plan = plans.First(x => x.Describe(game.State, choose.Options).StartsWith($"cast {chosen}", StringComparison.Ordinal));
                (Chosen, First) = (plan.Describe(game.State, choose.Options), bot.FirstOfTwo(game, choose, plan, plans).Describe(game.State, choose.Options));
            }
            return Decide(game.State, decision);
        }
    }
}
