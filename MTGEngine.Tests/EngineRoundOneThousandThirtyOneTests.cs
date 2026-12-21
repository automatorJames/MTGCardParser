using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandThirtyOneTests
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

    // Checkpoint r1030 (simulate): Illusionary Mask's ability resolved 82 times with no creature card in hand to cast, and
    // Muse Vessel's "choose a card exiled with this artifact" 38 times with none exiled with it.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Illusionary_mask_with_no_creature_in_hand_is_pointless(bool creatureInHand, bool pointless)
    {
        var game = Start();
        for (var n = 0; n < 2; n++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var mask = Put(game, Cards.Named("Illusionary Mask"), P0, Zone.Battlefield);
        if (creatureInHand)
            Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        var activate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mask);

        Assert.Equal(pointless, MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, activate));
    }

    [Fact]
    public void Muse_vessel_with_nothing_exiled_doesnt_choose_among_nothing()
    {
        var game = Start();
        for (var n = 0; n < 2; n++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var vessel = Put(game, Cards.Named("Muse Vessel"), P0, Zone.Battlefield);
        game.Emit(new PriorityGiven(P0));
        var second = game.State.Object(vessel).Card.Abilities.Select((a, i) => (a, i)).Where(x => x.a is ActivatedAbility).Last().i;
        var choose = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == vessel && x.Index == second);

        Assert.True(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, choose));
    }

    sealed class TakesAll : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo => new DecisionResponse(Yes: true),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            _ => new DecisionResponse(),
        };
    }

    // Sweep backlog row 4: Silver Surfer, Cosmic Voyager's "if a land enters this way, it enters tapped" was judged as the
    // trigger resolved, before anything returned, and skipped.
    [Fact]
    public void Silver_surfers_blinked_lands_return_tapped_at_the_end_step()
    {
        var game = Start(new TakesAll());
        var land = Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        var surfer = Put(game, Cards.Named("Silver Surfer, Cosmic Voyager"), P0, Zone.Hand);
        var before = game.Log.Count;
        game.MoveToZone(surfer, Zone.Battlefield);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(land).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(bears).Zone);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(land).Zone);
        Assert.True(game.State.Object(land).Tapped);
        Assert.False(game.State.Object(bears).Tapped);
        Assert.DoesNotContain(game.Log.Skip(before), x => x is EffectSkipped);
    }

    // Open item: Dance of Many's "exile the token" and "when the token leaves the battlefield, sacrifice this enchantment"
    // named the token its enters trigger made, from abilities of their own, and found nothing.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dance_of_many_and_its_token_leave_together(bool danceLeaves)
    {
        var game = Start(new TakesAll());
        var bears = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        var dance = Put(game, Cards.Named("Dance of Many"), P0, Zone.Hand);
        game.MoveToZone(dance, Zone.Battlefield);
        Settle(game);
        var token = game.State.Battlefield.Single(x => x.IsToken && x.Controller == P0).Id;

        game.MoveToZone(danceLeaves ? dance : token, Zone.Graveyard);
        Settle(game);

        Assert.DoesNotContain(game.State.Battlefield, x => x.Id == token);
        Assert.NotEqual(Zone.Battlefield, game.State.Object(dance).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(bears).Zone);
    }

    sealed class NamesKnights : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseOne one when one.Options.Contains("Knight") => new DecisionResponse(one.Options.IndexOf("Knight")),
            ChooseOne => new DecisionResponse(0),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            _ => DecisionResponse.Pass,
        };
    }

    // Batch 1031: Search paid for Leyline Binding with Cavern of Souls' colored mana, "spend this mana only to cast a
    // creature spell of the chosen type".
    [Fact]
    public void Cavern_of_souls_colored_mana_doesnt_pay_for_a_noncreature_spell()
    {
        var game = Start(new NamesKnights());
        var cavern = Put(game, Cards.Named("Cavern of Souls"), P0, Zone.Hand);
        game.MoveToZone(cavern, Zone.Battlefield);
        var recall = Put(game, Cards.Named("Ancestral Recall"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell c && c.Card == recall);

        // Tapped for blue first, as its own action (as the bot did): the mana in the pool keeps the restriction.
        var colored = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == cavern).Last();
        game.Take(colored, P0);
        Assert.NotEmpty(game.State.Player(P0).RestrictedList);
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell c && c.Card == recall);
    }

    // Batch 1031: Search, milled down to six cards, chose no target for Biblioplex Assistant's "put up to one target instant
    // or sorcery card from your graveyard on top of your library" with Swords to Plowshares there: moving a card to a
    // library read as harm.
    [Fact]
    public void Bot_puts_its_own_spell_back_on_top_with_biblioplex_assistant()
    {
        var game = Start(new MTGEngine.Agents.Heuristics.HeuristicAgent(0));
        var bolt = Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Graveyard);
        var assistant = Put(game, Cards.Named("Biblioplex Assistant"), P0, Zone.Hand);
        game.MoveToZone(assistant, Zone.Battlefield);
        Settle(game);

        Assert.Equal(Zone.Library, game.State.Object(bolt).Zone);
        Assert.Equal(bolt, game.State.Player(P0).Library[0]);
    }

    // Batch 1031: cast free by Plargg, Dean of Chaos, Search chose Deadly Vanity, countered by the opponent's Nullstone
    // Gargoyle as the turn's first noncreature spell, over Selfless Glyphweaver.
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, -1)]
    public void Bot_casts_the_free_face_a_gargoyle_wont_counter(bool gargoyle, int expected)
    {
        var game = Start();
        if (gargoyle)
            Put(game, Cards.Named("Nullstone Gargoyle"), P1, Zone.Battlefield);
        var card = Put(game, Cards.Named("Selfless Glyphweaver // Deadly Vanity"), P0, Zone.Exile);
        var obj = game.State.Object(card);
        var ask = new ChooseOne(P0, "Cast which face without paying its mana cost?", [obj.Card.Name, obj.Card.Back.Name, "Don't cast"]);

        // (Without a reason to prefer one, the pick is random: each seed.)
        var answers = Enumerable.Range(0, 20).Select(seed => new MTGEngine.Agents.Heuristics.HeuristicAgent(seed).Decide(game.State, ask).Index).ToList();

        if (expected >= 0)
            Assert.All(answers, x => Assert.Equal(expected, x));
        else
            Assert.True(answers.Distinct().Count() > 1);
    }

    sealed class GreedyModes : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo => new DecisionResponse(Yes: true),
            ChooseOne => new DecisionResponse(0),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            _ => new DecisionResponse(),
        };
    }

    // Batch 1031: Search chose Three Steps Ahead's copy and draw modes with five lands, {u} + {3} + {2}, nine times; each cast
    // was undone. A spree mode whose cost can't be paid on top of the rest isn't offered.
    [Fact]
    public void Spree_offers_only_modes_whose_cost_can_still_be_paid()
    {
        var game = Start(new GreedyModes());
        for (var n = 0; n < 4; n++)
            Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        var steps = Put(game, Cards.Named("Three Steps Ahead"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == steps), P0);

        Assert.Equal(Zone.Stack, game.State.Object(steps).Zone);
    }
}
