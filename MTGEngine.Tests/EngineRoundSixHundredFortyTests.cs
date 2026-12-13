using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and forty (override batch 528): Skophos Maze-Warden - when your Labyrinth of Skophos's ability targets another
/// creature, it may fight that creature (a becomes-target trigger can name what the targeting is from; the targeted creature is bound).
/// </summary>
public sealed class EngineRoundSixHundredFortyTests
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

    static (Game Game, ObjectId Warden, ObjectId Ogre) Attacked()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var warden = Put(game, Cards.Named("Skophos Maze-Warden"), 0);
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Plains"), 0);
        var ogre = Put(game, Creature("Ogre", "{2}", 2, 2), 1);
        Settle(game);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [ogre]));
        Settle(game);
        return (game, warden, ogre);
    }

    [Fact]
    public void FightsWhatTheLabyrinthTargets()
    {
        var (game, warden, ogre) = Attacked();
        var labyrinth = Put(game, Cards.Named("Labyrinth of Skophos"), 0);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == labyrinth && x.Index == 1), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(ogre).Zone);
        Assert.Equal(2, game.State.Object(warden).Damage);
    }

    [Fact]
    public void NotWhatAnotherAbilityTargets()
    {
        var (game, warden, ogre) = Attacked();
        var sorcerer = Put(game, Cards.Named("Prodigal Sorcerer"), 0);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == sorcerer), P0);
        Settle(game);

        Assert.Equal(0, game.State.Object(warden).Damage);
    }
}
