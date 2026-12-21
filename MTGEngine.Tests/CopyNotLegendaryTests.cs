using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// "Whenever you cast your second spell each turn, copy it, except the copy isn't legendary" (Storm of Saruman), "whenever you cast
/// a historic spell, copy it, except the copy isn't legendary" (The Sixth Doctor): the spell cast is copied, and a copy of a
/// legendary permanent spell becomes a token that isn't legendary.
/// </summary>
public sealed class CopyNotLegendaryTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class AtOpponent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => !x.IsObject && x.Player == P1).Take(1)),
                YesNo => new DecisionResponse(Yes: false),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static (Game game, Func<CardDefinition, Zone, ObjectId> put) Start()
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, new AtOpponent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, P0);
            return id;
        }
        return (game, Put);
    }

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    [Fact]
    public void Storm_of_saruman_copies_the_second_spell_only()
    {
        var (game, put) = Start();
        put(Cards.Named("Storm of Saruman"), Zone.Battlefield);
        for (var n = 0; n < 2; n++)
            put(Cards.Basic("Mountain"), Zone.Battlefield);
        var life = game.State.Player(P1).Life;
        Cast(game, put(Cards.Named("Lightning Bolt"), Zone.Hand));
        Assert.Equal(life - 3, game.State.Player(P1).Life);
        Cast(game, put(Cards.Named("Lightning Bolt"), Zone.Hand));
        Assert.Equal(life - 9, game.State.Player(P1).Life);
    }

    [Fact]
    public void The_sixth_doctor_copies_a_legendary_creature_as_a_nonlegendary_token()
    {
        var (game, put) = Start();
        put(Cards.Named("The Sixth Doctor"), Zone.Battlefield);
        for (var n = 0; n < 3; n++)
            put(Cards.Basic("Mountain"), Zone.Battlefield);
        var hero = new CardDefinition("Hero", ManaCost.Parse("{2}{R}"), ["Legendary"], ["Creature"], ["Human"], 3, 3, null, [], [], ManaCost.Parse("{2}{R}").Colored.Keys.ToImmutableHashSet());
        var original = put(hero, Zone.Hand);
        Cast(game, original);

        var heroes = game.State.Battlefield.Where(x => x.Card.Name == "Hero").ToList();
        Assert.Equal(2, heroes.Count);
        var copy = heroes.Single(x => x.Id != original);
        Assert.True(copy.IsToken);
        Assert.DoesNotContain("Legendary", Characteristics.Of(game.State, copy).Supertypes);
        Assert.Contains("Legendary", Characteristics.Of(game.State, game.State.Object(original)).Supertypes);
    }
}
