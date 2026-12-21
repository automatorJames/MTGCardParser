using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// What you did this turn, counted or asked: "the number of nontoken creatures you had enter the battlefield under your control this
/// turn" (Gyome), "the number of tokens you created this turn" (Thalisse), "for each nontoken creature you controlled that died this
/// turn" (Tobias), "for each creature you controlled that dealt combat damage to a player this turn" (Excess), "each creature you
/// control that didn't attack or enter this turn" (The Fifth Doctor), "if a counter was put on wakka this turn" (Wakka) and "if you've
/// cast both a creature spell and a noncreature spell this turn" (Fae Offering).
/// </summary>
public sealed class MomentThisTurnHistoryTests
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

    static CardDefinition Creature(string name, int power) =>
        new(name, ManaCost.Parse("{1}"), [], ["Creature"], [], power, power, null, [], [], []);

    static CardDefinition Sorcery(string name) =>
        new(name, ManaCost.Parse("{1}"), [], ["Sorcery"], [], null, null, null, [], [], []);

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

    static void EndStep(Game game, PlayerId whose)
    {
        game.Emit(new StepBegan(Step.End, whose));
        Settle(game);
    }

    static int Tokens(Game game, PlayerId player, string name) =>
        game.State.Objects.Values.Count(x => x.Zone == Zone.Battlefield && x.Controller == player && x.Card.Name.Contains(name, StringComparison.OrdinalIgnoreCase));

    static void Cast(Game game, PlayerId player, ObjectId card)
    {
        game.MoveToZone(card, Zone.Stack, player);
        game.Emit(new SpellCast(new StackItem(game.State.NextStackId, player, card, StackKind.Spell, [], [], Spell: card)));
        game.MoveToZone(card, Zone.Graveyard);
    }

    [Fact]
    public void Gyome_counts_nontoken_creatures_that_entered_under_your_control_even_if_gone()
    {
        var game = Started();
        Put(game, Cards.Named("Gyome, Master Chef"), 0);
        var gone = Put(game, Creature("Bear", 2), 0);
        Put(game, Creature("Elk", 2), 0);
        game.MoveToZone(gone, Zone.Graveyard, P0);
        Put(game, Creature("Ox", 2), 1);
        game.CreateToken(new TokenSpec(Types: ["Creature"], Subtypes: ["Squirrel"], Power: new Fixed(1), Toughness: new Fixed(1)), P0);
        EndStep(game, P0);

        // Gyome itself, the bear and the elk: not the opponent's ox, nor the token.
        Assert.Equal(3, Tokens(game, P0, "Food"));
    }

    [Fact]
    public void Thalisse_makes_a_spirit_for_each_token_you_created_this_turn()
    {
        var game = Started();
        Put(game, Cards.Named("Thalisse, Reverent Medium"), 0);
        game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0);
        game.CreateToken(new TokenSpec(Predefined: "Food"), P0);
        game.CreateToken(new TokenSpec(Predefined: "Food"), P1);
        EndStep(game, P0);

        Assert.Equal(2, Tokens(game, P0, "Spirit"));
    }

    [Fact]
    public void Thalisse_makes_nothing_when_you_created_no_tokens()
    {
        var game = Started();
        Put(game, Cards.Named("Thalisse, Reverent Medium"), 0);
        game.CreateToken(new TokenSpec(Predefined: "Food"), P1);
        EndStep(game, P0);

        Assert.Equal(0, Tokens(game, P0, "Spirit"));
    }

    [Fact]
    public void Tobias_counts_only_your_nontoken_creatures_that_died()
    {
        var game = Started();
        var tobias = Put(game, Cards.Named("Tobias, Doomed Conqueror"), 0);
        var mine = Put(game, Creature("Bear", 2), 0);
        var theirs = Put(game, Creature("Ox", 2), 1);
        var token = game.CreateToken(new TokenSpec(Types: ["Creature"], Subtypes: ["Squirrel"], Power: new Fixed(1), Toughness: new Fixed(1)), P0);
        game.MoveToZone(mine, Zone.Graveyard, P0);
        game.MoveToZone(theirs, Zone.Graveyard, P1);
        game.MoveToZone(token, Zone.Graveyard, P0);
        game.MoveToZone(tobias, Zone.Graveyard, P0);
        Settle(game);

        // The bear and Tobias himself.
        Assert.Equal(2, Tokens(game, P0, "Zombie"));
    }

    [Fact]
    public void Excess_counts_your_creatures_that_dealt_combat_damage_to_a_player_including_one_since_gone()
    {
        var game = Started();
        var bear = Put(game, Creature("Bear", 2), 0);
        var elk = Put(game, Creature("Elk", 2), 0);
        Put(game, Creature("Idle", 2), 0);
        var ox = Put(game, Creature("Ox", 2), 1);
        game.DealDamage(bear, TargetRef.Of(P1), 2, combat: true);
        game.DealDamage(elk, TargetRef.Of(P1), 2, combat: true);
        game.DealDamage(ox, TargetRef.Of(P0), 2, combat: true);
        game.MoveToZone(elk, Zone.Graveyard, P0);
        var excess = Cards.Named("Indulge // Excess").Back.Abilities.OfType<SpellAbility>().Single(x => x.Effect is CreateTokens);
        var ctx = new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        Interpreter.Execute(excess.Effect, ctx);

        Assert.Equal(2, Tokens(game, P0, "Treasure"));
    }

    [Fact]
    public void The_fifth_doctor_rewards_creatures_that_neither_attacked_nor_entered()
    {
        var game = Started();
        var doctor = Put(game, Cards.Named("The Fifth Doctor"), 0);
        game.Emit(new TurnBegan(4, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        var attacker = Put(game, Creature("Bear", 2), 0);
        var newcomer = Put(game, Creature("Elk", 2), 0);
        game.Emit(new TurnBegan(6, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [attacker], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker, TargetRef.Of(P1))));
        var entered = Put(game, Creature("Ox", 2), 0);
        EndStep(game, P0);

        Assert.Equal(1, game.State.Object(doctor).CountersOf("+1/+1"));
        Assert.Equal(1, game.State.Object(newcomer).CountersOf("+1/+1"));
        Assert.Equal(0, game.State.Object(attacker).CountersOf("+1/+1"));
        Assert.Equal(0, game.State.Object(entered).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Wakka_spreads_counters_only_after_one_was_put_on_wakka(bool countered, int expected)
    {
        var game = Started();
        var wakka = Put(game, Cards.Named("Wakka, Devoted Guardian"), 0);
        var bear = Put(game, Creature("Bear", 2), 0);
        game.Emit(new TurnBegan(4, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        if (countered)
            game.Emit(new CountersChanged(wakka, "+1/+1", 1));
        EndStep(game, P0);

        Assert.Equal(expected, game.State.Object(bear).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(true, false, 0)]
    [InlineData(false, true, 0)]
    public void Fae_offering_needs_both_a_creature_and_a_noncreature_spell(bool creature, bool noncreature, int expected)
    {
        var game = Started();
        Put(game, Cards.Named("Fae Offering"), 0);
        if (creature)
            Cast(game, P0, Put(game, Creature("Bear", 2), 0, Zone.Hand));
        if (noncreature)
            Cast(game, P0, Put(game, Sorcery("Ponder"), 0, Zone.Hand));
        EndStep(game, P1);

        Assert.Equal(expected, Tokens(game, P0, "Clue"));
        Assert.Equal(expected, Tokens(game, P0, "Treasure"));
    }
}
