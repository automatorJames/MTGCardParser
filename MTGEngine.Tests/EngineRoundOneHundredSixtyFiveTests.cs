using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and sixty-five: override batch 74 — keywords shared and counted across the creatures you
/// control, and a coin flipped by each player.
/// </summary>
public sealed class EngineRoundOneHundredSixtyFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the first option; passes priority.</summary>
    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static int OnBattlefield(Game game, string name) => game.State.Battlefield.Count(x => x.Card.Name == name || x.Card.Subtypes.Contains(name));

    static bool Has(Game game, ObjectId id, string keyword) => Characteristics.Of(game.State, game.State.Object(id)).HasKeyword(keyword);

    [Fact]
    public void OdricLunarchMarshalSharesTheKeywordsItsTeamHas()
    {
        // Serra Angel has flying and vigilance: the bear gains both at the beginning of combat, and nothing else.
        var game = Started();
        Put(game, Cards.Named("Odric, Lunarch Marshal"), 0);
        Put(game, Cards.Named("Serra Angel"), 0);
        var bear = Put(game, Bear(), 0);
        var theirs = Put(game, Bear("Their Bear"), 1);

        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);

        Assert.True(Has(game, bear, "Flying"));
        Assert.True(Has(game, bear, "Vigilance"));
        Assert.False(Has(game, bear, "Trample"));
        Assert.False(Has(game, theirs, "Flying"));
    }

    [Fact]
    public void OdricBloodCursedCountsEachKeywordOnce()
    {
        // Serra Angel (flying, vigilance), Wind Drake (flying), Vampire Nighthawk (flying, deathtouch, lifelink): four keywords.
        var game = Started();
        Put(game, Cards.Named("Serra Angel"), 0);
        Put(game, Cards.Named("Wind Drake"), 0);
        Put(game, Cards.Named("Vampire Nighthawk"), 0);

        Put(game, Cards.Named("Odric, Blood-Cursed"), 0);
        Settle(game);

        Assert.Equal(4, game.State.Battlefield.Count(x => x.IsToken && x.Card.Name == "Blood"));
    }

    [Fact]
    public void GoblinAssassinHasEachPlayerWhoLosesTheFlipSacrificeACreature()
    {
        var outcomes = new HashSet<int>();
        for (var seed = 1; seed <= 30; seed++)
        {
            var game = Game.Start([Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30))], [new EagerAgent(), new EagerAgent(false)], seed: seed, handSize: 0, shuffle: false);
            game.Emit(new StepBegan(Step.Main1, P0));
            Put(game, Bear("Our Bear"), 0);
            var theirs = Put(game, Bear("Their Bear"), 1);
            var before = game.Log.Count;

            Put(game, Cards.Named("Goblin Assassin"), 0);
            Settle(game);

            var lost = game.Log.Skip(before).OfType<MTGEngine.Core.ChoiceMade>().Where(x => x.Prompt == "flip" && x.Choice == "tails").Select(x => x.Player).ToList();
            Assert.Equal(lost.Contains(P1), Where(game, theirs) == Zone.Graveyard);
            Assert.Equal(lost.Contains(P0) ? 1 : 2, game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.Types.Contains("Creature")));
            outcomes.Add(lost.Count);
        }
        Assert.Equal([0, 1, 2], outcomes.Order());
    }
}
