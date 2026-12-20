using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "When you spend this mana to cast a dragon creature spell, you gain 2 life" (Scaled Nurturer), "… a spell with mana value 6
/// or greater, draw a card" (Gilanra) and "… it enters with an additional +1/+1 counter on it and gains hexproof until your next
/// turn" (Jade Orb of Dragonkind): a trigger the mana carries, only for a spell it names.
/// </summary>
public sealed class TimingManaSpentTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Creature(string name, string cost, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], 2, 2, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new PassiveAgent(), 0);
        game.Emit(new TurnBegan(2, P0));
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

    [Theory]
    [InlineData("Dragon", 22)]
    [InlineData("Bear", 20)]
    public void Scaled_nurturer_gains_life_for_a_dragon_only(string subtype, int life)
    {
        var game = Started();
        Put(game, Cards.Named("Scaled Nurturer"), 0);
        var spell = Put(game, Creature("Whelp", "{G}", subtype), 0, Zone.Hand);
        Cast(game, spell);

        Assert.Equal(Zone.Battlefield, game.State.Object(spell).Zone);
        Assert.Equal(life, game.State.Player(P0).Life);
    }

    [Theory]
    [InlineData("{5}{G}", 1)]
    [InlineData("{4}{G}", 0)]
    public void Gilanra_draws_for_a_spell_with_mana_value_six_or_more(string cost, int drawn)
    {
        var game = Started();
        Put(game, Cards.Named("Gilanra, Caller of Wirewood"), 0);
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Forest"), 0);
        var spell = Put(game, Creature("Giant", cost, "Giant"), 0, Zone.Hand);
        var hand = game.State.Player(P0).Hand.Count;
        Cast(game, spell);

        Assert.Equal(hand - 1 + drawn, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void Jade_orb_gives_the_dragon_a_counter_and_hexproof()
    {
        var game = Started();
        Put(game, Cards.Named("Jade Orb of Dragonkind"), 0);
        var dragon = Put(game, Creature("Whelp", "{G}", "Dragon"), 0, Zone.Hand);
        Cast(game, dragon);

        var obj = game.State.Object(dragon);
        Assert.Equal(Zone.Battlefield, obj.Zone);
        Assert.Equal(1, obj.CountersOf("+1/+1"));
        Assert.True(Characteristics.Of(game.State, obj).HasKeyword("Hexproof"));
        game.Emit(new TurnBegan(3, P1));
        Assert.True(Characteristics.Of(game.State, game.State.Object(dragon)).HasKeyword("Hexproof"));
        game.Emit(new TurnBegan(4, P0));
        Assert.False(Characteristics.Of(game.State, game.State.Object(dragon)).HasKeyword("Hexproof"));
    }
}
