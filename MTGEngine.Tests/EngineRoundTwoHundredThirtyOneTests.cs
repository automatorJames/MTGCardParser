using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and thirty-one: becoming crewed, and blue mana symbols in a spell cast (override batch 126).
/// </summary>
public sealed class EngineRoundTwoHundredThirtyOneTests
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

    static void Lands(Game game, string name, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(name), 0);
    }

    [Fact]
    public void MobilizerMechAnimatesAnotherVehicleOnceWhenCrewedByTwoCreatures()
    {
        var game = Started();
        var mech = Put(game, Cards.Named("Mobilizer Mech"), 0);
        var copter = Put(game, Cards.Named("Smuggler's Copter"), 0);
        Put(game, Bear("One"), 0);
        Put(game, Bear("Two"), 0);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mech), P0);
        Settle(game);

        Assert.Equal(1, game.Log.OfType<BecameCrewed>().Count(x => x.Vehicle == mech));
        Assert.Equal(1, game.Log.OfType<Triggered>().Count(x => x.Item.Source == mech));
        Assert.True(Characteristics.Of(game.State, game.State.Object(mech)).IsCreature);
        Assert.True(Characteristics.Of(game.State, game.State.Object(copter)).IsCreature);
    }

    [Fact]
    public void NamorCreatesAMerfolkForEachBlueSymbolOfANoncreatureSpell()
    {
        var game = Started();
        Put(game, Cards.Named("Namor the Sub-Mariner"), 0);
        Lands(game, "Island", 5);
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Hand);
        var counterspell = Put(game, Cards.Named("Counterspell"), 0, Zone.Hand);
        Settle(game);

        // Divination ({2}{u}) makes one; Counterspell ({u}{u}), countering it, two more.
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == divination), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack(1);
        Assert.Equal(1, game.State.Battlefield.Count(x => x.IsToken && x.Card.Subtypes.Contains("Merfolk")));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == counterspell), P0);
        Settle(game);

        Assert.Equal(3, game.State.Battlefield.Count(x => x.IsToken && x.Card.Subtypes.Contains("Merfolk")));
        Assert.Equal(Zone.Graveyard, game.State.Object(divination).Zone);
    }

    [Fact]
    public void NamorDoesntTriggerForASpellWithNoBlueSymbols()
    {
        var game = Started();
        var namor = Put(game, Cards.Named("Namor the Sub-Mariner"), 0);
        Lands(game, "Forest", 1);
        var growth = Put(game, Cards.Named("Giant Growth"), 0, Zone.Hand);
        Put(game, Bear(), 0);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == growth), P0);
        Settle(game);

        Assert.DoesNotContain(game.Log.OfType<Triggered>(), x => x.Item.Source == namor);
        Assert.DoesNotContain(game.State.Battlefield, x => x.IsToken);
    }
}
