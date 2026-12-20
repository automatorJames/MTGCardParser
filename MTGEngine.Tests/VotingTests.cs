using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Voting: "starting with you, each player votes for death or torture", what "if death gets more votes" and "for each
/// sprout vote" read from the tally, and Ballot Broker's additional vote.
/// </summary>
public sealed class VotingTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    sealed class Votes(params int[] picks) : IDecisionMaker
    {
        readonly Queue<int> _picks = new(picks);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseOne one => new DecisionResponse(Math.Min(_picks.Count > 0 ? _picks.Dequeue() : 0, one.Options.Count - 1)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Started(IDecisionMaker mine, IDecisionMaker theirs)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, mine, theirs, 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, string name, PlayerId owner)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Cards.Named(name), owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
        return id;
    }

    static void Resolve(Game game, string spell)
    {
        var ctx = new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        foreach (var ability in Cards.Named(spell).Abilities)
            if ((ability is LabeledAbility { Ability: SpellAbility labeled } ? labeled : ability as SpellAbility) is { } spellAbility)
                ctx = Interpreter.Execute(spellAbility.Effect, ctx);
    }

    [Fact]
    public void A_tied_vote_is_torture()
    {
        var game = Started(new Votes(0), new Votes(1));
        var bears = Put(game, "Grizzly Bears", P1);

        Resolve(game, "Tyrant's Choice");

        Assert.Equal(["death", "torture"], game.State.Votes.Select(x => x.Choice));
        Assert.Equal(16, game.State.Player(P1).Life);
        Assert.Equal(Zone.Battlefield, game.State.Object(bears).Zone);
    }

    [Fact]
    public void An_additional_vote_carries_death()
    {
        var game = Started(new Votes(0, 0), new Votes(1));
        Put(game, "Ballot Broker", P0);
        var bears = Put(game, "Grizzly Bears", P1);

        Resolve(game, "Tyrant's Choice");

        Assert.Equal(3, game.State.Votes.Count);
        Assert.Equal(Zone.Graveyard, game.State.Object(bears).Zone);
        Assert.Equal(20, game.State.Player(P1).Life);
    }

    [Fact]
    public void Councils_judgment_exiles_the_permanents_voted_for_most()
    {
        var game = Started(new Votes(), new Votes());
        var bears = Put(game, "Grizzly Bears", P1);
        var mine = Put(game, "Grizzly Bears", P0);

        Resolve(game, "Council's Judgment");

        Assert.Equal(2, game.State.Votes.Count(x => x.Object == bears));
        Assert.Equal(Zone.Exile, game.State.Object(bears).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(mine).Zone);
    }

    [Fact]
    public void Custodi_squire_returns_the_card_voted_for_most()
    {
        var game = Started(new Votes(), new Votes());
        var first = Put(game, "Grizzly Bears", P0);
        var second = Put(game, "Grizzly Bears", P0);
        game.MoveToZone(first, Zone.Graveyard, P0);
        game.MoveToZone(second, Zone.Graveyard, P0);
        var squire = Put(game, "Custodi Squire", P0);
        var trigger = Cards.Named("Custodi Squire").Abilities.Select(a => a is LabeledAbility { Ability: var inner } ? inner : a).OfType<TriggeredAbility>().Single();

        Interpreter.Execute(trigger.Effect, new EffectContext(game, P0, squire, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));

        var voted = Assert.Single(game.State.Votes.Select(x => x.Object).Distinct());
        Assert.Equal(Zone.Hand, game.State.Object(voted.Value).Zone);
        Assert.Single(new[] { first, second }, x => game.State.Object(x).Zone == Zone.Graveyard);
    }

    [Theory]
    // I vote torture: their death vote ties it (torture, 4 life) and differs from mine (2 more); a torture vote agrees.
    [InlineData(0, 14)]
    [InlineData(1, 16)]
    public void Grudge_keeper_punishes_an_opponent_who_voted_otherwise(int theirVote, int theirLife)
    {
        var game = Started(new Votes(1), new Votes(theirVote));
        Put(game, "Grudge Keeper", P0);

        Resolve(game, "Tyrant's Choice");
        game.ResolveStack();

        Assert.Equal(theirLife, game.State.Player(P1).Life);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    public void Erestor_gives_an_opponent_who_voted_with_you_a_treasure(int theirVote, int theirTreasures)
    {
        var game = Started(new Votes(1), new Votes(theirVote));
        Put(game, "Erestor of the Council", P0);

        Resolve(game, "Tyrant's Choice");
        game.ResolveStack();

        Assert.Equal(theirTreasures, game.State.Battlefield.Count(x => game.State.Object(x.Id) is { Controller: var c, Card.Name: "Treasure" } && c == P1));
        Assert.Equal(0, game.State.Battlefield.Count(x => game.State.Object(x.Id) is { Controller: var c, Card.Name: "Treasure" } && c == P0));
    }

    sealed class Asked(params int[] picks) : IDecisionMaker
    {
        readonly Votes _votes = new(picks);
        public int YesNos { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is YesNo)
                YesNos++;
            return _votes.Decide(state, decision);
        }
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    public void Model_of_unity_lets_an_opponent_who_voted_with_you_scry(int theirVote, int theirAsks)
    {
        var theirs = new Asked(theirVote);
        var game = Started(new Votes(1), theirs);
        Put(game, "Model of Unity", P0);

        Resolve(game, "Tyrant's Choice");
        game.ResolveStack();

        Assert.Equal(theirAsks, theirs.YesNos);
    }

    static void Chapter(Game game, string saga, int chapter)
    {
        var ctx = new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        Interpreter.Execute(Cards.Named(saga).Abilities.OfType<ChapterAbility>().Single(x => x.Chapters.Contains(chapter)).Effect, ctx);
    }

    [Fact]
    public void Vault_11_destroys_the_creature_voted_for_most()
    {
        var game = Started(new Votes(), new Votes());
        var bears = Put(game, "Grizzly Bears", P1);

        Chapter(game, "Vault 11: Voter's Dilemma", 2);

        Assert.Equal(Zone.Graveyard, game.State.Object(bears).Zone);
    }

    [Fact]
    public void Vault_11_with_no_votes_has_each_player_draw()
    {
        var game = Started(new Votes(), new Votes());
        var hands = new[] { P0, P1 }.Select(p => game.State.Player(p).Hand.Count).ToArray();

        Chapter(game, "Vault 11: Voter's Dilemma", 3);

        Assert.Equal(hands.Select(x => x + 1), new[] { P0, P1 }.Select(p => game.State.Player(p).Hand.Count));
    }

    [Fact]
    public void Trap_the_trespassers_stuns_by_votes()
    {
        var game = Started(new Votes(), new Votes());
        var bears = Put(game, "Grizzly Bears", P1);

        Resolve(game, "Trap the Trespassers");

        var trapped = game.State.Object(bears);
        Assert.True(trapped.Tapped);
        Assert.Equal(2, trapped.Counters.GetValueOrDefault("stun"));
    }

    [Fact]
    public void Each_sprout_and_harvest_vote_counts()
    {
        var game = Started(new Votes(0), new Votes(1));
        var elemental = Put(game, "Orchard Elemental", P0);
        var effect = Cards.Named("Orchard Elemental").Abilities.Select(x => x is LabeledAbility { Ability: { } inner } ? inner : x).OfType<TriggeredAbility>().Single().Effect;

        Interpreter.Execute(effect, new EffectContext(game, P0, elemental, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));

        Assert.Equal(2, game.State.Object(elemental).CountersOf("+1/+1"));
        Assert.Equal(23, game.State.Player(P0).Life);
    }
}
