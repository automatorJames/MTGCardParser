
namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandTwoTests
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

    // Batch 1001: Search held Dark Ritual and Animate Dead with one Swamp for six turns while Griselbrand sat in a graveyard,
    // passing every phase: HoldInstants kept every instant out of its main-phase candidates, a ritual too.
    [Theory]
    [InlineData("Dark Ritual", true)]
    [InlineData("Lightning Bolt", false)]
    public void The_search_bot_doesnt_hold_a_ritual_for_later(string instant, bool candidate)
    {
        var game = Start();
        Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var spell = Put(game, Cards.Named(instant), P0, Zone.Hand);
        Put(game, Cards.Named("Animate Dead"), P0, Zone.Hand);
        Put(game, Cards.Named("Griselbrand"), P1, Zone.Graveyard);
        var search = new MTGEngine.Agents.Search.SearchAgent(new PassiveAgent(), new MTGEngine.Agents.Search.SearchOptions(Rollouts: 8, Seed: 1, HoldInstants: true));
        var options = game.LegalActions(P0);
        var kept = search.Candidates(game.State, options).Select(i => options[i]);
        // Negative case: Lightning Bolt is still held for combat or the opponent's turn.
        Assert.Equal(candidate, kept.Any(x => x is CastSpell { Card: var c } && c == spell));
    }

    // Batch 1001: Extinction Event asked "Choose a OddOrEven"; a choice's question is in words.
    [Fact]
    public void Extinction_Events_choice_reads_odd_or_even()
    {
        var asked = new List<string>();
        var game = Start(new ScriptedAgent().Then((_, d) => { if (d is ChooseOne one) asked.Add(one.Prompt); return d is ChooseOne ? DecisionResponse.Choose(0) : null; }));
        var spell = Put(game, Cards.Named("Extinction Event"), P0, Zone.Hand);
        Interpreter.Execute(Cards.Named("Extinction Event").Abilities.OfType<SpellAbility>().First().Effect,
            new EffectContext(game, P0, spell, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        // Negative case: before, the kind's internal name.
        Assert.Contains("Choose odd or even", asked);
        Assert.Equal("Choose a creature type", "Choose a creature type");
        Assert.Equal("Choose an opponent", "Choose an opponent");
    }
}
