using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and fifteen (override batch 204):
/// Vexing Arcanix; End-Blaze Epiphany; Shapeshifter's Marrow; Thieves' Auction;
/// Guardian Beast; and Sworn Defender.
/// </summary>
public sealed class EngineRoundThreeHundredFifteenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, Func<ChooseTargets, IEnumerable<TargetRef>> pickTargets = null, Func<ChooseOne, int> pickOne = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets when pickTargets is not null => DecisionResponse.Of(pickTargets(targets)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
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
    public void VexingArcanixBinsMismatchedTopCardAndDealsTwoDamage()
    {
        var game = Started();
        var arcanix = Put(game, Cards.Named("Vexing Arcanix"), 0);
        var top = Put(game, Creature("Unmatched Sphinx", "{4}{U}", 4, 4, "Sphinx"), 1, Zone.Library);

        game.Emit(new ManaAdded(P0, Color.Green, 3));
        var act = game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == arcanix);
        game.Take(act, P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(top).Zone);
        Assert.Equal(18, game.State.Player(P1).Life);
    }

    [Fact]
    public void EndBlazeEpiphanyExilesCardsEqualToDyingCreaturesPowerAndGrantsPlay()
    {
        var game = Started(first: new EagerAgent(pickNumber: n => Math.Min(2, n.Max)));
        var victim = Put(game, Creature("Doomed Beast", "{2}{G}", 3, 2, "Beast"), 1);
        var epiphany = Put(game, Cards.Named("End-Blaze Epiphany"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 4)); // {2}{R}{R} -> X = 2

        var cast = game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == epiphany);
        game.Take(cast, P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(victim).Zone);
        var exiled = game.State.InZone(Zone.Exile, P0).ToList();
        Assert.Equal(3, exiled.Count);
        Assert.Contains(game.State.Permissions, p => p.Player == P0 && exiled.Any(e => e.Id == p.Card));
    }

    [Fact]
    public void ShapeshiftersMarrowBecomesCopyOfOpponentsTopCreatureCard()
    {
        var game = Started();
        var marrow = Put(game, Cards.Named("Shapeshifter's Marrow"), 0);
        var dragon = Put(game, Creature("Top Dragon", "{4}{R}", 4, 4, "Dragon"), 1, Zone.Library);

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(dragon).Zone);
        var traits = Characteristics.Of(game.State, game.State.Object(marrow));
        Assert.True(traits.IsCreature);
        Assert.Equal(4, traits.Power);
        Assert.Equal(4, traits.Toughness);
    }

    [Fact]
    public void ThievesAuctionExilesNontokensAndDraftsThemBackTapped()
    {
        var game = Started(first: new EagerAgent(true), second: new EagerAgent(true));
        var c1 = Put(game, Creature("Bear A", "{1}{G}", 2, 2, "Bear"), 0);
        var c2 = Put(game, Creature("Bear B", "{1}{G}", 2, 2, "Bear"), 1);
        var c3 = Put(game, Creature("Bear C", "{1}{G}", 2, 2, "Bear"), 1);

        var auction = Put(game, Cards.Named("Thieves' Auction"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 7));
        game.Take(new CastSpell(auction), P0);
        Settle(game);

        var trio = new[] { c1, c2, c3 };
        Assert.All(trio, id => Assert.Equal(Zone.Battlefield, game.State.Object(id).Zone));
        Assert.All(trio, id => Assert.True(game.State.Object(id).Tapped));
        Assert.Equal(2, trio.Count(id => game.State.Object(id).Controller == P0));
        Assert.Equal(1, trio.Count(id => game.State.Object(id).Controller == P1));
    }

    [Fact]
    public void GuardianBeastProtectsNoncreatureArtifactsFromControlChangeAndDestruction()
    {
        var game = Started();
        Put(game, Cards.Named("Guardian Beast"), 0);
        var relic = Put(game, new CardDefinition("Test Relic", ManaCost.Parse("{2}"), [], ["Artifact"], [], null, null, null, [], [], []), 0);

        Assert.True(Characteristics.Of(game.State, game.State.Object(relic)).HasKeyword("Indestructible"));

        game.GainControl([relic], P1, null, EffectContext.Snapshot(game.State, P1, null));
        Assert.Equal(P0, game.State.Object(relic).Controller);
    }

    [Fact]
    public void SwornDefenderSetsBasePowerAndToughnessRelativeToBlockedCreature()
    {
        var game = Started();
        var defender = Put(game, Cards.Named("Sworn Defender"), 0);
        var attacker = Put(game, Creature("Big Attacker", "{3}{G}", 3, 5, "Beast"), 1);

        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [attacker]));
        game.Emit(new StepBegan(Step.DeclareBlockers, P1));
        game.Emit(new BlockersDeclared(P0, [(defender, attacker)]));

        game.Emit(new ManaAdded(P0, Color.White, 1));
        var act = game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == defender);
        game.Take(act, P0);
        Settle(game);

        // Power = attacker's toughness (5) - 1 = 4; Toughness = 1 + attacker's power (3) = 4.
        var traits = Characteristics.Of(game.State, game.State.Object(defender));
        Assert.Equal(4, traits.Power);
        Assert.Equal(4, traits.Toughness);
    }
}
