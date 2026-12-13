using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and ninety (override batch 577): Backdraft - choose a player who cast a sorcery this turn (ChooseEffect Player
/// From a selector); half, rounded down, of the damage one of their sorceries dealt this turn (DamageDealtByOneSpell).
/// </summary>
public sealed class EngineRoundSixHundredNinetyTests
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

    // Takes every target offered, picks the spell whose label contains Prefer.
    sealed class Burner(string prefer) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsPlayer && x.Player == P1).Take(Math.Max(1, targets.Min))),
            ChooseOne one when one.Prompt.StartsWith("Choose one of those spells") => DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Contains(prefer)))),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static Game Burn(string prefer, params string[] sorceries)
    {
        var game = Started(new Burner(prefer), new PassiveAgent());
        for (var i = 0; i < 8; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        var draft = Put(game, Cards.Named("Backdraft"), 0, Zone.Hand);
        var spells = sorceries.Select(x => Put(game, Cards.Named(x), 0, Zone.Hand)).ToList();
        Settle(game);
        foreach (var spell in spells.Append(draft))
        {
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
            Settle(game);
        }
        return game;
    }

    [Fact]
    public void HalfOfTheChosenSorcerysDamageRoundedDown()
    {
        var game = Burn("Lava Axe", "Lava Spike", "Lava Axe");
        Assert.Equal(12, game.State.Player(P1).Life);
        Assert.Equal(18, game.State.Player(P0).Life);
    }

    [Fact]
    public void TheLesserSpellIfChosen()
    {
        var game = Burn("Lava Spike", "Lava Spike", "Lava Axe");

        Assert.Equal(19, game.State.Player(P0).Life);
    }

    [Fact]
    public void NoSorceryNoDamage()
    {
        var game = Burn("Lava Axe");

        Assert.Equal(20, game.State.Player(P0).Life);
        Assert.Equal(20, game.State.Player(P1).Life);
    }
}
