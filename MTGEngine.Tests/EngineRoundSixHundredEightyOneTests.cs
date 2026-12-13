using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and eighty-one (override batch 568): Artifact Possession - whenever the enchanted artifact becomes tapped or a
/// player activates one of its abilities without {T} in the cost, 2 damage to its controller; other artifacts don't set it off.
/// </summary>
public sealed class EngineRoundSixHundredEightyOneTests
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

    static CardDefinition Trinket(string name) => new(name, ManaCost.Parse("{2}"), [], ["Artifact"], [], null, null, null,
        [new ActivatedAbility([new PayMana(["{1}"])], new Draw(new PlayerSelector(PlayerKind.You), new Fixed(1)))], [], []);

    static (Game Game, ObjectId Possessed, ObjectId Other) Ready()
    {
        var game = Started(new PassiveAgent(), new PassiveAgent());
        var possessed = Put(game, Trinket("Possessed"), 1);
        var other = Put(game, Trinket("Other"), 1);
        var aura = Put(game, Cards.Named("Artifact Possession"), 0);
        game.Emit(new Attached(aura, possessed));
        Settle(game);
        return (game, possessed, other);
    }

    [Fact]
    public void TappingOrANonTapAbilityHurtsItsController()
    {
        var (game, possessed, _) = Ready();
        var life = game.State.Player(P1).Life;

        game.Emit(new Tapped(possessed));
        Settle(game);
        Assert.Equal(life - 2, game.State.Player(P1).Life);

        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new ManaAdded(P1, Color.White, 1));
        game.Take(game.LegalActions(P1).OfType<ActivateAbility>().First(a => a.Source == possessed), P1);
        Settle(game);
        Assert.Equal(life - 4, game.State.Player(P1).Life);
    }

    [Fact]
    public void AnotherArtifactDoesntSetItOff()
    {
        var (game, _, other) = Ready();
        var life = game.State.Player(P1).Life;

        game.Emit(new Tapped(other));
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new ManaAdded(P1, Color.White, 1));
        game.Take(game.LegalActions(P1).OfType<ActivateAbility>().First(a => a.Source == other), P1);
        Settle(game);

        Assert.Equal(life, game.State.Player(P1).Life);
    }
}
