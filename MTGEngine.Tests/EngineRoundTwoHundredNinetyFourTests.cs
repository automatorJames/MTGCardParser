using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and ninety-four (override batch 183):
/// Time Vault; Alpine Moon; Devastating Mastery; Kiora of Salt and Sand;
/// Grifter's Blade; and Bronze Cudgels.
/// </summary>
public sealed class EngineRoundTwoHundredNinetyFourTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, Func<ChooseOne, int> pick = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne one => new DecisionResponse(pick is not null ? pick(one) : 0),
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
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 10));
    }

    // ---- 1. Time Vault ----

    [Fact]
    public void TimeVaultSkipsTurnToUntapWhenTapped()
    {
        var game = Started(new EagerAgent(yes: true));
        var vault = Put(game, Cards.Named("Time Vault"), 0);
        Assert.True(game.State.Object(vault).Tapped);

        var turnBefore = game.State.Turn;
        var handBefore = game.State.Player(P0).Hand.Count;
        game.PlayTurn(P0);

        Assert.Equal(turnBefore, game.State.Turn);
        Assert.Equal(handBefore, game.State.Player(P0).Hand.Count);
        Assert.False(game.State.Object(vault).Tapped);
    }

    // ---- 2. Alpine Moon ----

    [Fact]
    public void AlpineMoonStripsLandTypesAndAbilitiesAndGrantsAnyColorMana()
    {
        var game = Started(new EagerAgent(pick: one =>
        {
            var idx = one.Options.FindIndex(o => o.Equals("Stomping Ground", StringComparison.OrdinalIgnoreCase));
            return idx >= 0 ? idx : 0;
        }));
        var dual = new CardDefinition("Stomping Ground", ManaCost.Parse(""), [], ["Land"], ["Mountain", "Forest"], null, null, null,
            [new ActivatedAbility([new TapSelf()], new Draw(new PlayerSelector(PlayerKind.You), new Fixed(1)))], [], []);
        var oppLand = Put(game, dual, 1);
        Put(game, Cards.Named("Alpine Moon"), 0);

        var stats = Characteristics.Of(game.State, game.State.Object(oppLand));
        Assert.DoesNotContain("Mountain", stats.Subtypes);
        Assert.DoesNotContain("Forest", stats.Subtypes);
        Assert.Single(stats.Abilities);
        Assert.True(stats.Abilities[0] is ActivatedAbility { Effect: AddMana });
    }

    // ---- 3. Devastating Mastery ----

    [Fact]
    public void DevastatingMasteryAlternativeCostLetsOpponentBounceUpToTwoNonlands()
    {
        var game = Started(new EagerAgent(yes: true), new EagerAgent(yes: true));
        Flush(game);
        var myBear = Put(game, Cards.Vanilla("My Bear", "{1}{G}", 2, 2), 0);
        var oppA = Put(game, Cards.Vanilla("Opp A", "{1}{G}", 2, 2), 1);
        var oppB = Put(game, Cards.Vanilla("Opp B", "{1}{G}", 2, 2), 1);
        var oppC = Put(game, Cards.Vanilla("Opp C", "{1}{G}", 2, 2), 1);
        var mastery = Put(game, Cards.Named("Devastating Mastery"), 0, Zone.Hand);

        var altCast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == mastery && x.Alternative >= 0);
        game.Take(altCast, P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(myBear).Zone);
        var bounced = new[] { oppA, oppB, oppC }.Count(id => game.State.Object(id).Zone == Zone.Hand);
        var destroyed = new[] { oppA, oppB, oppC }.Count(id => game.State.Object(id).Zone == Zone.Graveyard);
        Assert.Equal(2, bounced);
        Assert.Equal(1, destroyed);
    }

    // ---- 4. Kiora of Salt and Sand ----

    [Fact]
    public void KioraOfSaltAndSandUntapsAndMakesUnblockableAfterLoyaltyActivation()
    {
        var game = Started();
        Put(game, Cards.Named("Kiora of Salt and Sand"), 0);
        var pw = Put(game, new CardDefinition("Walker", ManaCost.Parse("{2}{U}"), ["Legendary"], ["Planeswalker"], ["Jace"], null, null, 3,
            [new LoyaltyAbility(new Fixed(1), new GainLife(new PlayerSelector(PlayerKind.You), new Fixed(1)))], [], [Color.Blue]), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);

        var loyalty = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == pw);
        game.Take(loyalty, P0);
        Settle(game);

        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new Tapped(bear));
        game.Emit(new AttackersDeclared(P0, [bear]));
        Settle(game);

        Assert.False(game.State.Object(bear).Tapped);
        Assert.True(Characteristics.Of(game.State, game.State.Object(bear)).Cant("BeBlocked"));
    }

    // ---- 5. Grifter's Blade ----

    [Fact]
    public void GriftersBladeEntersAttachedToCreatureYouControl()
    {
        var game = Started();
        Flush(game);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var blade = Put(game, Cards.Named("Grifter's Blade"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == blade), P0);
        Settle(game);

        Assert.Equal(bear, game.State.Object(blade).AttachedTo);
        var stats = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.Equal(3, stats.Power);
        Assert.Equal(3, stats.Toughness);
    }

    // ---- 6. Bronze Cudgels ----

    [Fact]
    public void BronzeCudgelsPumpsByTimesAbilityResolvedThisTurn()
    {
        var game = Started();
        Flush(game);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var cudgels = Put(game, Cards.Named("Bronze Cudgels"), 0);
        game.Emit(new Attached(cudgels, bear));

        // 1st resolution: +1/+0 -> 3/2
        var act1 = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == cudgels && !x.Text.Contains("Equip", StringComparison.OrdinalIgnoreCase));
        game.Take(act1, P0);
        Settle(game);
        Assert.Equal(3, Characteristics.Of(game.State, game.State.Object(bear)).Power);

        // 2nd resolution: +2/+0 -> 5/2
        var act2 = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == cudgels && !x.Text.Contains("Equip", StringComparison.OrdinalIgnoreCase));
        game.Take(act2, P0);
        Settle(game);
        Assert.Equal(5, Characteristics.Of(game.State, game.State.Object(bear)).Power);
    }
}
