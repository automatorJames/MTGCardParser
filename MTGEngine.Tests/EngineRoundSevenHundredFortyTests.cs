using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and forty (override batch 626): Grip of Chaos - whenever a spell or ability with a single target is put
/// onto the stack (PlayerEvent "PutsASpellOrAbilityWithASingleTargetOntoTheStack"), its target is reselected at random among all legal
/// targets (ReselectTargetAtRandom), the one it had among them.
/// </summary>
public sealed class EngineRoundSevenHundredFortyTests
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

    static (Game Game, ObjectId Pinger) Setup(bool grip = true)
    {
        var game = Started(new EagerAgent(yesNo: _ => true), new PassiveAgent());
        if (grip)
            Put(game, Cards.Named("Grip of Chaos"), 1);
        var sorcerer = Cards.Named("Prodigal Sorcerer");
        var pinger = Put(game, Creature("Pinger", "{2}{U}", 1, 100, "Wizard") with { Abilities = sorcerer.Abilities }, 0);
        Settle(game);
        return (game, pinger);
    }

    static (int MyLife, int TheirLife, int PingerDamage) Ping(Game game, ObjectId pinger, int times)
    {
        for (var i = 0; i < times; i++)
        {
            game.Emit(new Untapped(pinger));
            game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == pinger), P0);
            Settle(game);
        }
        return (20 - game.State.Player(P0).Life, 20 - game.State.Player(P1).Life, game.State.Object(pinger).Damage);
    }

    [Fact]
    public void TheTargetIsReselectedAtRandom()
    {
        var (game, pinger) = Setup();

        var (mine, theirs, its) = Ping(game, pinger, 30);

        Assert.Equal(30, mine + theirs + its);
        Assert.True(new[] { mine, theirs, its }.Count(x => x > 0) >= 2, $"{mine}/{theirs}/{its}");
    }

    [Fact]
    public void WithoutGripTheTargetStands()
    {
        var (game, pinger) = Setup(grip: false);

        var (mine, theirs, its) = Ping(game, pinger, 5);

        Assert.Equal(5, mine + theirs + its);
        Assert.Equal(1, new[] { mine, theirs, its }.Count(x => x > 0));
    }

    [Fact]
    public void ItsOwnTriggerDoesntTriggerIt()
    {
        var (game, pinger) = Setup();
        var grip = game.State.Battlefield.Single(x => x.Card.Name == "Grip of Chaos").Id;
        var before = game.Log.Count;

        Ping(game, pinger, 3);

        Assert.Equal(3, game.Log.Skip(before).OfType<Triggered>().Count(x => x.Item.Source == grip));
    }
}
