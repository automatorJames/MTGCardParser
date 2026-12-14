using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and seventy-eight: last known information (608.2h). A creature's power read after it died is its
/// power as it last was on the battlefield, with the effects of permanents that left alongside it (a lord dying in the same wrath),
/// kept with the object as it leaves (`GameState.LastKnownTraits`). Deaths from damage under a Pyroclasm are seen together too.
/// </summary>
public sealed class EngineRoundSevenHundredSeventyEightTests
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

    static ObjectId Bear(Game game, int player) => Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), player);

    static void Lands(Game game, params string[] names)
    {
        foreach (var name in names)
            Put(game, Cards.Basic(name), 0);
    }

    static ObjectId OnBattlefield(Game game, string name) => game.State.Battlefield.Single(x => x.Card.Name == name).Id;

    static int Triggers(Game game, ObjectId source) =>
        game.Log.OfType<Triggered>().Count(x => x.Item.Source == source);

    [Fact]
    public void PyroclasmDeathsAreSeenTogether()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var artist = Put(game, Cards.Named("Blood Artist"), 0);
        Bear(game, 0);
        Bear(game, 1);
        Lands(game, "Mountain", "Mountain");
        var pyro = Put(game, Cards.Named("Pyroclasm"), 0, Zone.Hand);
        Settle(game);
        Cast(game, pyro);
        Assert.Equal(3, Triggers(game, artist));
    }

    [Fact]
    public void PacksongPupUsesItsLastKnownPowerWithTheLordDyingAlongside()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var pup = Put(game, Cards.Named("Packsong Pup"), 0);
        Put(game, Cards.Named("Benalish Marshal"), 0);
        Lands(game, "Plains", "Plains", "Plains", "Plains");
        var wrath = Put(game, Cards.Named("Wrath of God"), 0, Zone.Hand);
        Settle(game);
        var power = Characteristics.Of(game.State, game.State.Object(pup)).Power;
        Assert.Equal(2, power);
        Cast(game, wrath);
        Assert.Equal(Zone.Graveyard, game.State.Object(pup).Zone);
        Assert.Equal(20 + power, game.State.Player(P0).Life);
    }

    [Fact]
    public void PacksongPupWithoutALordGainsItsOwnPower()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var pup = Put(game, Cards.Named("Packsong Pup"), 0);
        Settle(game);
        game.MoveToZone(pup, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(21, game.State.Player(P0).Life);
    }
}
