using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and seventy-four, from Sonnet subagent playtests.
/// </summary>
public sealed class EngineRoundNineHundredSeventyFourTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    [Theory]
    [InlineData("Sigil of Sleep", Intent.Help)]
    [InlineData("Pacifism", Intent.Harm)]
    public void An_aura_rewarding_the_enchanted_creatures_damage_goes_on_ones_own(string aura, Intent intent)
    {
        // Search put Sigil of Sleep on the opponent's Arcbound Ravager.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var card = Put(game, Cards.Named(aura), P0, Zone.Hand);
        var mine = Put(game, Cards.Named("Grizzly Bears"), P0);
        var theirs = Put(game, Cards.Named("Grizzly Bears"), P1);
        Assert.Equal(intent, TargetIntent.Of(game.State, new ChooseTargets(P0, "Choose a target", [TargetRef.Of(mine), TargetRef.Of(theirs)], 1, 1, card)).Intent);
    }

    [Fact]
    public void Cycling_for_life_is_offered_as_printed()
    {
        // Street Wraith's cycling read "Cycling paycost".
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var wraith = Put(game, Cards.Named("Street Wraith"), P0, Zone.Hand);
        var cycling = Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == wraith);
        Assert.Contains("pay 2 life", cycling.Text);
        Assert.DoesNotContain("paycost", cycling.Text);
    }

    [Theory]
    [InlineData(Step.Main2, true)]
    [InlineData(Step.Main1, false)]
    public void The_bots_dont_tap_down_in_their_own_second_main(Step step, bool pointless)
    {
        // Search tapped the opponent's Watery Grave with Icy Manipulator in its main 2.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(step, P0));
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Plains"), P0);
        var icy = Put(game, Cards.Named("Icy Manipulator"), P0);
        Put(game, Cards.Basic("Island"), P1);
        var tap = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == icy);
        Assert.Equal(pointless, Restraint.Pointless(game.State, P0, tap));
    }

    [Fact]
    public void A_mana_aura_goes_on_ones_own_land()
    {
        // Search put Wolfwillow Haven on the opponent's Island three times.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var haven = Put(game, Cards.Named("Wolfwillow Haven"), P0, Zone.Hand);
        var mine = Put(game, Cards.Basic("Forest"), P0);
        var theirs = Put(game, Cards.Basic("Island"), P1);
        Assert.Equal(Intent.Help, TargetIntent.Of(game.State, new ChooseTargets(P0, "Choose a target", [TargetRef.Of(mine), TargetRef.Of(theirs)], 1, 1, haven)).Intent);
    }

    [Theory]
    [InlineData("Old-Growth Troll", 0)]
    [InlineData("Craw Wurm", 1)]
    public void What_returns_as_an_aura_didnt_enter_as_a_creature(string card, int drawn)
    {
        // Both Old-Growth Trolls came back as auras, and Kiora, Behemoth Beckoner drew for each.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Eager(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Basic("Forest"), P0);
        Put(game, Cards.Named("Kiora, Behemoth Beckoner"), P0);
        var hand = game.State.Player(P0).Hand.Count;
        if (card == "Old-Growth Troll")
        {
            var troll = Put(game, Cards.Named(card), P0);
            game.CheckStateAndTriggers();
            game.ResolveStack();
            hand = game.State.Player(P0).Hand.Count;
            game.Destroy(troll);
            game.CheckStateAndTriggers();
            game.ResolveStack();
            Assert.Equal(Zone.Battlefield, game.State.Object(troll).Zone);
            Assert.False(Characteristics.Of(game.State, game.State.Object(troll)).IsCreature);
        }
        else
        {
            Put(game, Cards.Named(card), P0);
        }
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(hand + drawn, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void A_cast_trigger_beside_an_attack_trigger_fires_on_the_cast()
    {
        // Cityscape Leveler's "when you cast this spell and whenever this creature attacks" never went on the stack as cast.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Eager(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 8; i++)
            Put(game, Cards.Basic("Plains"), P0);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P1);
        var leveler = Put(game, Cards.Named("Cityscape Leveler"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == leveler), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(bears).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(leveler).Zone);
    }

    sealed class Eager : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(t => t.IsObject && state.Object(t.Object.Value)?.Controller != decision.Player).Take(Math.Max(targets.Min, Math.Min(1, targets.Max)))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }
}
