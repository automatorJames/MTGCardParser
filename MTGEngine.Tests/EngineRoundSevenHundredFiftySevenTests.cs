using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and fifty-seven: a filter that lists kinds ("target artifact creature or black creature", "noncreature
/// artifact or noncreature enchantment", "enchantment, tapped artifact, or tapped creature", "a basic land card or gate card",
/// "creatures and nonbasic lands") is read as one of them (Filters.Alternatives); before, every item had to hold at once, so
/// almost nothing matched.
/// </summary>
public sealed class EngineRoundSevenHundredFiftySevenTests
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

    static CardDefinition Thing(string name, params string[] types) =>
        new(name, ManaCost.Parse("{2}"), [], [.. types], [], null, null, null, [], [], []);

    static CardDefinition Land(string name, params string[] subtypes) =>
        new(name, ManaCost.Parse(""), [], ["Land"], [.. subtypes], null, null, null, [], [], []);

    static bool Offered(Game game, ObjectId source) =>
        game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == source);

    [Fact]
    public void HaywireMiteExilesANoncreatureArtifact()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var mite = Put(game, Cards.Named("Haywire Mite"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        var totem = Put(game, Thing("Totem", "Artifact"), 1);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mite), P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(totem).Zone);
    }

    [Fact]
    public void HaywireMiteTakesANoncreatureEnchantmentToo()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var mite = Put(game, Cards.Named("Haywire Mite"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Thing("Charm", "Enchantment"), 1);
        Settle(game);

        Assert.True(Offered(game, mite));
    }

    [Fact]
    public void HaywireMiteHasNoTargetInAnArtifactCreature()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var mite = Put(game, Cards.Named("Haywire Mite"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, new CardDefinition("Golem", ManaCost.Parse("{3}"), [], ["Artifact", "Creature"], [], 3, 3, null, [], [], []), 1);
        Settle(game);

        Assert.False(Offered(game, mite));
    }

    static (Game Game, ObjectId Purge) PurgeGame(params CardDefinition[] theirs)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Put(game, Cards.Basic("Plains"), 0);
        Put(game, Cards.Basic("Plains"), 0);
        var purge = Put(game, Cards.Named("Purge"), 0, Zone.Hand);
        foreach (var card in theirs)
            Put(game, card, 1);
        Settle(game);
        return (game, purge);
    }

    [Fact]
    public void PurgeDestroysABlackCreature()
    {
        var (game, purge) = PurgeGame(Creature("Shade", "{B}", 1, 1));
        var shade = game.State.Battlefield.Single(x => x.Card.Name == "Shade").Id;

        Cast(game, purge);

        Assert.Equal(Zone.Graveyard, game.State.Object(shade).Zone);
    }

    [Fact]
    public void PurgeDestroysAnArtifactCreature()
    {
        var (game, purge) = PurgeGame(new CardDefinition("Golem", ManaCost.Parse("{3}"), [], ["Artifact", "Creature"], [], 3, 3, null, [], [], []));
        var golem = game.State.Battlefield.Single(x => x.Card.Name == "Golem").Id;

        Cast(game, purge);

        Assert.Equal(Zone.Graveyard, game.State.Object(golem).Zone);
    }

    [Fact]
    public void PurgeCantTargetAGreenCreature()
    {
        var (game, purge) = PurgeGame(Creature("Bear", "{1}{G}", 2, 2));

        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == purge);
    }

    [Fact]
    public void NahiriCanExileAnUntappedEnchantment()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var nahiri = Put(game, Cards.Named("Nahiri, the Harbinger"), 0);
        game.Emit(new CountersChanged(nahiri, "loyalty", 4));
        var charm = Put(game, Thing("Charm", "Enchantment"), 1);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == nahiri && x.Text.StartsWith("[-2]")), P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(charm).Zone);
    }

    [Fact]
    public void NahiriCantExileAnUntappedArtifact()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var nahiri = Put(game, Cards.Named("Nahiri, the Harbinger"), 0);
        game.Emit(new CountersChanged(nahiri, "loyalty", 4));
        Put(game, Thing("Totem", "Artifact"), 1);
        Settle(game);

        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == nahiri && x.Text.StartsWith("[-2]"));
    }

    [Fact]
    public void ThaliaTapsTheirNonbasicLandsButNotBasics()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Put(game, Cards.Named("Thalia, Heretic Cathar"), 0);
        Settle(game);

        var vault = Put(game, Land("Vault"), 1);
        var plains = Put(game, Cards.Basic("Plains"), 1);
        Settle(game);

        Assert.True(game.State.Object(vault).Tapped);
        Assert.False(game.State.Object(plains).Tapped);
    }

    [Fact]
    public void OpenTheGatesFindsAGate()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        foreach (var id in game.State.Player(P0).Library.ToList())
            game.Emit(new ZoneMoved(id, Zone.Library, Zone.Exile, P0));
        var gate = Put(game, Land("Gate", "Gate"), 0, Zone.Library);
        Put(game, Cards.Basic("Forest"), 0);
        var spell = Put(game, Cards.Named("Open the Gates"), 0, Zone.Hand);
        Settle(game);

        Cast(game, spell);

        Assert.Equal(Zone.Hand, game.State.Object(gate).Zone);
    }
}
