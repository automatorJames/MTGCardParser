using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and fifty-six: an activated ability whose cost is a choice ("{3}, {t} or {u}, {t}:", "equip—pay {3} or
/// discard a card") is offered when one of the options can be paid, and the one paid is the one that can be or the one chosen
/// (Game.ChooseCostOptions); before, any choice of costs made the ability unactivatable.
/// </summary>
public sealed class EngineRoundSevenHundredFiftySixTests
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

    static ActivateAbility Offer(Game game, ObjectId source) =>
        game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == source);

    static (Game Game, ObjectId Shard, ObjectId Ox, List<ObjectId> Lands) Shard(params string[] lands)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var shard = Put(game, Cards.Named("Crystal Shard"), 0);
        var ox = Put(game, Creature("Ox", "{1}{W}", 2, 2), 1);
        var ids = lands.Select(x => Put(game, Cards.Basic(x), 0)).ToList();
        Settle(game);
        return (game, shard, ox, ids);
    }

    [Fact]
    public void OneIslandPaysTheBlueOption()
    {
        var (game, shard, ox, lands) = Shard("Island");

        game.Take(Offer(game, shard), P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(ox).Zone);
        Assert.True(game.State.Object(lands[0]).Tapped);
        Assert.True(game.State.Object(shard).Tapped);
    }

    [Fact]
    public void ThreePlainsPayTheGenericOption()
    {
        var (game, shard, ox, lands) = Shard("Plains", "Plains", "Plains");

        game.Take(Offer(game, shard), P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(ox).Zone);
        Assert.All(lands, x => Assert.True(game.State.Object(x).Tapped));
    }

    [Fact]
    public void WhenBothCanBePaidTheChosenOneIs()
    {
        var (game, shard, ox, lands) = Shard("Island", "Plains", "Plains", "Plains");

        game.Take(Offer(game, shard), P0);
        Settle(game);

        // The agent picks the first option, {3}: three lands pay, not one.
        Assert.Equal(Zone.Hand, game.State.Object(ox).Zone);
        Assert.Equal(3, lands.Count(x => game.State.Object(x).Tapped));
    }

    [Fact]
    public void NeitherOptionPayableIsNotOffered()
    {
        var (game, shard, _, _) = Shard("Plains", "Plains");

        Assert.Null(Offer(game, shard));
        Assert.Equal("cost: CostChoice", game.WhyNotActivatable(shard, 0, P0));
    }

    [Fact]
    public void ATappedShardIsNotOfferedEither()
    {
        var (game, shard, _, _) = Shard("Island", "Plains", "Plains", "Plains");
        game.Tap(shard);

        Assert.Null(Offer(game, shard));
    }

    static (Game Game, ObjectId Flail, ObjectId Bear, ObjectId Card) Flail(bool card)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var flail = Put(game, Cards.Named("Bloodthorn Flail"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0);
        var discard = card ? Put(game, Creature("Spare", "{4}", 4, 4), 0, Zone.Hand) : default;
        Settle(game);
        return (game, flail, bear, discard);
    }

    [Fact]
    public void WithNoManaTheEquipCostIsADiscard()
    {
        var (game, flail, bear, card) = Flail(card: true);

        game.Take(Offer(game, flail), P0);
        Settle(game);

        Assert.Equal(bear, game.State.Object(flail).AttachedTo);
        Assert.Equal(Zone.Graveyard, game.State.Object(card).Zone);
        Assert.Equal((4, 3), Stats(game, bear));
    }

    [Fact]
    public void WithNoManaAndNoCardItCantBeEquipped()
    {
        var (game, flail, _, _) = Flail(card: false);

        Assert.Null(Offer(game, flail));
    }
}
