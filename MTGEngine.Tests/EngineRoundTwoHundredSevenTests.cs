using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and seven: override batch 103, what mana does to the creature spell it is spent on.
/// </summary>
public sealed class EngineRoundTwoHundredSevenTests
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

    static void Activate(Game game, ObjectId source) =>
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);

    static ObjectId CastAndSettle(Game game, CardDefinition card)
    {
        var id = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == id), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, id));
        return id;
    }

    static bool Hasty(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).HasKeyword("Haste");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HallOfTheBanditLordGivesHasteToTheCreatureItsManaIsSpentOn(bool hall)
    {
        var game = Started();
        var land = Put(game, Cards.Named("Hall of the Bandit Lord"), 0);
        game.Emit(new Untapped(land));
        Put(game, Cards.Basic("Forest"), 0);
        if (hall)
            Activate(game, land);
        else
            Put(game, Cards.Basic("Forest"), 0);

        var bear = CastAndSettle(game, Bear());

        Assert.Equal(hall, Hasty(game, bear));
    }

    [Fact]
    public void GeneratorServantGivesHasteToTheCreatureAnyOfItsManaIsSpentOn()
    {
        var game = Started();
        var servant = Put(game, Cards.Named("Generator Servant"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Activate(game, servant);

        var bear = CastAndSettle(game, Bear());

        Assert.True(Hasty(game, bear));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void GuildmagesForumAddsACounterToAMulticoloredCreatureOnly(bool gold, int counters)
    {
        var game = Started();
        var forum = Put(game, Cards.Named("Guildmages' Forum"), 0);
        Put(game, Cards.Basic("Plains"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Activate(game, forum);

        var creature = CastAndSettle(game, gold ? Cards.Vanilla("Gold", "{G}{W}", 2, 2) : Cards.Vanilla("Green", "{1}{G}", 2, 2));

        Assert.Equal(counters, game.State.Object(creature).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CarnelianOrbTappedAsADragonIsCastGivesItHaste(bool dragon)
    {
        var game = Started();
        Put(game, Cards.Named("Carnelian Orb of Dragonkind"), 0);
        var card = Cards.Vanilla(dragon ? "Dragon" : "Goblin", "{R}", 1, 1) with { Subtypes = [dragon ? "Dragon" : "Goblin"] };

        var creature = CastAndSettle(game, card);

        Assert.Equal(dragon, Hasty(game, creature));
    }
}
