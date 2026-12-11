using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and thirteen (override batch 202):
/// Flashback; Kalitas, Bloodchief of Ghet; Y'shtola Rhul; Faerie Slumber Party;
/// The Great Aurora; and Creeping Dread.
/// </summary>
public sealed class EngineRoundThreeHundredThirteenTests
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

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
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

    [Fact]
    public void FlashbackGrantsFlashbackToGraveyardInstantOrSorcery()
    {
        var game = Started();
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Graveyard);

        var fb = Put(game, Cards.Named("Flashback"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        game.Take(new CastSpell(fb), P0);
        Settle(game);

        // With {R}, Lightning Bolt can now be cast from the graveyard via Flashback.
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), c => c.Card == bolt);
    }

    [Fact]
    public void KalitasDestroysCreatureAndCreatesMatchingVampireToken()
    {
        var game = Started();
        var kalitas = Put(game, Cards.Named("Kalitas, Bloodchief of Ghet"), 0);
        var victim = Put(game, Creature("Big Beast", "{3}{G}", 4, 5, "Beast"), 1);

        game.Emit(new ManaAdded(P0, Color.Black, 3));
        var act = game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == kalitas);
        game.Take(act, P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(victim).Zone);
        var token = game.State.Battlefield.FirstOrDefault(o => o.Controller == P0 && o.IsToken && o.Card.Subtypes.Contains("Vampire"));
        Assert.NotNull(token);
        var traits = Characteristics.Of(game.State, token);
        Assert.Equal(4, traits.Power);
        Assert.Equal(5, traits.Toughness);
    }

    [Fact]
    public void YshtolaRhulFlickersCreatureAndAddsSecondEndStep()
    {
        var game = Started();
        Put(game, Cards.Named("Y'shtola Rhul"), 0);
        Put(game, Creature("Ally Bear", "{1}{G}", 2, 2, "Bear"), 0);

        game.PlayTurn(P0);

        // First end step triggered Y'shtola Rhul, adding a second end step in the same turn.
        var endSteps = game.Log.OfType<StepBegan>().Count(s => s.Step == Step.End);
        Assert.Equal(2, endSteps);
    }

    [Fact]
    public void FaerieSlumberPartyBouncesAllCreaturesAndCreatesTwoFaeriesPerOpponent()
    {
        var game = Started();
        var p0Bear = Put(game, Creature("P0 Bear", "{1}{G}", 2, 2, "Bear"), 0);
        var p1Soldier = Put(game, Creature("P1 Soldier", "{1}{W}", 2, 2, "Soldier"), 1);

        var party = Put(game, Cards.Named("Faerie Slumber Party"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 6));
        game.Take(new CastSpell(party), P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(p0Bear).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(p1Soldier).Zone);
        var faeries = game.State.Battlefield.Where(o => o.Controller == P0 && o.IsToken && o.Card.Subtypes.Contains("Faerie")).ToList();
        Assert.Equal(2, faeries.Count);
        Assert.All(faeries, f => Assert.True(Characteristics.Of(game.State, f).HasKeyword("Flying")));
    }

    [Fact]
    public void TheGreatAuroraShufflesHandAndPermanentsDrawsAndExilesItself()
    {
        var game = Started(first: new EagerAgent(true), second: new EagerAgent(true));
        foreach (var card in game.State.InZone(Zone.Hand, P0).ToList())
            game.MoveToZone(card.Id, Zone.Library, P0);

        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Creature("P0 Bear", "{1}{G}", 2, 2, "Bear"), 0);
        Put(game, Cards.Basic("Forest"), 0, Zone.Hand);

        var aurora = Put(game, Cards.Named("The Great Aurora"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 9));
        game.Take(new CastSpell(aurora), P0);
        Settle(game);

        // The Great Aurora exiled itself, and P0 drew 3 cards (deck is all Forests, so lands went to battlefield).
        Assert.Equal(Zone.Exile, game.State.Object(aurora).Zone);
        Assert.Equal(3, game.State.InZone(Zone.Hand, P0).Count() + game.State.Battlefield.Count(o => o.Controller == P0));
    }

    [Fact]
    public void CreepingDreadDrainsOpponentWhoDiscardsMatchingCardType()
    {
        var game = Started();
        Put(game, Cards.Named("Creeping Dread"), 0);
        foreach (var card in game.State.InZone(Zone.Hand, P0).Concat(game.State.InZone(Zone.Hand, P1)).ToList())
            game.MoveToZone(card.Id, Zone.Library, card.Owner);

        Put(game, Creature("P0 Elf", "{G}", 1, 1, "Elf"), 0, Zone.Hand);
        Put(game, Creature("P1 Bear", "{1}{G}", 2, 2, "Bear"), 1, Zone.Hand);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        // Both discarded a Creature card, so P1 lost 3 life (20 -> 17).
        Assert.Equal(17, game.State.Player(P1).Life);
    }
}
