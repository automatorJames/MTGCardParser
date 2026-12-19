
namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredNinetyTwoTests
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

    // Sweep backlog (round 946 noted only Treasure, Food and Clue): every predefined token's ability reads as its line.
    [Theory]
    [InlineData("Blood", "{1}, {T}, Discard a card, Sacrifice this token: Draw a card.")]
    [InlineData("Lander", "{2}, {T}, Sacrifice this token: Search your library for a basic land card, put it onto the battlefield tapped, then shuffle.")]
    [InlineData("Mutagen", "{1}, {T}, Sacrifice this token: Put a +1/+1 counter on target creature. Activate only as a sorcery.")]
    [InlineData("Gold", "Sacrifice this token: Add one mana of any color.")]
    [InlineData("Shard", "{2}, Sacrifice this token: Scry 1, then draw a card.")]
    public void A_predefined_tokens_ability_has_its_printed_text(string token, string text)
    {
        var ability = Assert.Single(PredefinedTokens.Abilities(token).OfType<MTGRulesIR.Model.ActivatedAbility>());
        Assert.Equal(text, Interpreter.Printed(ability.Effect));
        // Negative case: a role's static ability gets no activation text.
        Assert.Null(Interpreter.Printed(((MTGRulesIR.Model.StaticAbility)PredefinedTokens.Abilities("Monster").Single()).Effect));
    }

    // Batch 991: fabricate's choice read "PutCounters" / "CreateTokens".
    [Fact]
    public void Fabricates_options_read_as_what_they_do()
    {
        var choice = Cards.Named("Glint-Sleeve Artisan").Abilities.OfType<MTGRulesIR.Model.TriggeredAbility>().Select(x => x.Effect).OfType<MTGRulesIR.Model.ChoiceOf>().Single();
        Assert.Equal(["Put a +1/+1 counter on it", "Create a 1/1 colorless Servo artifact creature token"], choice.Options.Select(Interpreter.Describe));
        // Negative case: another trigger's effect isn't given that text.
        Assert.NotEqual("Put a +1/+1 counter on it", Interpreter.Describe(new MTGRulesIR.Model.PutCounters(new MTGRulesIR.Model.Self(), new MTGRulesIR.Model.CounterSpec("+1/+1", new MTGRulesIR.Model.Fixed(1)))));
    }

    // Batch 991: "distribute four +1/+1 counters among any number of target creatures" took six targets.
    [Fact]
    public void Verdurous_Gearhulk_takes_no_more_targets_than_counters()
    {
        var trigger = Cards.Named("Verdurous Gearhulk").Abilities.OfType<MTGRulesIR.Model.TriggeredAbility>().Single();
        Assert.Equal(4, Assert.Single(TargetSlots.Of([trigger.Effect])).Count);
        // Negative case: "among one or two" stays two with more counters than that.
        var two = new MTGRulesIR.Model.DistributeCounters(new MTGRulesIR.Model.CounterSpec("+1/+1", new MTGRulesIR.Model.Fixed(3)), new MTGRulesIR.Model.ObjectSelector(MTGRulesIR.Model.Quantifier.All, new MTGRulesIR.Model.ObjectFilter(Kinds: [new MTGRulesIR.Model.Term("Creature", "CardType")])), "OneOrTwo", true);
        Assert.Equal(2, Assert.Single(TargetSlots.Of([two])).Count);
    }

    // Batch 991: Time of Ice's "it doesn't untap … for as long as you control this Saga" lowered as a static ability of
    // its own, naming a target no static ability has (and White Dragon, Wavecrash Triton, Xathrid Gorgon, Origin of Spider-Man).
    [Fact]
    public void Time_of_Ice_keeps_its_creature_tapped_while_you_control_the_saga()
    {
        static bool TappedAfterTheirTurn(bool keepSaga)
        {
            var game = Start();
            var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P1, Zone.Battlefield);
            var saga = Put(game, Cards.Named("Time of Ice"), P0, Zone.Battlefield);
            game.Emit(new CountersChanged(saga, "lore", 1, P0));
            game.CheckStateAndTriggers();
            game.ResolveStack();
            Assert.True(game.State.Object(bear).Tapped);
            if (!keepSaga)
                game.MoveToZone(saga, Zone.Graveyard);
            game.PlayTurn(P1);
            return game.State.Object(bear).Tapped;
        }
        Assert.True(TappedAfterTheirTurn(keepSaga: true));
        // Negative case: with the Saga gone, it untaps.
        Assert.False(TappedAfterTheirTurn(keepSaga: false));
    }
}
