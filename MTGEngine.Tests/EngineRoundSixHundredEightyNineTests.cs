using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and eighty-nine (override batch 576): Calamity, Galloping Inferno - attacking while saddled, twice a tapped and
/// attacking copy of a nonlegendary creature that saddled it this turn, each sacrificed at the next end step; and Kiki-Jiki's copy is what
/// its delayed trigger sacrifices.
/// </summary>
public sealed class EngineRoundSixHundredEightyNineTests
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

    // Saddles Calamity in its first main phase when told to, then attacks with Calamity alone.
    sealed class Rider(bool saddle) : IDecisionMaker
    {
        bool _saddled;
        public ObjectId Calamity { get; set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction choose when saddle && !_saddled && state.Step == Step.Main1 && choose.Options.OfType<ActivateAbility>().FirstOrDefault(x => x.Source == Calamity) is { } act:
                    _saddled = true;
                    return DecisionResponse.Choose(choose.Options.IndexOf(act));
                case ChooseTargets targets:
                    return DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min)));
                case ChooseAttackers attackers:
                    return DecisionResponse.Of(attackers.Candidates.Where(x => x == Calamity));
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static (Game Game, ObjectId Goblin) Ride(bool saddle)
    {
        var rider = new Rider(saddle);
        var game = Started(rider, new PassiveAgent());
        rider.Calamity = Put(game, Cards.Named("Calamity, Galloping Inferno"), 0);
        var goblin = Put(game, Creature("Goblin", "{1}{R}", 2, 1, "Goblin"), 0);
        Settle(game);
        game.PlayTurn(P0);
        return (game, goblin);
    }

    static int GoblinCopiesMade(Game game) =>
        game.Log.OfType<ObjectCreated>().Count(x => x.Object.IsToken && x.Object.Card.Name == "Goblin");

    [Fact]
    public void SaddledItMakesTwoAttackingCopiesThatGoAtEndOfTurn()
    {
        var (game, goblin) = Ride(saddle: true);

        Assert.Equal(2, GoblinCopiesMade(game));
        Assert.DoesNotContain(game.State.Battlefield, x => x.IsToken);
        Assert.Equal(Zone.Battlefield, game.State.Object(goblin).Zone);
    }

    [Fact]
    public void UnsaddledNothing()
    {
        var (game, _) = Ride(saddle: false);

        Assert.Equal(0, GoblinCopiesMade(game));
    }

    [Fact]
    public void KikiJikiSacrificesTheCopyNotTheOriginal()
    {
        var game = Started(new Rider(false), new PassiveAgent());
        var kiki = Put(game, Cards.Named("Kiki-Jiki, Mirror Breaker"), 0);
        var goblin = Put(game, Creature("Goblin", "{1}{R}", 2, 1, "Goblin"), 0);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == kiki), P0);
        Settle(game);
        Assert.Single(game.State.Battlefield, x => x.IsToken && x.Card.Name == "Goblin");
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.DoesNotContain(game.State.Battlefield, x => x.IsToken);
        Assert.Equal(Zone.Battlefield, game.State.Object(goblin).Zone);
    }

    [Fact]
    public void OrthionsCopyGainsHasteNotTheOriginal()
    {
        var game = Started(new Rider(false), new PassiveAgent());
        Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Cards.Basic("Mountain"), 0);
        var orthion = Put(game, Cards.Named("Orthion, Hero of Lavabrink"), 0);
        var goblin = Put(game, Creature("Goblin", "{1}{R}", 2, 1, "Goblin"), 0);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == orthion), P0);
        Settle(game);

        var copy = game.State.Battlefield.Single(x => x.IsToken && x.Card.Name == "Goblin");
        Assert.True(Characteristics.Of(game.State, copy).HasKeyword("Haste"));
        Assert.False(Characteristics.Of(game.State, game.State.Object(goblin)).HasKeyword("Haste"));
    }
}
