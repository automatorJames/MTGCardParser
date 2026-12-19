
namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandTests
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

    // Batch 999: Search sacrificed its own flying Slivers to Darkheart Sliver's "sacrifice this permanent: you gain 3 life"
    // at 12 and 15 life with nothing threatening them.
    [Theory]
    [InlineData(12, true)]
    [InlineData(4, false)]
    public void The_bot_doesnt_sacrifice_a_creature_to_itself_for_life_it_doesnt_need(int life, bool restrained)
    {
        var game = Start();
        game.Emit(new LifeChanged(P1, life - game.State.Player(P1).Life, "test", null));
        var darkheart = Put(game, Cards.Named("Darkheart Sliver"), P1, Zone.Battlefield);
        var abilities = Characteristics.AbilitiesOf(game.State, game.State.Object(darkheart));
        var index = Enumerable.Range(0, abilities.Count).First(i => abilities[i] is ActivatedAbility { Effect: GainLife });
        // Negative case: at 4 life, gaining 3 may be worth a creature.
        Assert.Equal(restrained, MTGEngine.Agents.Heuristics.Restraint.SacrificesForLife(game.State, P1, new ActivateAbility(darkheart, index, "")));
    }

    // Batch 999: Chandra, Torch of Defiance's +1 asked "you may cast that card" without naming the card it exiled.
    [Fact]
    public void Chandras_cast_prompt_names_the_exiled_card()
    {
        var asked = new List<string>();
        var game = Start(new ScriptedAgent().Then((_, d) => { if (d is YesNo y) asked.Add(y.Prompt); return d is YesNo ? new DecisionResponse(Yes: false) : null; }));
        // (A spell on top: a land isn't offered for casting, since round 1007.)
        foreach (var card in game.State.Player(P0).Library.ToList())
            game.MoveToZone(card, Zone.Graveyard);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Library);
        var chandra = Put(game, Cards.Named("Chandra, Torch of Defiance"), P0, Zone.Battlefield);
        var plus = Cards.Named("Chandra, Torch of Defiance").Abilities.OfType<LoyaltyAbility>().First();
        Interpreter.Execute(plus.Effect, new EffectContext(game, P0, chandra, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        // Negative case: before, the prompt named nothing.
        var exiled = Assert.Single(game.State.Objects.Values, x => x.Zone == Zone.Exile);
        Assert.Contains(asked, x => x.Contains($"({exiled.Card.Name})"));
    }
}
