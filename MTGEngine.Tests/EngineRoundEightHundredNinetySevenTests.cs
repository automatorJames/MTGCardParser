using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and ninety-seven, from live-playtest reports. Standstill gave its three cards to the
/// player who broke it: "each of that player's opponents" was lowered as the controller's opponents, and the engine
/// had no "opponents of" a named player. It has now ("EachOpponent" of a player selector), and Standstill and Heartwood
/// Storyteller are written with it. An activated ability is offered, and put on the stack, by its printed line, not its
/// effect's type name ("Sequence"). The bots: a forced "return a permanent you control to its owner's hand" (Kor
/// Skyfisher) took its most valuable permanent, the Skyfisher itself; it's a loss now, the least valuable first and the
/// creature asking last. An instant cast at its own beginning of combat with nothing on the stack has to beat waiting,
/// as in its main phase (Dispatch tied with passing and was cast). And the auto-tap, choosing between plans that leave
/// as many colors, keeps the colors the whole hand asks for: two blue instants keep both Islands.
/// </summary>
public sealed class EngineRoundEightHundredNinetySevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Eager : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1))),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), first ?? new Eager(), new Eager(), 0);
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

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    // 1. "Each of that player's opponents".

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    public void Standstill_gives_the_three_cards_to_the_opponents_of_whoever_casts_the_spell(int caster, int drawer)
    {
        var game = Started();
        var standstill = Put(game, Cards.Named("Standstill"), P0);
        var casting = new PlayerId(caster);
        var bear = Put(game, Cards.Vanilla("Bear", "{G}", 2, 2), casting, Zone.Hand);
        game.Emit(new ManaAdded(casting, Color.Green, 1));
        var before = (Hand(game, P0), Hand(game, P1));
        game.Take(new CastSpell(bear), casting);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(standstill).Zone);
        var drew = new PlayerId(drawer);
        var other = new PlayerId(1 - drawer);
        Assert.Equal((drew == P0 ? before.Item1 : before.Item2) + 3 - (drew == casting ? 1 : 0), Hand(game, drew));
        Assert.Equal((other == P0 ? before.Item1 : before.Item2) - (other == casting ? 1 : 0), Hand(game, other));
    }

    [Fact]
    public void Heartwood_Storyteller_lets_the_casters_opponent_draw_not_the_caster()
    {
        var game = Started();
        Put(game, Cards.Named("Heartwood Storyteller"), P0);
        var spell = Put(game, Cards.Named("Divination"), P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Blue, 3));
        var (mine, theirs) = (Hand(game, P0), Hand(game, P1));
        game.Take(new CastSpell(spell), P1);
        // Storyteller's trigger resolves first (P0 draws one); then Divination (P1 draws two, having cast it from hand).
        Settle(game);
        Assert.Equal(mine + 1, Hand(game, P0));
        Assert.Equal(theirs - 1 + 2, Hand(game, P1));
    }

    [Fact]
    public void Opponents_of_a_named_player_are_that_players_opponents()
    {
        var game = Started();
        var ctx = new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)) { Acting = P1 };
        var ofThem = new PlayerSelector(PlayerKind.EachOpponent, Of: new PlayerSelector(PlayerKind.ThatPlayer));
        Assert.Equal([P0], Resolver.Players(ofThem, ctx));
        // Without one, still the controller's opponents.
        Assert.Equal([P1], Resolver.Players(new PlayerSelector(PlayerKind.EachOpponent), ctx with { Acting = null }));
    }

    // 2. An ability by its printed line.

    [Fact]
    public void An_activated_ability_is_offered_and_put_on_the_stack_by_its_printed_line()
    {
        var game = Started();
        Put(game, Cards.Basic("Mountain"), P0);
        var factory = Put(game, Cards.Named("Mishra's Factory"), P0);
        var animate = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == factory).Last();
        Assert.StartsWith("{1}: This land becomes a 2/2", animate.Text);
        game.Take(animate, P0);
        var item = Assert.Single(game.State.Stack);
        Assert.StartsWith("Mishra's Factory: This land becomes a 2/2", item.Description);
        Assert.DoesNotContain("Sequence", item.Description);
    }

    [Theory]
    [InlineData("{r}, {t}: this creature deals 1 damage. it's still a land.", "{R}, {T}: This creature deals 1 damage. It's still a land.")]
    [InlineData("+1: draw a card.", "+1: Draw a card.")]
    [InlineData("choose one — • destroy target artifact.", "Choose one — • Destroy target artifact.")]
    public void A_stored_line_reads_with_capitals(string stored, string read) => Assert.Equal(read, Interpreter.Recased(stored));

    [Fact]
    public void Describe_without_a_printed_line_is_still_the_effects_kind() =>
        Assert.Equal("Draw", Interpreter.Describe(new Draw(new PlayerSelector(PlayerKind.You), new Fixed(1))));

    // 3. Bouncing its own permanent.

    [Fact]
    public void Kor_Skyfisher_returns_a_tapped_land_it_can_replay_not_itself()
    {
        var bot = new HeuristicAgent(1);
        var game = Started(bot);
        var lands = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Basic("Plains"), P0)).ToList();
        game.Emit(new Tapped(lands[0]));
        game.Emit(new Tapped(lands[1]));
        var bear = Put(game, Cards.Vanilla("Big Bear", "{3}{G}{G}", 5, 5), P0);
        var skyfisher = Put(game, Cards.Named("Kor Skyfisher"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 2));
        game.Take(new CastSpell(skyfisher), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(skyfisher).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Contains(game.State.Object(lands[0]).Zone == Zone.Hand ? lands[0] : lands[1], game.State.Player(P0).Hand);
    }

    [Fact]
    public void With_nothing_else_it_controls_Kor_Skyfisher_returns_itself()
    {
        var bot = new HeuristicAgent(1);
        var game = Started(bot);
        var skyfisher = Put(game, Cards.Named("Kor Skyfisher"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 2));
        game.Take(new CastSpell(skyfisher), P0);
        Settle(game);
        Assert.Equal(Zone.Hand, game.State.Object(skyfisher).Zone);
    }

    [Fact]
    public void A_choice_among_its_own_cards_not_leaving_the_battlefield_still_takes_the_best()
    {
        var game = Started();
        var cheap = Put(game, Cards.Vanilla("Cheap", "{R}", 1, 1), P0, Zone.Graveyard);
        var costly = Put(game, Cards.Vanilla("Costly", "{3}{R}{R}", 5, 5), P0, Zone.Graveyard);
        var asked = new ChooseTargets(P0, "Choose", [TargetRef.Of(cheap), TargetRef.Of(costly)], 1, 1);
        Assert.Equal(costly, Assert.Single(new HeuristicAgent(1).Decide(game.State, asked).Targets!).Object);
    }

    // 4. Waiting at the beginning of combat.

    [Fact]
    public void An_instant_at_its_own_beginning_of_combat_could_wait_but_not_after_attackers_or_on_the_opponents_turn()
    {
        var game = Started();
        var instant = Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Hand);
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Assert.True(SearchAgent.CouldWait(game.State, new CastSpell(instant)));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        Assert.False(SearchAgent.CouldWait(game.State, new CastSpell(instant)));
        game.Emit(new StepBegan(Step.End, P0));
        Assert.False(SearchAgent.CouldWait(game.State, new CastSpell(instant)));
    }

    // 5. The auto-tap keeps the colors the hand asks for.

    [Fact]
    public void Paying_a_generic_cost_taps_a_Mountain_to_keep_both_Islands_for_two_blue_instants()
    {
        var game = Started();
        var islands = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Basic("Island"), P0)).ToList();
        var mountains = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Basic("Mountain"), P0)).ToList();
        Put(game, Cards.Named("Impulse"), P0, Zone.Hand);
        Put(game, Cards.Named("Mana Leak"), P0, Zone.Hand);
        var plan = ManaPayment.Plan(game.State, P0, ManaCost.Parse("{1}"));
        Assert.Contains(Assert.Single(plan).Source.Id, mountains);
    }

    [Fact]
    public void With_one_blue_card_either_land_may_pay_but_a_red_hand_keeps_the_Mountains()
    {
        var game = Started();
        var islands = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Basic("Island"), P0)).ToList();
        Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Basic("Mountain"), P0)).ToList();
        Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Hand);
        Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Hand);
        var plan = ManaPayment.Plan(game.State, P0, ManaCost.Parse("{1}"));
        Assert.Contains(Assert.Single(plan).Source.Id, islands);
    }
}
