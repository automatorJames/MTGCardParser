using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and ninety, from a playtest report: the search bot cast Get Out at the start of its combat to
/// return its own Stalked Researcher to its hand, with nothing threatening it. A spell whose only target would be one it
/// harms (its own creature bounced) is no longer a candidate; bouncing its own creature is worth it when an opponent's
/// spell or ability is aimed at it. A spell where its own creature is the price of another target (Peel from Reality) is
/// left to the search.
/// </summary>
public sealed class EngineRoundEightHundredNinetyTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>"Return target creature you control to its owner's hand": Peel from Reality's rules with only its first target.</summary>
    static readonly CardDefinition Retreat = CardDefinition.From(IrJson.Deserialize<CardRules>("""
        {"Name":"Retreat","Types":"Instant","Lines":[{"Line":0,"Text":"return target creature you control to its owner's hand.","Abilities":[{"$kind":"SpellAbility","Effect":{"$kind":"ChangeZone","Objects":{"$kind":"ObjectSelector","Quantifier":"Target","Filter":{"Kinds":[{"Value":"Creature","Vocabulary":"CardType"}],"Controller":{"Player":{"$kind":"PlayerSelector","Kind":"You"},"Relation":"Control","Negated":false}},"UpTo":false,"Other":false,"Binding":"#1"},"To":{"Zone":"Hand","Owner":{"$kind":"PlayerSelector","Kind":"OwnerOf","Of":{"$kind":"Reference","Text":"its"}}},"Tapped":false}}],"Opaque":[],"Open":[],"FullyLowered":true,"EngineClosed":true}],"Info":{"ManaCost":"{U}"},"FullyLowered":true,"EngineClosed":true}
        """));

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    /// <summary>The target prompt for the first target of <paramref name="spell"/>'s first ability, as the game would ask it.</summary>
    static ChooseTargets Prompt(Game game, ObjectId spell, IEnumerable<ObjectId> candidates)
    {
        var slot = MTGRulesIR.Lowering.NodeWalker.Nodes(game.State.Object(spell).Card.Abilities[0]).OfType<ObjectSelector>().First(x => x.Quantifier == Quantifier.Target);
        return new ChooseTargets(P0, "Choose a target", [.. candidates.Select(TargetRef.Of)], 1, 1, spell, slot);
    }

    /// <summary>Plays as the search would, noting at each of its action choices whether casting the given card was one of its plans.</summary>
    sealed class Watching(SearchAgent search, Func<ObjectId> card) : IGameDecisionMaker
    {
        public int Asked, Offered;
        public DecisionResponse Decide(GameState state, Decision decision) => search.Decide(state, decision);
        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (decision is ChooseAction choose && choose.Options.Any(x => x is CastSpell c && c.Card == card()))
            {
                Asked++;
                if (search.Plans(game, choose).Any(p => choose.Options[p.Action] is CastSpell c && c.Card == card()))
                    Offered++;
            }
            return search.Decide(game, decision);
        }
    }

    [Fact]
    public void The_search_doesnt_plan_to_bounce_its_own_creature_for_nothing()
    {
        var search = new SearchAgent(new HeuristicAgent(1), new SearchOptions(Rollouts: 8, Seed: 1, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s)));
        var retreat = default(ObjectId);
        var me = new Watching(search, () => retreat);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), me, new PassiveAgent(), 0);
        Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        retreat = Put(game, Retreat, P0, Zone.Hand);
        game.Run(maxTurns: 3);
        Assert.True(me.Asked > 0);
        Assert.Equal(0, me.Offered);
        Assert.DoesNotContain(game.Log, e => e is SpellCast { Item.Spell: { } cast } && cast == retreat);
    }

    [Fact]
    public void A_lone_target_is_told_from_one_paid_beside_another()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        var retreat = Put(game, Retreat, P0, Zone.Hand);
        var peel = Put(game, Cards.Named("Peel from Reality"), P0, Zone.Hand);
        Assert.True(TargetIntent.Alone(game.State, Prompt(game, retreat, [bear])));
        Assert.False(TargetIntent.Alone(game.State, Prompt(game, peel, [bear])));
        // Bouncing one's own creature harms it, and with nothing aimed at it, it's scored as harm.
        Assert.All(HeuristicAgent.Rank(game.State, Prompt(game, retreat, [bear])), x => Assert.True(x.Score < 0));
    }

    [Fact]
    public void Bouncing_its_own_creature_is_worth_it_when_an_opponents_spell_targets_it()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Mountain"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        var retreat = Put(game, Retreat, P0, Zone.Hand);
        Assert.False(Restraint.Threatened(game.State, P0, TargetRef.Of(bear)));
        game.Emit(new SpellCast(new StackItem(game.State.NextStackId, P1, null, StackKind.Spell, [], [TargetRef.Of(bear)])));
        Assert.True(Restraint.Threatened(game.State, P0, TargetRef.Of(bear)));
        Assert.All(HeuristicAgent.Rank(game.State, Prompt(game, retreat, [bear])), x => Assert.True(x.Score > 0));
    }
}
