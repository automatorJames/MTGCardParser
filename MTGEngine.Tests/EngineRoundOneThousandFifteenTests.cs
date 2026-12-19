using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandFifteenTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start(IDecisionMaker agent = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, agent ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    // Batch 1014: paying {3}{R} tapped Azcanta, the Sunken Ruin (a transformed enchantment with "{2}{u}, {t}: look at the top
    // four cards") while plain lands were untapped: the land with a tap ability of its own wasn't seen as a land.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_transformed_land_with_a_tap_ability_is_tapped_for_mana_last(bool spare)
    {
        var game = Start();
        var azcanta = Put(game, Cards.Named("Search for Azcanta // Azcanta, the Sunken Ruin"), P0, Zone.Battlefield);
        game.Emit(new Transformed(azcanta));
        Assert.Contains("Land", Characteristics.Of(game.State, game.State.Object(azcanta)).Types);
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        // (The game's lands: a Forest beside the Islands, so keeping colors spread swapped Azcanta in for an Island.)
        if (spare)
            Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        foreach (var _ in Enumerable.Range(0, spare ? 5 : 2))
            Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        var plan = ManaPayment.Plan(game.State, P0, ManaCost.Parse("{3}{R}"));
        Assert.NotNull(plan);
        // Negative case: with just enough lands, Azcanta pays too.
        Assert.Equal(!spare, plan.Any(x => x.Source.Id == azcanta));
    }

    // Batch 1014: Kitesail Larcenist with nothing of its controller's chosen ("for each player, choose up to one other target
    // artifact or creature that player controls") made itself a Treasure: "the chosen permanents" with that slot empty fell
    // back to what the enters trigger was about, the Larcenist.
    sealed class Picker(Func<ImmutableList<TargetRef>, ImmutableList<TargetRef>> pick) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets ? DecisionResponse.Of(pick(targets.Candidates)) : new PassiveAgent().Decide(state, decision);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Kitesail_Larcenist_with_a_slot_left_empty_stays_a_creature(bool mineChosen, bool theirsChosen)
    {
        ObjectId mine = default, theirs = default;
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("A", (Cards.Basic("Forest"), 30)),
            new Picker(candidates => candidates.Where(x => mineChosen && x == TargetRef.Of(mine) || theirsChosen && x == TargetRef.Of(theirs)).ToImmutableList()), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        mine = Put(game, Cards.Vanilla("My Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Battlefield);
        theirs = Put(game, Cards.Vanilla("Their Bear", "{1}{G}", 2, 2, "Bear"), P1, Zone.Battlefield);
        var larcenist = Put(game, Cards.Named("Kitesail Larcenist"), P0, Zone.Hand);
        game.MoveToZone(larcenist, Zone.Battlefield, P0);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        Assert.True(Characteristics.Of(game.State, game.State.Object(larcenist)).IsCreature);
        // Negative case: what was chosen becomes a Treasure.
        Assert.Equal(mineChosen, Characteristics.Of(game.State, game.State.Object(mine)).Subtypes.Contains("Treasure"));
        Assert.Equal(theirsChosen, Characteristics.Of(game.State, game.State.Object(theirs)).Subtypes.Contains("Treasure"));
    }

    // Batch 1014: Breeches, Eager Pillager's "• exile the top card of your library. You may play it this turn." exiled a land the
    // player then couldn't play.
    [Fact]
    public void Breeches_exiled_card_may_be_played_this_turn()
    {
        var game = Start();
        var breeches = Put(game, Cards.Named("Breeches, Eager Pillager"), P0, Zone.Battlefield);
        var land = Put(game, Cards.Basic("Island"), P0, Zone.Library);
        var next = Put(game, Cards.Basic("Mountain"), P0, Zone.Library);
        game.Emit(new LibraryShuffled(P0, [land, next, .. game.State.Players[0].Library.Where(x => x != land && x != next)]));
        var mode = game.State.Object(breeches).Card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<Mode>()
            .First(x => MTGRulesIR.Lowering.NodeWalker.Nodes(x.Effect).Any(n => n is Exile));
        // (As the trigger resolves: about the Pirate that attacked, here Breeches.)
        Interpreter.Execute(mode.Effect, new EffectContext(game, P0, breeches, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), TriggerSubject: TargetRef.Of(breeches)));
        Assert.Equal(Zone.Exile, game.State.Object(land).Zone);
        Assert.Contains(game.LegalActions(P0), x => x is PlayLand { Card: var c } && c == land);
        // Negative case: the card under it, not exiled, isn't.
        Assert.DoesNotContain(game.LegalActions(P0), x => x is PlayLand { Card: var c } && c == next);
    }

    // Batch 1014: Search for Azcanta's transform asked "You may: then if you have seven or more cards in your graveyard, you may
    // transform search for azcanta".
    [Theory]
    [InlineData("then if you have seven or more cards in your graveyard, you may transform search for azcanta", "You may transform Search for Azcanta?")]
    [InlineData("you may draw a card", "You may draw a card?")]
    // Negative case: a sentence with no "you may" of its own keeps the general form.
    [InlineData("its controller may draw a card", "You may: its controller may draw a card")]
    public void A_may_after_a_met_condition_asks_the_may_alone(string sentence, string asked) =>
        Assert.Equal(asked, Interpreter.MayPrompt(sentence, "Search for Azcanta // Azcanta, the Sunken Ruin"));

    // Backlog (ovr 661): "target land or nonblack creature" lowered as a creature that's a land or nonblack, so Befoul could
    // target no land; now each listed type is a kind of its own and only the last item narrows the noun.
    [Fact]
    public void Befoul_targets_a_land_or_a_nonblack_creature()
    {
        var game = Start();
        var befoul = Put(game, Cards.Named("Befoul"), P0, Zone.Hand);
        var land = Put(game, Cards.Basic("Forest"), P1, Zone.Battlefield);
        var green = Put(game, Cards.Vanilla("Green Bear", "{1}{G}", 2, 2, "Bear"), P1, Zone.Battlefield);
        var black = Put(game, Cards.Vanilla("Black Rat", "{1}{B}", 1, 1, "Rat"), P1, Zone.Battlefield);
        var slot = Assert.Single(TargetSlots.Of(game.State.Object(befoul).Card.Abilities.OfType<SpellAbility>().Select(x => x.Effect)));
        var candidates = TargetSlots.Candidates(slot, game, P0, befoul);
        Assert.Contains(TargetRef.Of(land), candidates);
        Assert.Contains(TargetRef.Of(green), candidates);
        // Negative case: a black creature isn't one.
        Assert.DoesNotContain(TargetRef.Of(black), candidates);
    }
}
