using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and twelve (override batch 201):
/// Reverse the Sands; Scrambleverse; Phyrexian Splicer; Escaped Shapeshifter;
/// Land Equilibrium; and Back from the Brink.
/// </summary>
public sealed class EngineRoundThreeHundredTwelveTests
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
    public void ReverseTheSandsRedistributesLifeTotals()
    {
        // P0 chooses index 1 (P1's 18 life) for P0, leaving 7 for P1.
        var game = Started(first: new EagerAgent(pickOne: _ => 1));
        game.ChangeLife(P0, -13, "test"); // P0 = 7
        game.ChangeLife(P1, -2, "test");  // P1 = 18

        var reverse = Put(game, Cards.Named("Reverse the Sands"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 8));
        game.Take(new CastSpell(reverse), P0);
        Settle(game);

        Assert.Equal(18, game.State.Player(P0).Life);
        Assert.Equal(7, game.State.Player(P1).Life);
    }

    [Fact]
    public void ScrambleverseRandomlyAssignsControlAndUntapsNonlands()
    {
        var game = Started();
        var c1 = Put(game, Creature("Goblin A", "{R}", 1, 1, "Goblin"), 0);
        var c2 = Put(game, Creature("Soldier B", "{W}", 1, 1, "Soldier"), 1);
        var land = Put(game, Cards.Basic("Mountain"), 0);
        game.Emit(new Tapped(c1));
        game.Emit(new Tapped(c2));
        game.Emit(new Tapped(land));

        var scramble = Put(game, Cards.Named("Scrambleverse"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 8));
        game.Take(new CastSpell(scramble), P0);
        Settle(game);

        Assert.False(game.State.Object(c1).Tapped);
        Assert.False(game.State.Object(c2).Tapped);
        Assert.True(game.State.Object(land).Tapped);
    }

    [Fact]
    public void PhyrexianSplicerTransfersChosenKeywordBetweenCreatures()
    {
        ObjectId bird = default, bear = default;
        var calls = 0;
        var game = Started(first: new EagerAgent(
            pickOne: _ => 0, // "Flying"
            pickTargets: t => calls++ == 0 ? [TargetRef.Of(bird)] : [TargetRef.Of(bear)]));

        var splicer = Put(game, Cards.Named("Phyrexian Splicer"), 0);
        var birdCard = new CardDefinition("Test Bird", ManaCost.Parse("{1}{U}"), [], ["Creature"], ["Bird"], 2, 2, null, [], ["Flying"], [Color.Blue]);
        bird = Put(game, birdCard, 1);
        bear = Put(game, Creature("Test Bear", "{1}{G}", 2, 2, "Bear"), 0);

        game.Emit(new ManaAdded(P0, Color.Green, 2));
        var act = game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == splicer);
        game.Take(act, P0);
        Settle(game);

        Assert.False(Characteristics.Of(game.State, game.State.Object(bird)).HasKeyword("Flying"));
        Assert.True(Characteristics.Of(game.State, game.State.Object(bear)).HasKeyword("Flying"));
    }

    [Fact]
    public void EscapedShapeshifterGainsKeywordsFromOpponentsNonShapeshifterCreatures()
    {
        var game = Started();
        var shifter = Put(game, Cards.Named("Escaped Shapeshifter"), 0);
        var oppCard = new CardDefinition("Opp Angel", ManaCost.Parse("{3}{W}"), [], ["Creature"], ["Angel"], 3, 3, null, [], ["Flying", CardDefinition.Normalize("Protection from red")], [Color.White]);
        Put(game, oppCard, 1);

        var traits = Characteristics.Of(game.State, game.State.Object(shifter));
        Assert.True(traits.HasKeyword("Flying"));
        Assert.True(traits.HasKeyword("Protection from red"));
    }

    [Fact]
    public void LandEquilibriumForcesOpponentToSacrificeLandWhenAtLeastAsManyLands()
    {
        var game = Started();
        Put(game, Cards.Named("Land Equilibrium"), 0);
        Put(game, Cards.Basic("Island"), 0);
        var p1Land1 = Put(game, Cards.Basic("Plains"), 1);

        // P1 already controls 1 land (>= P0's 1 land); putting a 2nd land onto the battlefield forces P1 to sacrifice a land.
        var p1Land2 = Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        game.MoveToZone(p1Land2, Zone.Battlefield, P1);

        Assert.Equal(1, new[] { p1Land1, p1Land2 }.Count(id => game.State.Object(id).Zone == Zone.Battlefield));
        Assert.Equal(1, new[] { p1Land1, p1Land2 }.Count(id => game.State.Object(id).Zone == Zone.Graveyard));
    }

    [Fact]
    public void BackFromTheBrinkExilesGraveyardCreatureForManaCostAndCreatesTokenCopy()
    {
        var game = Started();
        var brink = Put(game, Cards.Named("Back from the Brink"), 0);
        var beast = Put(game, Creature("Grave Beast", "{1}{G}", 3, 3, "Beast"), 0, Zone.Graveyard);

        // With 0 mana, Back from the Brink cannot be activated.
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Source == brink);

        // With {1}{G} available, P0 can activate it, exiling Grave Beast and creating a 3/3 Beast token copy.
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        var act = game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == brink);
        game.Take(act, P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(beast).Zone);
        Assert.Contains(game.State.Battlefield, o => o.Controller == P0 && o.IsToken && o.Card.Name == "Grave Beast");
    }
}
