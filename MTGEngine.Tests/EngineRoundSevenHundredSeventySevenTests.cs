using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and seventy-seven, from simulate's checks at every priority: a permanent that became an aura (a licid)
/// goes to the graveyard once what it enchanted is gone (704.5m), and an aura for a creature card in a graveyard targets only creature
/// cards there.
/// </summary>
public sealed class EngineRoundSevenHundredSeventySevenTests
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

    [Fact]
    public void ALicidAuraGoesToTheGraveyardWhenItsCreatureLeaves()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var bear = Bear(game, 1);
        var licid = Put(game, Cards.Named("Calming Licid"), 0);
        Lands(game, "Plains", "Plains");
        Settle(game);
        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == licid), P0);
        Settle(game);
        Assert.Equal(bear, game.State.Object(licid).AttachedTo);

        game.MoveToZone(bear, Zone.Graveyard, P1);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(licid).Zone);
    }

    [Fact]
    public void ALicidTargetingItselfIsAnAuraOnNothingAndGoesToTheGraveyard()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var licid = Put(game, Cards.Named("Calming Licid"), 0);
        Lands(game, "Plains", "Plains");
        Settle(game);
        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == licid), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(licid).Zone);
    }

    [Fact]
    public void DanceOfTheDeadCantEnchantANoncreatureCard()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Lands(game, "Swamp", "Swamp");
        Put(game, Cards.Basic("Forest"), 1, Zone.Graveyard);
        Put(game, Cards.Named("Glorious Anthem"), 1, Zone.Graveyard);
        var dance = Put(game, Cards.Named("Dance of the Dead"), 0, Zone.Hand);
        Settle(game);

        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == dance);
    }

    [Fact]
    public void DanceOfTheDeadEnchantsACreatureCard()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Lands(game, "Swamp", "Swamp");
        Put(game, Cards.Named("Glorious Anthem"), 1, Zone.Graveyard);
        var bear = Bear(game, 1);
        game.MoveToZone(bear, Zone.Graveyard, P1);
        var dance = Put(game, Cards.Named("Dance of the Dead"), 0, Zone.Hand);
        Settle(game);

        Cast(game, dance);

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(bear, game.State.Object(dance).AttachedTo);
    }
}
