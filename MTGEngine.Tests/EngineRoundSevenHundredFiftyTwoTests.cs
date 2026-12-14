using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and fifty-two (override batch 638): Takklemaggot - when the enchanted creature dies, its controller chooses a
/// creature for it; it returns under your control attached to that creature, or with none, as a non-Aura enchantment (ChangeZone "NonAura":
/// a copy of itself without the Aura subtype and enchant ability) that deals 1 damage to that player at their upkeep, "that player" fixed
/// as it returns.
/// </summary>
public sealed class EngineRoundSevenHundredFiftyTwoTests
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

    static (Game Game, ObjectId Maggot, ObjectId? Other) Dies(bool another)
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var victim = Put(game, Creature("Ox", "{1}{W}", 2, 4), 1);
        ObjectId? other = another ? Put(game, Creature("Boar", "{1}{G}", 3, 3), 1) : null;
        var maggot = Put(game, Cards.Named("Takklemaggot"), 0);
        game.Emit(new Attached(maggot, victim));
        Settle(game);
        game.Emit(new ZoneMoved(victim, Zone.Battlefield, Zone.Graveyard, P1));
        Settle(game);
        return (game, maggot, other);
    }

    [Fact]
    public void ItMovesToTheCreatureThatPlayerChooses()
    {
        var (game, maggot, other) = Dies(another: true);

        var moved = game.State.Object(maggot);
        Assert.Equal(Zone.Battlefield, moved.Zone);
        Assert.Equal(other, moved.AttachedTo);
        Assert.Equal(P0, moved.Controller);
        Assert.True(moved.Card.IsAura);
    }

    [Fact]
    public void WithNoneItStaysAsANonAuraEnchantment()
    {
        var (game, maggot, _) = Dies(another: false);

        var stays = game.State.Object(maggot);
        Assert.Equal(Zone.Battlefield, stays.Zone);
        Assert.Null(stays.AttachedTo);
        Assert.False(stays.Card.IsAura);
        Assert.DoesNotContain(stays.Card.Abilities, x => x is EnchantAbility);
    }

    [Fact]
    public void ThenItHurtsThatPlayerAtTheirUpkeepOnly()
    {
        var (game, _, _) = Dies(another: false);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(20, game.State.Player(P0).Life);
        Assert.Equal(20, game.State.Player(P1).Life);

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);
        Assert.Equal(20, game.State.Player(P0).Life);
        Assert.Equal(19, game.State.Player(P1).Life);
    }
}
