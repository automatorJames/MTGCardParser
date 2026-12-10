using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and ninety-five (override batch 184):
/// Wail of the Forgotten; We Say Thee Nay!; Etched Host Doombringer;
/// Phyrexian Grimoire; Imperial Mask; and Domri, Chaos Bringer.
/// </summary>
public sealed class EngineRoundTwoHundredNinetyFiveTests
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

    // ---- 1. Wail of the Forgotten ----

    [Fact]
    public void WailOfTheForgottenChoosesMultipleModesWithDescendEight()
    {
        var game = Started();
        Flush(game);
        for (var i = 0; i < 8; i++)
            Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard);
        var oppBear = Put(game, Cards.Vanilla("Opp Bear", "{1}{G}", 2, 2), 1);
        var p1HandBefore = game.State.Player(P1).Hand.Count;
        var wail = Put(game, Cards.Named("Wail of the Forgotten"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == wail), P0);
        Settle(game);

        // Mode 1 bounced oppBear to P1's hand (+1) and Mode 2 made P1 discard 1 (-1) => net hand unchanged, oppBear left battlefield.
        Assert.NotEqual(Zone.Battlefield, game.State.Object(oppBear).Zone);
        Assert.Equal(p1HandBefore, game.State.Player(P1).Hand.Count);
    }

    // ---- 2. We Say Thee Nay! ----

    [Fact]
    public void WeSayTheeNayCountersSpellUnlessFourPaidWithTeamwork()
    {
        var game = Started(new EagerAgent(yes: true), new EagerAgent(yes: true));
        Put(game, Cards.Vanilla("Ally", "{1}{G}", 2, 2), 0);
        var oppSpell = Put(game, Cards.Vanilla("Opp Bear", "{1}{G}", 2, 2), 1, Zone.Hand);
        var counter = Put(game, Cards.Named("We Say Thee Nay!"), 0, Zone.Hand);

        // P1 casts Opp Bear with {3} left over (enough to pay {2}, NOT enough to pay {4}!).
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new ManaAdded(P1, Color.Green, 5));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == oppSpell), P1);

        // P0 responds with We Say Thee Nay! using Teamwork 2 (taps 2/2 Ally), so P1 must pay {4} and can't!
        Flush(game, 0);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == counter), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(oppSpell).Zone);
    }

    // ---- 3. Etched Host Doombringer ----

    [Fact]
    public void EtchedHostDoombringerRemovesThreeDefenseCountersFromOpponentProtectedBattle()
    {
        var game = Started(new EagerAgent(pick: one =>
        {
            var idx = one.Options.FindIndex(o => o.Contains("battle", StringComparison.OrdinalIgnoreCase) || o.Contains("Choose", StringComparison.OrdinalIgnoreCase));
            return idx >= 0 ? idx : one.Options.Count - 1;
        }));
        Flush(game);
        var siege = Put(game, Cards.Named("Invasion of Ravnica // Guildpact Paragon"), 0);
        var defenseBefore = game.State.Object(siege).CountersOf("defense");
        var doombringer = Put(game, Cards.Named("Etched Host Doombringer"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == doombringer), P0);
        Settle(game);

        Assert.Equal(defenseBefore - 3, game.State.Object(siege).CountersOf("defense"));
    }

    // ---- 4. Phyrexian Grimoire ----

    [Fact]
    public void PhyrexianGrimoireExilesOpponentsChoiceOfTopTwoGraveyardAndReturnsOther()
    {
        var game = Started();
        Flush(game);
        var grimoire = Put(game, Cards.Named("Phyrexian Grimoire"), 0);
        var older = Put(game, Cards.Basic("Swamp"), 0, Zone.Graveyard);
        var top2 = Put(game, Cards.Basic("Island"), 0, Zone.Graveyard);
        var top1 = Put(game, Cards.Basic("Mountain"), 0, Zone.Graveyard);

        var act = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == grimoire);
        game.Take(act, P0);
        Settle(game);

        // Older card stays in graveyard; among top1 and top2, one is exiled and one is in P0's hand.
        Assert.Equal(Zone.Graveyard, game.State.Object(older).Zone);
        var zones = new[] { game.State.Object(top1).Zone, game.State.Object(top2).Zone }.OrderBy(z => z).ToArray();
        Assert.Contains(Zone.Exile, zones);
        Assert.Contains(Zone.Hand, zones);
    }

    // ---- 5. Imperial Mask ----

    [Fact]
    public void ImperialMaskGrantsHexproofAndTriggersCleanlyInTwoPlayerGame()
    {
        var game = Started();
        Flush(game);
        var mask = Put(game, Cards.Named("Imperial Mask"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == mask), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(mask).Zone);
        Assert.False(Game.Targetable(game.State, P0, P1, null));
    }

    // ---- 6. Domri, Chaos Bringer ----

    [Fact]
    public void DomriChaosBringerPlusOneGrantsRiotToCreatureCastWithItsMana()
    {
        var game = Started();
        var domri = Put(game, Cards.Named("Domri, Chaos Bringer"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0, Zone.Hand);

        // Activate Domri's [+1] (adds {R} or {G} with Riot rider), then add {1} and cast Bear.
        var plusOne = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == domri && x.Text.StartsWith("[+1]"));
        game.Take(plusOne, P0);
        Settle(game);
        game.Emit(new ManaAdded(P0, Color.Green, 1));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        Settle(game);

        // Riot either gives +1/+1 counter or Haste.
        var obj = game.State.Object(bear);
        var stats = Characteristics.Of(game.State, obj);
        Assert.True(obj.CountersOf("+1/+1") == 1 || stats.HasKeyword("Haste"));
    }
}
