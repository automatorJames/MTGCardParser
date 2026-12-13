using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and thirty-four (override batch 620): Damping Engine - whoever controls more permanents than the other player
/// can't play lands or cast artifact, creature or enchantment spells; that player may sacrifice a permanent to ignore it until end of turn
/// (IgnoreThisEffect, Game.RestrictionsOn).
/// </summary>
public sealed class EngineRoundSevenHundredThirtyFourTests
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

    static (Game Game, ObjectId Engine) Setup(int mine, int theirs)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var engine = Put(game, Cards.Named("Damping Engine"), 0);
        for (var i = 0; i < mine; i++)
            Put(game, Cards.Basic("Forest"), 0);
        for (var i = 0; i < theirs; i++)
            Put(game, Cards.Basic("Forest"), 1);
        Settle(game);
        return (game, engine);
    }

    static bool CanCast(Game game, ObjectId card, PlayerId player) => game.LegalActions(player).OfType<CastSpell>().Any(x => x.Card == card);

    static bool CanPlay(Game game, ObjectId card, PlayerId player) => game.LegalActions(player).OfType<PlayLand>().Any(x => x.Card == card);

    static ActivateAbility Ignore(Game game, ObjectId engine, PlayerId player) => game.LegalActions(player).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == engine);

    [Fact]
    public void TheWiderPlayerCantCastOrPlayLands()
    {
        var (game, _) = Setup(mine: 4, theirs: 2);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Hand);
        var land = Put(game, Cards.Basic("Forest"), 0, Zone.Hand);

        Assert.False(CanCast(game, bear, P0));
        Assert.False(CanPlay(game, land, P0));
    }

    [Fact]
    public void TheNarrowerPlayerIsFree()
    {
        var (game, _) = Setup(mine: 2, theirs: 4);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Hand);
        var land = Put(game, Cards.Basic("Forest"), 0, Zone.Hand);

        Assert.True(CanCast(game, bear, P0));
        Assert.True(CanPlay(game, land, P0));
    }

    [Fact]
    public void SacrificingAPermanentIgnoresItThisTurn()
    {
        var (game, engine) = Setup(mine: 5, theirs: 1);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Hand);

        game.Take(Ignore(game, engine, P0), P0);
        Settle(game);

        Assert.Equal(5, game.State.Battlefield.Count(x => x.Controller == P0));
        Assert.True(CanCast(game, bear, P0));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        Assert.False(CanCast(game, bear, P0));
    }

    [Fact]
    public void OnlyTheBoundPlayerMayIgnoreIt()
    {
        var (game, engine) = Setup(mine: 1, theirs: 4);

        Assert.Null(Ignore(game, engine, P0));
        Assert.NotNull(Ignore(game, engine, P1));
    }
}
