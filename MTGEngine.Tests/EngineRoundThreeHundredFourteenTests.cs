using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and fourteen (override batch 203):
/// Forgotten Lore; Shrouded Lore; Tariff; Descent into Madness;
/// Tragic Arrogance; and Cycle of Life.
/// </summary>
public sealed class EngineRoundThreeHundredFourteenTests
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
    public void ForgottenLoreRepeatsExcludingPreviousChoiceAndReturnsLastCardToHand()
    {
        ObjectId cardA = default;
        var game = Started(
            first: new EagerAgent(true),
            second: new EagerAgent(pickTargets: t => t.Candidates.Contains(TargetRef.Of(cardA)) ? [TargetRef.Of(cardA)] : t.Candidates.Take(1)));

        cardA = Put(game, Creature("Card A", "{G}", 1, 1, "Elf"), 0, Zone.Graveyard);
        var cardB = Put(game, Creature("Card B", "{2}{G}", 3, 3, "Beast"), 0, Zone.Graveyard);

        // Give P0 {G}{G}: {G} to cast Forgotten Lore and {G} to repeat once (excluding Card A).
        var lore = Put(game, Cards.Named("Forgotten Lore"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        game.Take(new CastSpell(lore), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(cardA).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(cardB).Zone);
    }

    [Fact]
    public void ShroudedLoreReturnsChosenGraveyardCardToHandWhenNotRepeating()
    {
        var game = Started();
        var cardA = Put(game, Creature("Zombie A", "{B}", 1, 1, "Zombie"), 0, Zone.Graveyard);

        var lore = Put(game, Cards.Named("Shrouded Lore"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 1));
        game.Take(new CastSpell(lore), P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(cardA).Zone);
    }

    [Fact]
    public void TariffSacrificesGreatestManaValueCreatureUnlessCostPaid()
    {
        var game = Started();
        var small = Put(game, Creature("Small Elf", "{1}{G}", 2, 2, "Elf"), 1);
        var big = Put(game, Creature("Big Dragon", "{4}{R}", 5, 5, "Dragon"), 1);

        var tariff = Put(game, Cards.Named("Tariff"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 2));
        game.Take(new CastSpell(tariff), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(small).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(big).Zone);
    }

    [Fact]
    public void DescentIntoMadnessAddsDespairCounterAndExilesFromBattlefieldOrHand()
    {
        var game = Started();
        var descent = Put(game, Cards.Named("Descent into Madness"), 0);
        foreach (var card in game.State.InZone(Zone.Hand, P0).Concat(game.State.InZone(Zone.Hand, P1)).ToList())
            game.MoveToZone(card.Id, Zone.Library, card.Owner);

        var p0Hand = Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        var p1Hand = Put(game, Cards.Basic("Plains"), 1, Zone.Hand);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Contains(game.Log.OfType<CountersChanged>(), c => c.Object == descent && c.Kind == "despair" && c.Delta == 1);
        Assert.Equal(1, new[] { descent, p0Hand }.Count(id => game.State.Object(id).Zone == Zone.Exile));
        Assert.Equal(Zone.Exile, game.State.Object(p1Hand).Zone);
    }

    [Fact]
    public void TragicArroganceKeepsOneOfEachTypeAndSacrificesOtherNonlands()
    {
        var game = Started();
        var artCard = new CardDefinition("Relic", ManaCost.Parse("{2}"), [], ["Artifact"], [], null, null, null, [], [], []);
        var a1 = Put(game, artCard, 1);
        var a2 = Put(game, artCard, 1);
        var c1 = Put(game, Creature("Bear A", "{1}{G}", 2, 2, "Bear"), 1);
        var c2 = Put(game, Creature("Bear B", "{1}{G}", 2, 2, "Bear"), 1);
        var land = Put(game, Cards.Basic("Plains"), 1);

        var arrogance = Put(game, Cards.Named("Tragic Arrogance"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 5));
        game.Take(new CastSpell(arrogance), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(land).Zone);
        Assert.Equal(1, new[] { a1, a2 }.Count(id => game.State.Object(id).Zone == Zone.Battlefield));
        Assert.Equal(1, new[] { a1, a2 }.Count(id => game.State.Object(id).Zone == Zone.Graveyard));
        Assert.Equal(1, new[] { c1, c2 }.Count(id => game.State.Object(id).Zone == Zone.Battlefield));
        Assert.Equal(1, new[] { c1, c2 }.Count(id => game.State.Object(id).Zone == Zone.Graveyard));
    }

    [Fact]
    public void CycleOfLifeBouncesItselfSetsBaseZeroOneAndAddsCounterAtNextUpkeep()
    {
        var game = Started();
        var cycle = Put(game, Cards.Named("Cycle of Life"), 0);
        var bear = Put(game, Creature("Cast Bear", "{1}{G}", 3, 3, "Bear"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        game.Take(new CastSpell(bear), P0);
        Settle(game);

        var act = game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == cycle);
        game.Take(act, P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(cycle).Zone);
        var traits = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.Equal(0, traits.Power);
        Assert.Equal(1, traits.Toughness);

        // At P0's next upkeep, the delayed trigger puts a +1/+1 counter on Cast Bear.
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(1, game.State.Object(bear).CountersOf("+1/+1"));
    }
}
