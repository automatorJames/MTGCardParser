using MTGRulesIR.Model;
using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and sixty-two, from Sonnet subagent playtests.
/// </summary>
public sealed class EngineRoundNineHundredSixtyTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public List<Decision> Seen { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Seen.Add(decision);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1)).Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId who, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, who);
        return id;
    }

    static Game InMain(IDecisionMaker me = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), me ?? new Agent(), new Agent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Fact]
    public void Anger_of_the_gods_exiles_every_creature_it_kills()
    {
        // Two died: one was exiled after an unexplained "Choose", the other went to the graveyard.
        var me = new Agent();
        var game = InMain(me);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Mountain"), P0);
        var mine = Put(game, Cards.Named("Grizzly Bears"), P0);
        var theirs = Put(game, Cards.Named("Grizzly Bears"), P1);
        var anger = Put(game, Cards.Named("Anger of the Gods"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == anger), P0);
        game.ResolveStack();
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Exile, game.State.Object(mine).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(theirs).Zone);
        Assert.DoesNotContain(me.Seen, x => x is ChooseTargets { Prompt: "Choose" });
    }

    [Fact]
    public void Cycling_triggers_cycle_or_discard_once()
    {
        // Horror of the Broken Lands got +4/+2 for one card cycled.
        var game = InMain();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Island"), P0);
        var horror = Put(game, Cards.Named("Horror of the Broken Lands"), P0);
        var card = Put(game, Cards.Named("Hieroglyphic Illumination"), P0, Zone.Hand);
        var cycle = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == card);
        game.Take(cycle, P0);
        game.ResolveStack();
        Assert.Equal(Characteristics.Of(game.State, game.State.Object(horror)).Power, (int)game.State.Object(horror).Card.Power! + 2);
    }

    [Fact]
    public void A_plain_discard_triggers_cycle_or_discard_once()
    {
        var game = InMain();
        var horror = Put(game, Cards.Named("Horror of the Broken Lands"), P0);
        var card = Put(game, Cards.Named("Hieroglyphic Illumination"), P0, Zone.Hand);
        game.MoveToZone(card, Zone.Graveyard, P0);
        game.Emit(new Discarded(P0, card));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Characteristics.Of(game.State, game.State.Object(horror)).Power, (int)game.State.Object(horror).Card.Power! + 2);
    }

    [Fact]
    public void An_exerted_creature_untaps_after_the_one_untap_step_it_skips()
    {
        // Combat Celebrant stayed tapped for good.
        var game = InMain();
        var bear = Put(game, Cards.Named("Grizzly Bears"), P0);
        game.Tap(bear);
        KeywordActions.Execute(new KeywordAction([new KeywordInstance("Exert")], Objects: new Self()), new EffectContext(game, P0, bear, new Dictionary<IrNode, System.Collections.Immutable.ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        game.PlayTurn(P1);
        game.PlayTurn(P0);
        Assert.True(game.State.Object(bear).Tapped);
        game.PlayTurn(P1);
        game.PlayTurn(P0);
        Assert.False(game.State.Object(bear).Tapped);
    }

    [Fact]
    public void A_helpful_aura_isnt_cast_with_no_creature_of_its_own()
    {
        var game = InMain();
        Put(game, Cards.Named("Grizzly Bears"), P1);
        var armor = Put(game, Cards.Named("Ethereal Armor"), P0, Zone.Hand);
        var cast = new CastSpell(armor);
        Assert.True(Restraint.HelpsOnlyThem(game.State, P0, cast));
        Put(game, Cards.Named("Grizzly Bears"), P0);
        Assert.False(Restraint.HelpsOnlyThem(game.State, P0, cast));
    }

    [Fact]
    public void Voice_of_resurgences_elemental_counts_the_creatures()
    {
        // The token was made and died at once, a 0/0.
        var game = InMain();
        var voice = Put(game, Cards.Named("Voice of Resurgence"), P0);
        Put(game, Cards.Named("Grizzly Bears"), P0);
        game.MoveToZone(voice, Zone.Graveyard, P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
        Assert.Contains(game.Log, x => x is ObjectCreated { Object.IsToken: true });
        var token = game.State.Battlefield.Single(x => x.IsToken);
        Assert.Equal(2, Characteristics.Of(game.State, token).Power);
    }

    [Fact]
    public void Payment_taps_a_land_before_exiling_simian_spirit_guide()
    {
        var game = InMain();
        Put(game, Cards.Named("Steam Vents"), P0);
        Put(game, Cards.Basic("Forest"), P0);
        var guide = Put(game, Cards.Named("Simian Spirit Guide"), P0, Zone.Hand);
        var prism = Put(game, Cards.Named("Pentad Prism"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == prism), P0);
        Assert.Equal(Zone.Hand, game.State.Object(guide).Zone);
    }

    [Fact]
    public void Boseijus_search_shuffles_the_searchers_library()
    {
        var game = InMain();
        Put(game, Cards.Basic("Forest"), P0);
        Put(game, Cards.Basic("Forest"), P0);
        var tower = Put(game, Cards.Named("Urza's Tower"), P1);
        var boseiju = Put(game, Cards.Named("Boseiju, Who Endures"), P0, Zone.Hand);
        var channel = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == boseiju);
        var mark = game.Log.Count;
        game.Take(channel, P0);
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(tower).Zone);
        var shuffles = game.Log.Skip(mark).OfType<LibraryShuffled>().ToList();
        Assert.NotEmpty(shuffles);
        Assert.All(shuffles, x => Assert.Equal(P1, x.Player));
    }
}
