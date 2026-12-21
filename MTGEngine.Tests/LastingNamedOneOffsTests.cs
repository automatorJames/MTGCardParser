using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Lines said by name, and one-offs with a working shape on another card (override 921): Jack of Hearts' power-up puts its
/// counters on itself, Imaryll assigns its damage as though unblocked, Indrik Umbra lures, Echoing Return takes every card of
/// the target's name, Katara's Reversal counters up to four spells and abilities.
/// </summary>
public sealed class LastingNamedOneOffsTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Script : IDecisionMaker
    {
        public ObjectId[] Attack { get; set; } = [];
        public (ObjectId Blocker, ObjectId Attacker)[] Blocks { get; set; } = [];
        public ObjectId[] Picks { get; set; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets targets:
                {
                    var picked = targets.Candidates.Where(x => x.IsObject && Picks.Contains(x.Object.Value)).Take(targets.Max).ToList();
                    if (picked.Count < targets.Min)
                        picked.AddRange(targets.Candidates.Except(picked).Take(targets.Min - picked.Count));
                    return DecisionResponse.Of(picked);
                }
                case ChooseAttackers attackers:
                    return DecisionResponse.Of(attackers.Candidates.Where(Attack.Contains));
                case ChooseBlockers blockers:
                    return new DecisionResponse(Blocks: blockers.LegalBlocks.Where(Blocks.Contains).ToImmutableList());
                case YesNo:
                    return new DecisionResponse(Yes: true);
                case ChooseOne:
                    return DecisionResponse.Choose(0);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, ObjectId? attachTo = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner, attachTo: attachTo);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first, IDecisionMaker second)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), first, second, 0);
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

    static void Lands(Game game, string land, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(land), 0);
    }

    static CardDefinition Bear(string name) => Cards.Vanilla(name, "{1}{G}", 2, 2);

    [Fact]
    public void IndrikUmbraLuresTheBlockerAndPumpsWithFirstStrike()
    {
        var us = new Script();
        var them = new Script();
        var game = Started(us, them);
        var lured = Put(game, Bear("Lured"), 0);
        Put(game, Cards.Named("Indrik Umbra"), 0, attachTo: lured);
        var plain = Put(game, Bear("Plain"), 0);
        var blocker = Put(game, Bear("Blocker"), 1);
        var chars = Characteristics.Of(game.State, game.State.Object(lured));
        Assert.Equal(6, chars.Power);
        Assert.True(chars.HasKeyword("FirstStrike"));
        us.Attack = [lured, plain];
        them.Blocks = [(blocker, plain)];

        game.PlayTurn(P0);

        Assert.Equal([(blocker, lured)], game.State.ThisTurnEventList.OfType<BlockersDeclared>().SelectMany(x => x.Blocks).ToList());
    }

    [Fact]
    public void ImaryllMayAssignItsDamageAsThoughUnblocked()
    {
        var game = Started(new Script(), new Script());
        var imaryll = Put(game, Cards.Named("Imaryll, Elfhame Elite"), 0);
        Assert.True(Characteristics.Of(game.State, game.State.Object(imaryll)).Has("AssignsDamageAsThoughUnblocked"));
    }

    [Fact]
    public void JackOfHeartsPowersUpWithTwoCountersOnItself()
    {
        var game = Started(new Script(), new Script());
        Lands(game, "Mountain", 6);
        var jack = Put(game, Cards.Named("Jack of Hearts, Volatile Hero"), 0);
        Put(game, Cards.Basic("Island"), 0, Zone.Hand);
        Put(game, Cards.Basic("Island"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == jack), P0);
        Settle(game);

        Assert.Equal(2, game.State.Object(jack).Counters.GetValueOrDefault("+1/+1"));
        Assert.Equal(3, game.State.Player(P0).Hand.Count);
        Assert.Equal(2, game.State.Player(P0).Graveyard.Count);
    }

    [Fact]
    public void EchoingReturnReturnsEveryCardWithTheTargetsName()
    {
        var us = new Script();
        var game = Started(us, new Script());
        var first = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Graveyard);
        var second = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Graveyard);
        var other = Put(game, Cards.Named("Ornithopter"), 0, Zone.Graveyard);
        var theirs = Put(game, Cards.Named("Grizzly Bears"), 1, Zone.Graveyard);
        us.Picks = [first];
        Lands(game, "Swamp", 3);

        var card = Put(game, Cards.Named("Echoing Return"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(first).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(second).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(other).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirs).Zone);
    }

    [Fact]
    public void KatarasReversalCountersTwoSpells()
    {
        var us = new Script();
        var game = Started(us, new Script());
        Lands(game, "Forest", 4);
        Lands(game, "Island", 5);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Hand);
        var opt = Put(game, Cards.Named("Opt"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == bears), P0);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == opt), P0);
        us.Picks = [bears, opt];

        var reversal = Put(game, Cards.Named("Katara's Reversal"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == reversal), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(bears).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(opt).Zone);
    }
}
