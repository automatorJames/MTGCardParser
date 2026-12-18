using System.Collections.Immutable;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and sixty-eight, from Sonnet subagent playtests and the per-card sweep.
/// </summary>
public sealed class EngineRoundNineHundredSixtyEightTests
{
    static IEnumerable<string> TriggerNames(CardDefinition card) =>
        card.Abilities.Select(x => x is MTGRulesIR.Model.LabeledAbility { Ability: var inner } ? inner : x).OfType<MTGRulesIR.Model.TriggeredAbility>()
            .Select(x => Interpreter.TriggerText.TryGetValue(x.Effect, out var text) ? text : null);

    [Fact]
    public void Triggers_printed_alike_are_named_by_their_sentences()
    {
        // Court Hussar's two "When this creature enters" triggers: the sweep found the second one "(ability 2)".
        var names = TriggerNames(Cards.Named("Court Hussar")).ToList();
        Assert.Equal(2, names.Count);
        Assert.All(names, x => Assert.NotNull(x));
        Assert.Equal(2, names.Distinct().Count());
        Assert.Contains(names, x => x.Contains("sacrifice it unless", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Triggers_printed_differently_keep_their_short_names()
    {
        var names = TriggerNames(Cards.Named("Kroxa, Titan of Death's Hunger")).ToList();
        Assert.Contains("Whenever Kroxa enters or attacks", names);
    }

    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId who, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, who);
        return id;
    }

    sealed class Watcher : IDecisionMaker
    {
        public List<Decision> Seen { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Seen.Add(decision);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Caustic_bronco_saddled_makes_the_opponent_lose_the_mana_value(bool saddled)
    {
        // Saddled, the opponent lost 1, not the revealed card's mana value 3.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Named("Craw Wurm"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Watcher(), new Watcher(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var bronco = Put(game, Cards.Named("Caustic Bronco"), P0);
        if (saddled)
            game.Emit(new ChoiceRecorded(bronco, "SaddledTurn", game.State.Turn.ToString()));
        var lives = (game.State.Player(P0).Life, game.State.Player(P1).Life);
        game.Emit(new AttackersDeclared(P0, [bronco], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(bronco, TargetRef.Of(P1))));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        var top = game.Log.OfType<Revealed>().Last().Objects[0];
        var mv = game.State.Object(top).Card.ManaCost.ManaValue;
        Assert.Equal(6, mv);
        Assert.Equal(lives.Item1 - (saddled ? 0 : mv), game.State.Player(P0).Life);
        Assert.Equal(lives.Item2 - (saddled ? mv : 0), game.State.Player(P1).Life);
    }

    [Fact]
    public void A_class_level_trigger_isnt_offered_to_be_ordered_below_its_level()
    {
        // Stormchaser's Talent at level 1 was listed beside prowess when an instant was cast.
        var me = new Watcher();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), me, new Watcher(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Basic("Island"), P0);
        Put(game, Cards.Named("Stormchaser's Talent"), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Put(game, Cards.Named("Monastery Swiftspear"), P0);
        var opt = Put(game, Cards.Named("Opt"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == opt), P0);
        Assert.DoesNotContain(me.Seen, d => d.Prompt.Contains("order", StringComparison.OrdinalIgnoreCase) && d.Prompt.Contains("trigger", StringComparison.OrdinalIgnoreCase));
        Assert.Single(game.Log.OfType<Triggered>());
    }
}
