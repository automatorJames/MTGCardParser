using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and ninety-six, from live-playtest reports. Cracked Skull's "when enchanted creature is
/// dealt damage, destroy it" destroyed the source of the damage (a Room that dealt it; a spell, already gone, so
/// nothing): "is dealt damage" bound nothing to its subject, so "it" fell to the trigger's subject, the source. It binds
/// the creature dealt damage now (and "is dealt excess damage" too). The bots: an aura's target had no known purpose (the
/// engine asks with a copy of its enchant selector, which no effect holds), so the search tried Cracked Skull on its own
/// creature and noise picked it; an aura is judged now by what its lines do to "enchanted creature". Choosing among the
/// opponent's cards ("look at target player's hand, choose a nonland card, that player discards it") took the cheapest,
/// as from its own hand; it takes the most valuable. And a card castable at instant speed, cast in its own main phase
/// with nothing on the stack, has to beat waiting by a point (Nowhere to Run tied with passing and was cast).
/// </summary>
public sealed class EngineRoundEightHundredNinetySixTests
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

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new Eager(), new Eager(), 0);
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

    static CardDefinition Bear(string name = "Bear", int toughness = 4) => Cards.Vanilla(name, "{1}{G}", 2, toughness);

    /// <summary>Cracked Skull on P1's 2/4, and a creature of P0's to deal it damage.</summary>
    static (Game Game, ObjectId Enchanted, ObjectId Dealer) Skulled()
    {
        var game = Started();
        var enchanted = Put(game, Bear("Victim"), P1);
        var dealer = Put(game, Bear("Dealer"), P0);
        var skull = Put(game, Cards.Named("Cracked Skull"), P0);
        game.Emit(new Attached(skull, enchanted));
        Settle(game);
        return (game, enchanted, dealer);
    }

    // 1. "When enchanted creature is dealt damage, destroy it": the creature, not what dealt the damage.

    [Fact]
    public void Cracked_Skull_destroys_the_enchanted_creature_when_its_dealt_damage()
    {
        var (game, enchanted, dealer) = Skulled();
        game.DealDamage(dealer, TargetRef.Of(enchanted), 1, combat: false);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(enchanted)?.Zone ?? Zone.Graveyard);
        Assert.Equal(Zone.Battlefield, game.State.Object(dealer).Zone);
    }

    [Fact]
    public void Damage_to_another_creature_doesnt_trigger_it()
    {
        var (game, enchanted, dealer) = Skulled();
        var other = Put(game, Bear("Bystander"), P1);
        game.DealDamage(dealer, TargetRef.Of(other), 1, combat: false);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(enchanted).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(dealer).Zone);
    }

    // 2. An aura's target, judged by what the aura does to the enchanted creature.

    static TargetPurpose AuraPurpose(string aura)
    {
        var game = Started();
        var card = Put(game, Cards.Named(aura), P0, Zone.Hand);
        var mine = Put(game, Bear("Mine"), P0);
        var theirs = Put(game, Bear("Theirs"), P1);
        return TargetIntent.Of(game.State, new ChooseTargets(P0, "Choose a target", [TargetRef.Of(mine), TargetRef.Of(theirs)], 1, 1, card));
    }

    [Theory]
    [InlineData("Cracked Skull", Intent.Harm)]
    [InlineData("Pacifism", Intent.Harm)]
    [InlineData("Control Magic", Intent.Harm)]
    [InlineData("Holy Strength", Intent.Help)]
    [InlineData("Rancor", Intent.Help)]
    public void An_auras_target_is_judged_by_what_it_does_to_the_enchanted_creature(string aura, Intent intent) =>
        Assert.Equal(intent, AuraPurpose(aura).Intent);

    [Fact]
    public void The_heuristic_bot_puts_a_harmful_aura_on_the_opponents_creature_and_a_helpful_one_on_its_own()
    {
        foreach (var (aura, onMine) in new[] { ("Cracked Skull", false), ("Holy Strength", true) })
        {
            var game = Started();
            var card = Put(game, Cards.Named(aura), P0, Zone.Hand);
            var mine = Put(game, Bear("Mine"), P0);
            var theirs = Put(game, Bear("Theirs"), P1);
            var asked = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(mine), TargetRef.Of(theirs)], 1, 1, card);
            var chosen = Assert.Single(new HeuristicAgent(1).Decide(game.State, asked).Targets!);
            Assert.Equal(onMine ? mine : theirs, chosen.Object);
        }
    }

    // 3. Choosing among the opponent's cards: the most valuable.

    [Fact]
    public void From_the_opponents_hand_it_chooses_the_costliest_spell_not_the_cheapest()
    {
        var game = Started();
        var cheap = Put(game, Cards.Vanilla("Cheap", "{R}", 1, 1), P1, Zone.Hand);
        var costly = Put(game, Cards.Vanilla("Costly", "{3}{R}{R}", 5, 5), P1, Zone.Hand);
        var land = Put(game, Cards.Basic("Mountain"), P1, Zone.Hand);
        var asked = new ChooseTargets(P0, "Choose cards", [TargetRef.Of(cheap), TargetRef.Of(land), TargetRef.Of(costly)], 0, 1);
        Assert.Equal(costly, Assert.Single(new HeuristicAgent(1).Decide(game.State, asked).Targets!).Object);
    }

    [Fact]
    public void From_its_own_cards_it_still_keeps_the_best()
    {
        var game = Started();
        var cheap = Put(game, Cards.Vanilla("Cheap", "{R}", 1, 1), P0, Zone.Graveyard);
        var costly = Put(game, Cards.Vanilla("Costly", "{3}{R}{R}", 5, 5), P0, Zone.Graveyard);
        var asked = new ChooseTargets(P0, "Choose cards", [TargetRef.Of(cheap), TargetRef.Of(costly)], 0, 1);
        Assert.Equal(costly, Assert.Single(new HeuristicAgent(1).Decide(game.State, asked).Targets!).Object);
    }

    // 4. A card castable at instant speed can wait.

    [Fact]
    public void An_instant_or_flash_card_in_its_own_main_phase_could_wait_and_a_sorcery_couldnt()
    {
        var game = Started();
        var instant = Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Hand);
        var flash = Put(game, Cards.Named("Nowhere to Run"), P0, Zone.Hand);
        var sorcery = Put(game, Cards.Named("Divination"), P0, Zone.Hand);
        Assert.True(SearchAgent.CouldWait(game.State, new CastSpell(instant)));
        Assert.True(SearchAgent.CouldWait(game.State, new CastSpell(flash)));
        Assert.False(SearchAgent.CouldWait(game.State, new CastSpell(sorcery)));
        Assert.False(SearchAgent.CouldWait(game.State, new PassPriority()));
        // In combat, or with something on the stack, now may be the moment.
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        Assert.False(SearchAgent.CouldWait(game.State, new CastSpell(instant)));
    }
}
