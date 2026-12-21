using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandThirtySevenTests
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

    static Game Start(IDecisionMaker first = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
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

    /// <summary>Picks the most X offered, and the first of everything else.</summary>
    sealed class Greedy : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseNumber { Prompt: "Choose X" } number => new DecisionResponse(Number: number.Max),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            _ => _rest.Decide(state, decision),
        };
    }

    // Batch 1037: Emrakul, the Aeons Torn entered and Dragon Breath's "you may return this card from your graveyard to the
    // battlefield attached to that creature" resolved with "yes" and left it in the graveyard.
    [Theory]
    [InlineData("Emrakul, the Aeons Torn")]
    [InlineData("Craw Wurm")]
    public void Dragon_breath_returns_attached_to_the_big_creature(string big)
    {
        var game = Start(new Greedy());
        var breath = Put(game, Cards.Named("Dragon Breath"), P0, Zone.Graveyard);
        var creature = Put(game, Cards.Named(big), P0, Zone.Hand);
        game.MoveToZone(creature, Zone.Battlefield);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(breath).Zone);
        Assert.Equal(creature, game.State.Object(breath).AttachedTo);
    }

    // Batch 1037: Leovold drew its controller a card each time an opponent's counterspell targeted one of that player's
    // spells: a spell on the stack isn't "you or a permanent you control".
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void Leovold_doesnt_draw_for_a_counterspell_at_its_spells(bool atSpell, int drawn)
    {
        var game = Start(new Greedy());
        Put(game, Cards.Named("Leovold, Emissary of Trest"), P0, Zone.Battlefield);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        var spell = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        game.MoveToZone(spell, Zone.Stack);
        var hand = game.State.Player(P0).Hand.Count;
        var aimed = atSpell ? spell : bears;
        game.Emit(new SpellCast(new StackItem(game.State.NextStackId, P1, null, StackKind.Spell, [], [TargetRef.Of(aimed)], 0, Description: "test")));
        game.CheckStateAndTriggers();
        while (game.State.Stack.Any(x => x.Kind == StackKind.Triggered))
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }

        Assert.Equal(hand + drawn, game.State.Player(P0).Hand.Count);
    }

    // Batch 1037: Search's Pithing Needle named Revolutionist, seen in the opponent's hand, which has no activated ability.
    [Fact]
    public void Pithing_needle_names_a_card_with_activated_abilities_over_one_seen_in_hand()
    {
        var game = Start();
        var needle = Put(game, Cards.Named("Pithing Needle"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Prodigal Sorcerer"), P1, Zone.Battlefield);
        var seen = Put(game, Cards.Named("Revolutionist"), P1, Zone.Hand);
        game.Emit(new Revealed([seen]));
        Assert.True(game.State.Object(seen).IsKnownTo(P0));
        var options = Choices.Options("CardName", P0, EffectContext.Snapshot(game.State, P0, needle), null);
        var bot = new MTGEngine.Agents.Heuristics.HeuristicAgent(1);

        var named = bot.Decide(game.State, new ChooseOne(P0, "Name a card", options) { NamingFor = needle, AnyName = "CardName" }).Index;

        Assert.Equal("Prodigal Sorcerer", options[named]);
    }

    // Batch 1037: Search at 7 life sent both Baleful Strix, its only fliers, at a Jace, and Griselbrand swung back for 7.
    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    [InlineData(0, false)]
    public void Attacking_with_the_only_fliers_is_dead_to_griselbrand_swinging_back(int attacking, bool dead)
    {
        var game = Start();
        var strixes = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Named("Baleful Strix"), P0, Zone.Battlefield)).ToList();
        Put(game, Cards.Named("Griselbrand"), P1, Zone.Battlefield);
        game.Emit(new LifeChanged(P0, 7 - game.State.Player(P0).Life, "test"));
        Assert.Equal(7, game.State.Player(P0).Life);

        Assert.Equal(dead, MTGEngine.Agents.Search.CombatPlans.DeadOnTheSwingBack(game.State, P0, strixes.Take(attacking).ToImmutableHashSet()));
    }
}
