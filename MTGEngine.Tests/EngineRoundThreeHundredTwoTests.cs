using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and two (override batch 191):
/// Ancient Adamantoise; Thran Portal; Keen-Eared Sentry;
/// Ellywick Tumblestrum; The Temporal Anchor; and Harsh Mercy.
/// </summary>
public sealed class EngineRoundThreeHundredTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, Func<ChooseTargets, IEnumerable<TargetRef>> pickTargets = null, Func<ChooseOne, int> pickOne = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets when pickTargets is not null => DecisionResponse.Of(pickTargets(targets)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne one when pickOne is not null => new DecisionResponse(pickOne(one)),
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

    static CardDefinition Creature(string name, int power, int toughness, params string[] subtypes) =>
        new(name, ManaCost.Parse("{2}"), [], ["Creature"], [.. subtypes], power, toughness, null, [], [], []);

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

    [Fact]
    public void AncientAdamantoiseKeepsMarkedDamageThroughCleanup()
    {
        var game = Started();
        var tortoise = Put(game, Cards.Named("Ancient Adamantoise"), 0);
        var bear = Put(game, Creature("Grizzly Bears", 2, 2, "Bear"), 1);

        game.Emit(new DamageDealt(null, TargetRef.Of(tortoise), 3, false));
        game.Emit(new DamageDealt(null, TargetRef.Of(bear), 1, false));
        Assert.Equal(3, game.State.Object(tortoise).Damage);
        Assert.Equal(1, game.State.Object(bear).Damage);

        game.PlayTurn(P0);

        Assert.Equal(3, game.State.Object(tortoise).Damage);
        Assert.Equal(0, game.State.Object(bear).Damage);
    }

    [Fact]
    public void ThranPortalCostsOneLifeToTapForMana()
    {
        var game = Started(new EagerAgent(pickOne: one =>
        {
            var idx = one.Options.IndexOf("Forest");
            return idx >= 0 ? idx : 0;
        }));
        var portal = Put(game, Cards.Named("Thran Portal"), 0);
        var lifeBefore = game.State.Player(P0).Life;

        var source = ManaPayment.Sources(game.State, P0).FirstOrDefault(s => s.Id == portal);
        Assert.NotNull(source);
        Assert.Equal(1, source.LifeCost);

        game.Take(new TapForMana(portal, Color.Green), P0);

        Assert.Equal(lifeBefore - 1, game.State.Player(P0).Life);
        Assert.True(game.State.Player(P0).Pool.Of(Color.Green) >= 1);
    }

    [Fact]
    public void KeenEaredSentryLimitsOpponentToOneVenturePerTurn()
    {
        var game = Started();
        Put(game, Cards.Named("Keen-Eared Sentry"), 0);
        var ctx1 = new EffectContext(game, P1, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        var ctx0 = new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));

        game.Venture(P1, ctx1);
        var roomAfterFirst = game.State.Player(P1).DungeonRoom;
        Assert.True(roomAfterFirst > 0);

        // Second venture by opponent this turn is prevented by Keen-Eared Sentry.
        game.Venture(P1, ctx1);
        Assert.Equal(roomAfterFirst, game.State.Player(P1).DungeonRoom);

        // Controller of Keen-Eared Sentry is still allowed to venture multiple times.
        game.Venture(P0, ctx0);
        var p0Room1 = game.State.Player(P0).DungeonRoom;
        game.Venture(P0, ctx0);
        Assert.NotEqual(p0Room1, game.State.Player(P0).DungeonRoom);
    }

    [Fact]
    public void EllywickTumblestrumEmblemGrantsTrampleHasteAndBoostPerDungeon()
    {
        var game = Started();
        var ellywick = Put(game, Cards.Named("Ellywick Tumblestrum"), 0);
        game.Emit(new CountersChanged(ellywick, "loyalty", 4)); // 3 + 4 = 7 loyalty
        var bear = Put(game, Creature("Grizzly Bears", 2, 2, "Bear"), 0);

        // Complete two differently named dungeons (and one duplicate).
        game.Emit(new DungeonCompleted(P0, Game.LostMineOfPhandelver));
        game.Emit(new DungeonCompleted(P0, Game.TombOfAnnihilation));
        game.Emit(new DungeonCompleted(P0, Game.LostMineOfPhandelver));

        var ult = game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == ellywick && a.Index == 2);
        game.Take(ult, P0);
        Settle(game);

        var traits = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.True(traits.HasKeyword("Trample"));
        Assert.True(traits.HasKeyword("Haste"));
        Assert.Equal(6, traits.Power);
        Assert.Equal(6, traits.Toughness);
    }

    [Fact]
    public void TheTemporalAnchorExilesFromBottomWhenScryingToBottom()
    {
        // Always choose all candidates to put on the bottom during scry.
        var game = Started(new EagerAgent(pickTargets: t => t.Candidates));
        var anchor = Put(game, Cards.Named("The Temporal Anchor"), 0);
        var libBefore = game.State.Player(P0).Library.Count;

        KeywordActions.Scry(game, P0, 2, toGraveyard: false);
        Settle(game);

        var exiledWithAnchor = game.State.ExileLinkList.Where(l => l.Source == anchor).ToList();
        Assert.Equal(2, exiledWithAnchor.Count);
        Assert.Equal(libBefore - 2, game.State.Player(P0).Library.Count);
    }

    [Fact]
    public void HarshMercyDestroysNonChosenCreatureTypes()
    {
        var game = Started(
            first: new EagerAgent(pickOne: one => { var i = one.Options.IndexOf("Goblin"); return i >= 0 ? i : 0; }),
            second: new EagerAgent(pickOne: one => { var i = one.Options.IndexOf("Elf"); return i >= 0 ? i : 0; }));
        var goblin = Put(game, Creature("Goblin Raider", 2, 2, "Goblin"), 0);
        var elf = Put(game, Creature("Llanowar Scout", 1, 3, "Elf"), 1);
        var bear = Put(game, Creature("Grizzly Bears", 2, 2, "Bear"), 1);

        var mercy = Put(game, Cards.Named("Harsh Mercy"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 3));
        game.Take(new CastSpell(mercy), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(goblin).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(elf).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }
}
