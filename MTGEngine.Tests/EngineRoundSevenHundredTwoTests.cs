using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and two (override batch 589): Mavinda, Students' Advocate - an instant or sorcery cast from your graveyard
/// this turn costs {8} more unless it targets a creature you control (PlayPermission.WaivedIfTargeting), and is exiled after.
/// </summary>
public sealed class EngineRoundSevenHundredTwoTests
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

    sealed class AimingAgent(Func<ChooseTargets, TargetRef?> pick) : IDecisionMaker
    {
        readonly EagerAgent _eager = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets && pick(targets) is { } chosen ? DecisionResponse.Of([chosen]) : _eager.Decide(state, decision);
    }

    static (Game Game, ObjectId Mavinda, ObjectId Spell) Advocate(string spell, string land, int lands, bool atOpponent = false)
    {
        var game = Started(new AimingAgent(q => atOpponent && q.Candidates.Contains(TargetRef.Of(P1)) ? TargetRef.Of(P1) : null), new PassiveAgent());
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        var mavinda = Put(game, Cards.Named("Mavinda, Students' Advocate"), 0);
        var card = Put(game, Cards.Named(spell), 0, Zone.Graveyard);
        Settle(game);
        var activate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mavinda);
        game.Take(activate, P0);
        Settle(game);
        return (game, mavinda, card);
    }

    static CastSpell CastOf(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card);

    [Fact]
    public void TargetingYourCreatureCostsNoMoreAndIsExiledAfter()
    {
        var (game, mavinda, growth) = Advocate("Giant Growth", "Forest", 1);

        game.Take(CastOf(game, growth), P0);
        Settle(game);

        Assert.Equal(5, Characteristics.Of(game.State, game.State.Object(mavinda)).Power);
        Assert.Equal(Zone.Exile, game.State.Object(growth).Zone);
    }

    [Fact]
    public void AimedAtTheOpponentItCostsEightMore()
    {
        var (game, _, bolt) = Advocate("Lightning Bolt", "Mountain", 9, atOpponent: true);
        var life = game.State.Player(P1).Life;

        game.Take(CastOf(game, bolt), P0);
        Settle(game);

        Assert.Equal(life - 3, game.State.Player(P1).Life);
        Assert.All(game.State.Battlefield.Where(x => x.Card.Name == "Mountain"), x => Assert.True(x.Tapped));
        Assert.Equal(Zone.Exile, game.State.Object(bolt).Zone);
    }

    [Fact]
    public void WithoutTheEightTheOpponentIsntHit()
    {
        var (game, _, bolt) = Advocate("Lightning Bolt", "Mountain", 1, atOpponent: true);
        var life = game.State.Player(P1).Life;

        if (CastOf(game, bolt) is { } cast)
        {
            game.Take(cast, P0);
            Settle(game);
        }

        Assert.Equal(life, game.State.Player(P1).Life);
    }

    [Fact]
    public void OnceEachTurn()
    {
        var (game, mavinda, _) = Advocate("Giant Growth", "Forest", 1);

        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == mavinda);
    }
}
