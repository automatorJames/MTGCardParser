
namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredNinetyFourTests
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

    // Sweep backlog (round 920 read ability words only): an activated ability under a flavor word reads as its line, not
    // its effect's kind (59 cards: Clever Conjurer's "mage hand — {t}: untap target permanent …").
    [Fact]
    public void An_activated_ability_under_a_flavor_word_has_its_printed_text()
    {
        var conjurer = Cards.Named("Clever Conjurer");
        var ability = conjurer.Abilities.SelectMany(a => MTGRulesIR.Lowering.NodeWalker.Nodes(a)).OfType<MTGRulesIR.Model.ActivatedAbility>().First();
        Assert.Contains("untap target permanent", Interpreter.Printed(ability.Effect) ?? "", StringComparison.OrdinalIgnoreCase);
        // Negative case: an ability word's ability still reads as it did (Cephalid Coliseum's threshold).
        var coliseum = Cards.Named("Cephalid Coliseum").Abilities.SelectMany(a => MTGRulesIR.Lowering.NodeWalker.Nodes(a)).OfType<MTGRulesIR.Model.ActivatedAbility>().Last();
        Assert.NotNull(Interpreter.Printed(coliseum.Effect));
    }

    // Sweep backlog (rounds 963/968: written override lines skipped the intervening-if pass, 52 lines, and flavor words 10):
    // "at the beginning of your upkeep, if you control a blue or black permanent, …" doesn't trigger without one.
    [Fact]
    public void Ana_Sanctuarys_upkeep_trigger_needs_a_blue_or_black_permanent()
    {
        static bool Triggers(bool blue)
        {
            var game = Start();
            var sanctuary = Put(game, Cards.Named("Ana Sanctuary"), P0, Zone.Battlefield);
            Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Battlefield);
            if (blue)
                Put(game, Cards.Vanilla("Drake", "{1}{U}", 2, 2, "Drake"), P0, Zone.Battlefield);
            game.Emit(new TurnBegan(3, P0));
            game.Emit(new StepBegan(Step.Upkeep, P0));
            game.CheckStateAndTriggers();
            return game.State.Stack.Any(x => x.Source == sanctuary);
        }
        Assert.False(Triggers(blue: false));
        // Negative case: with a blue permanent, it triggers.
        Assert.True(Triggers(blue: true));
    }

    // Batch 993: a second Lotus Field's "sacrifice two lands" took both Lotus Fields, leaving Search no mana.
    [Fact]
    public void The_bot_sacrifices_its_smallest_lands_to_Lotus_Field()
    {
        var game = Start();
        var first = Put(game, Cards.Named("Lotus Field"), P0, Zone.Battlefield);
        var island = Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        var mountain = Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var second = Put(game, Cards.Named("Lotus Field"), P0, Zone.Battlefield);
        var bot = new MTGEngine.Agents.Heuristics.HeuristicAgent(1);
        var choose = new ChooseTargets(P0, "Choose lands to sacrifice", [TargetRef.Of(first), TargetRef.Of(island), TargetRef.Of(mountain), TargetRef.Of(second)], 2, 2);
        var picked = bot.Decide(game.State, choose).Targets.Select(x => x.Object.Value).ToHashSet();
        Assert.Equal(new HashSet<ObjectId> { island, mountain }, picked);
        // Negative case: with only Lotus Fields and one basic, one Lotus Field has to go.
        var two = bot.Decide(game.State, choose with { Candidates = [TargetRef.Of(first), TargetRef.Of(island), TargetRef.Of(second)] }).Targets.Select(x => x.Object.Value).ToList();
        Assert.Contains(island, two);
    }
}
