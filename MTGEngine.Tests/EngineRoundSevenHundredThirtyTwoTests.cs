using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and thirty-two (override batch 618): Runesword - +2/+0 to an attacking creature, which until end of turn makes
/// what it damages unable to regenerate and exiled instead of dying; Runesword is sacrificed when that creature leaves this turn.
/// </summary>
public sealed class EngineRoundSevenHundredThirtyTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when yesNo is not null => new DecisionResponse(Yes: yesNo(q)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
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

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(_ => false), 0);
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

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static (int Power, int Toughness) Stats(Game game, ObjectId id)
    {
        var traits = Characteristics.Of(game.State, game.State.Object(id));
        return (traits.Power, traits.Toughness);
    }

    static List<GameObject> Tokens(Game game, PlayerId player, string subtype) =>
        game.State.Battlefield.Where(x => x.Controller == player && x.IsToken && x.Card.Subtypes.Contains(subtype)).ToList();

    static (Game Game, ObjectId Sword, ObjectId Bear, ObjectId Wall) Armed()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var sword = Put(game, Cards.Named("Runesword"), 0);
        foreach (var land in new[] { "Plains", "Plains", "Plains" })
            Put(game, Cards.Basic(land), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        var wall = Put(game, Creature("Wall", "{1}{W}", 0, 3, "Wall"), 1);
        Settle(game);
        game.Emit(new AttackersDeclared(P0, [bear]));
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == sword), P0);
        Settle(game);
        return (game, sword, bear, wall);
    }

    [Fact]
    public void TheAttackerGetsTwoPower()
    {
        var (game, _, bear, _) = Armed();

        Assert.Equal(4, Characteristics.Of(game.State, game.State.Object(bear)).Power);
    }

    [Fact]
    public void WhatItKillsIsExiled()
    {
        var (game, _, bear, wall) = Armed();

        game.DealDamage(bear, TargetRef.Of(wall), 4, combat: true);
        game.CheckStateAndTriggers();

        Assert.Equal(Zone.Exile, game.State.Object(wall).Zone);
    }

    [Fact]
    public void OtherDamageStillKills()
    {
        var (game, _, _, wall) = Armed();
        var bolt = Put(game, Creature("Imp", "{B}", 3, 1, "Imp"), 0);

        game.DealDamage(bolt, TargetRef.Of(wall), 4, combat: false);
        game.CheckStateAndTriggers();

        Assert.Equal(Zone.Graveyard, game.State.Object(wall).Zone);
    }

    [Fact]
    public void RuneswordGoesWhenTheCreatureLeaves()
    {
        var (game, sword, bear, _) = Armed();

        game.Destroy(bear);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(sword).Zone);
    }
}
