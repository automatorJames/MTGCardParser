using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and sixty-eight: a card put into your hand from your graveyard, a return at the beginning of
/// the declare attackers step, and a creature attacking a player alone.
/// </summary>
public sealed class EngineRoundOneHundredSixtyEightTests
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

    /// <summary>Never attacks, never blocks.</summary>
    sealed class Bystander : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseAttackers => DecisionResponse.Of(ImmutableList<ObjectId>.Empty),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(Blocks: []),
        };
    }

    [Theory]
    [InlineData(Zone.Hand, 22)]
    [InlineData(Zone.Exile, 20)]
    public void GolgariBrownscaleGainsLifeWhenPutIntoYourHandFromYourGraveyard(Zone to, int life)
    {
        var game = Started();
        var scale = Put(game, Cards.Named("Golgari Brownscale"), 0, Zone.Graveyard);

        game.Emit(new ZoneMoved(scale, Zone.Graveyard, to, P0));
        Settle(game);

        Assert.Equal(life, game.State.Player(P0).Life);
    }

    [Fact]
    public void MeanderingTowershellReturnsAttackingOnYourNextTurn()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Bystander(), new Bystander(), 0);
        var shell = Put(game, Cards.Named("Meandering Towershell"), 0);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [shell]));
        Settle(game);
        Assert.Equal(Zone.Exile, Where(game, shell));

        game.PlayTurn(P1);
        game.PlayTurn(P0);

        var back = game.State.Battlefield.Single(x => x.Card.Name == "Meandering Towershell");
        Assert.True(back.Tapped);
        Assert.True(back.Attacking || game.Log.OfType<EnteredAttacking>().Any(x => x.Object == back.Id));
        Assert.Equal(15, game.State.Player(P1).Life);
    }

    [Fact]
    public void PreeminentCaptainPutsASoldierOntoTheBattlefieldAttacking()
    {
        // Found on the way: "put … onto the battlefield tapped and attacking" put it there tapped but never attacking.
        var game = Started();
        var captain = Put(game, Cards.Named("Preeminent Captain"), 0);
        var soldier = Put(game, Cards.Vanilla("Footsoldier", "{W}", 2, 1, "Soldier"), 0, Zone.Hand);

        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [captain]));
        Settle(game);

        var arrived = game.State.Object(soldier);
        Assert.Equal(Zone.Battlefield, arrived.Zone);
        Assert.True(arrived.Tapped);
        Assert.True(arrived.Attacking);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void YurikoGivesALoneAttackerDoubleStrike(int attackers, bool doubled)
    {
        var game = Started();
        Put(game, Cards.Named("Yuriko, Blade of the Mighty"), 0);
        var bear = Put(game, Bear(), 0);
        List<ObjectId> attacking = [bear];
        if (attackers == 2)
            attacking.Add(Put(game, Bear("Other Bear"), 0));

        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [.. attacking]));
        Settle(game);

        Assert.Equal(doubled, Characteristics.Of(game.State, game.State.Object(bear)).HasKeyword("DoubleStrike"));
    }
}
