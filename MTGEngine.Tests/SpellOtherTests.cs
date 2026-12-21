using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// "Other" in a spell, which is never itself a creature, means other than what the spell named before: Martial Coup's "create x
/// soldiers. If x is 5 or more, destroy all other creatures" spares the soldiers; Chandra's Ignition's "target creature you control
/// deals damage equal to its power to each other creature and each opponent" spares the target.
/// </summary>
public sealed class SpellOtherTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Most : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value)?.Controller == P0).Take(Math.Max(1, targets.Min))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static (Game game, Func<CardDefinition, PlayerId, ObjectId> put) Start(string land, int lands)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic(land), 30));
        var game = GameExtensions.Started(deck, deck, new Most(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, PlayerId owner)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
            game.MoveToZone(id, Zone.Battlefield, owner);
            return id;
        }
        for (var n = 0; n < lands; n++)
            Put(Cards.Basic(land), P0);
        return (game, Put);
    }

    static void Cast(Game game, string name)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Cards.Named(name), P0, P0, Zone.Hand)));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == id), P0);
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    [Fact]
    public void Martial_coup_spares_the_soldiers_it_made()
    {
        var (game, put) = Start("Plains", 7);
        var mine = put(Cards.Vanilla("Ox", "{1}{W}", 2, 4), P0);
        var theirs = put(Cards.Vanilla("Ox", "{1}{W}", 2, 4), P1);
        Cast(game, "Martial Coup");
        Assert.Equal(Zone.Graveyard, game.State.Object(mine).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirs).Zone);
        Assert.Equal(5, game.State.Battlefield.Count(x => x.Card.Types.Contains("Creature")));
    }

    [Fact]
    public void Chandras_ignition_spares_its_source()
    {
        var (game, put) = Start("Mountain", 5);
        var big = put(Cards.Vanilla("Giant", "{4}{R}", 5, 5), P0);
        var theirs = put(Cards.Vanilla("Ox", "{1}{W}", 2, 4), P1);
        var life = game.State.Player(P1).Life;
        Cast(game, "Chandra's Ignition");
        Assert.Equal(Zone.Battlefield, game.State.Object(big).Zone);
        Assert.Equal(0, game.State.Object(big).Damage);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirs).Zone);
        Assert.Equal(life - 5, game.State.Player(P1).Life);
    }
}
