using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and seventy-nine: override batch 83 — damage dealt to either of two recipients, by the creature it
/// then names — and the creatures that attacked this turn, untapped at the beginning of the combat an effect added.
/// </summary>
public sealed class EngineRoundOneHundredSeventyNineTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the first option; passes priority.</summary>
    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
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

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static int OnBattlefield(Game game, string name) => game.State.Battlefield.Count(x => x.Card.Name == name || x.Card.Subtypes.Contains(name));

    [Fact]
    public void MangarasEquityHitsBackACreatureOfTheChosenColorThatDamagesYouOrAWhiteCreatureOfYours()
    {
        var game = Started();
        var equity = Put(game, Cards.Named("Mangara's Equity"), 0);
        // "As this enchantment enters, choose black or red."
        game.Emit(new ChoiceRecorded(equity, "Color", "Red"));
        var red = Put(game, Cards.Vanilla("Red Ogre", "{3}{R}", 5, 5), 1);
        var black = Put(game, Cards.Vanilla("Black Ogre", "{3}{B}", 5, 5), 1);
        var knight = Put(game, Cards.Vanilla("White Knight", "{1}{W}", 2, 2), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 0);

        game.DealDamage(red, TargetRef.Of(P0), 2, combat: false);
        Settle(game);
        Assert.Equal(2, game.State.Object(red).Damage);

        game.DealDamage(red, TargetRef.Of(knight), 1, combat: false);
        Settle(game);
        Assert.Equal(3, game.State.Object(red).Damage);

        // A creature of another color, or damage to a creature that isn't white, sets nothing off.
        game.DealDamage(black, TargetRef.Of(P0), 2, combat: false);
        game.DealDamage(red, TargetRef.Of(bear), 1, combat: false);
        Settle(game);
        Assert.Equal(0, game.State.Object(black).Damage);
        Assert.Equal(3, game.State.Object(red).Damage);
    }

    /// <summary>Casts its spell at the first chance; attacks with everything it may; never blocks; says yes.</summary>
    sealed class Warmonger : IDecisionMaker
    {
        bool _cast;

        public ObjectId? Spell { get; set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction act when !_cast && act.Options.FindIndex(x => x is CastSpell cast && cast.Card == Spell) is var i and >= 0:
                    _cast = true;
                    return DecisionResponse.Choose(i);
                case ChooseAttackers attackers:
                    return DecisionResponse.Of(attackers.Candidates);
                case ChooseTargets targets:
                    return DecisionResponse.Of(targets.Candidates.Take(targets.Max));
                case YesNo:
                    return new DecisionResponse(Yes: true);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse(Blocks: []);
            }
        }
    }

    [Fact]
    public void WorldAtWarUntapsTheAttackersAtTheBeginningOfTheCombatItAddsNotTheOneBefore()
    {
        // Cast in the first main phase: the regular combat comes first, and the untap waits for the combat after the second main phase.
        var us = new Warmonger();
        var game = Started(us, new Warmonger());
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Cards.Named("Grizzly Bears"), 0);
        us.Spell = Put(game, Cards.Named("World at War"), 0, Zone.Hand);

        game.PlayTurn(P0);

        Assert.Equal(2, game.Log.OfType<AttackersDeclared>().Count(x => x.Player == P0 && x.Attackers.Count > 0));
        Assert.Equal(16, game.P1().Life);
    }
}
