
namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredNinetyEightTests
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

    // Batch 996 (unfiled): Search activated Hobgoblin Bandit Lord ("damage equal to the number of goblins that entered the
    // battlefield under your control this turn") with none entered, for 0 damage, again and again.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Activating_damage_that_comes_to_nothing_is_pointless(bool goblinEntered, bool pointless)
    {
        var game = Start();
        var lord = Put(game, Cards.Named("Hobgoblin Bandit Lord"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        game.Emit(new TurnBegan(5, P0));
        if (goblinEntered)
            game.MoveToZone(Put(game, Cards.Vanilla("Goblin", "{R}", 1, 1, "Goblin"), P0, Zone.Hand), Zone.Battlefield);
        var index = game.State.Object(lord).Card.Abilities.ToList().FindIndex(a => a is MTGRulesIR.Model.ActivatedAbility);
        var activate = new ActivateAbility(lord, index, "");
        // Negative case: with a goblin entered this turn it deals 1.
        Assert.Equal(pointless, MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, activate));
    }

    // Sweep backlog (r929): "sacrifice it unless you …" on entering was judged only for paying total power (Phyrexian
    // Dreadnought); Coral Atoll's "return an untapped island you control", Balduvian Horde's discard and the rest weren't.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void A_permanent_that_needs_fodder_it_cant_have_arrives_to_die(bool island, bool dies)
    {
        var game = Start();
        if (island)
            Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        // Negative case: with an untapped Island to return, it stays.
        Assert.Equal(dies, MTGEngine.Agents.Heuristics.Restraint.ArrivesToDie(game.State, P0, Cards.Named("Coral Atoll")));
    }

    // Sweep backlog (r988): Weatherseed Totem's "if it was a creature, return this card to its owner's hand" was judged on the
    // card in the graveyard, never a creature, so an animated Totem that died stayed there (15 cards lowered "was a" tenseless).
    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Graveyard)]
    public void Weatherseed_Totem_returns_if_it_died_a_creature(bool animated, Zone ends)
    {
        var game = Start(new ScriptedAgent().Then((_, d) => d is YesNo ? new DecisionResponse(Yes: true) : null));
        var totem = Put(game, Cards.Named("Weatherseed Totem"), P0, Zone.Battlefield);
        if (animated)
        {
            var animate = Cards.Named("Weatherseed Totem").Abilities.OfType<MTGRulesIR.Model.ActivatedAbility>().Select(a => a.Effect).First(e => MTGRulesIR.Lowering.NodeWalker.Nodes(e).Any(n => n is MTGRulesIR.Model.Animate));
            Interpreter.Execute(animate, new EffectContext(game, P0, totem, new Dictionary<MTGRulesIR.Model.IrNode, System.Collections.Immutable.ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
            Assert.True(Characteristics.Of(game.State, game.State.Object(totem)).IsCreature);
        }
        game.MoveToZone(totem, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        // Negative case: an unanimated Totem stays in the graveyard.
        Assert.Equal(ends, game.State.Object(totem).Zone);
    }

    // Batch 997: Chandra, Flamecaller's +1 made two Elementals and exiled only the first at the end step: the delayed trigger's
    // "them" kept one.
    [Fact]
    public void Chandras_elementals_are_both_exiled_at_the_end_step()
    {
        var game = Start();
        var chandra = Put(game, Cards.Named("Chandra, Flamecaller"), P0, Zone.Battlefield);
        var plus = Cards.Named("Chandra, Flamecaller").Abilities.OfType<MTGRulesIR.Model.LoyaltyAbility>().First();
        Interpreter.Execute(plus.Effect, new EffectContext(game, P0, chandra, new Dictionary<MTGRulesIR.Model.IrNode, System.Collections.Immutable.ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        var elementals = game.State.Battlefield.Where(x => x.Card.IsToken && x.Card.Subtypes.Contains("Elemental")).Select(x => x.Id).ToList();
        Assert.Equal(2, elementals.Count);
        game.Emit(new StepBegan(Step.End, P0));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        // Negative case: neither is left (before, the second was).
        Assert.All(elementals, id => Assert.NotEqual(Zone.Battlefield, game.State.Object(id)?.Zone ?? Zone.Exile));
    }

    // Batch 997: with Cavern of Souls naming Eldrazi out, an Oblivion Sower cast with Eldrazi Temples and Wastes couldn't be
    // countered: the Cavern's "that spell can't be countered", its mana's rider, was read as a rule for every Eldrazi spell.
    [Theory]
    [InlineData("Oblivion Sower", Zone.Graveyard)]
    [InlineData("Carnage Tyrant", Zone.Stack)]
    public void Cavern_of_Souls_protects_only_a_spell_its_mana_paid_for(string name, Zone ends)
    {
        var game = Start();
        var cavern = Put(game, Cards.Named("Cavern of Souls"), P1, Zone.Battlefield);
        game.Emit(new ChoiceRecorded(cavern, "CreatureType", "Eldrazi"));
        game.Emit(new ChoiceRecorded(cavern, "CreatureType", "Dinosaur"));
        game.Emit(new ChoiceRecorded(cavern, "CreatureType", "Eldrazi"));
        var spell = Put(game, Cards.Named(name), P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, null, 6));
        game.Emit(new ManaAdded(P1, Color.Green, 2));
        game.Take(new CastSpell(spell), P1);
        game.CounterSpell(spell);
        // Negative case: a spell whose own text says it can't be countered still can't.
        Assert.Equal(ends, game.State.Object(spell).Zone);
    }

    // Batch 997: Glimpse of Nature resolved and set up nothing: "whenever you cast a creature spell this turn" on a sorcery
    // was a trigger only a permanent could have.
    [Theory]
    [InlineData("Glimpse of Nature", 1)]
    [InlineData("Llanowar Elves", 0)]
    public void Glimpse_of_Nature_draws_for_each_creature_cast_after_it(string first, int draws)
    {
        var game = Start();
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Forest"), P0, Zone.Library);
        var glimpse = Put(game, Cards.Named(first), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        game.Take(new CastSpell(glimpse), P0);
        game.ResolveStack();
        var elves = Put(game, Cards.Named("Llanowar Elves"), P0, Zone.Hand);
        var hand = game.State.Player(P0).Hand.Count;
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        game.Take(new CastSpell(elves), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        // Negative case: with no Glimpse first, casting a creature draws nothing.
        Assert.Equal(hand - 1 + draws, game.State.Player(P0).Hand.Count);
    }

    // Batch 997: Dryad Arbor wasn't green (its color indicator wasn't read), so Natural Order couldn't sacrifice or find it.
    [Theory]
    [InlineData("Dryad Arbor", true)]
    [InlineData("Ancestral Vision", false)]
    public void A_color_indicator_gives_a_costless_card_its_color(string name, bool green)
    {
        var game = Start();
        var card = Put(game, Cards.Named(name), P0, Zone.Battlefield);
        var colors = Characteristics.Of(game.State, game.State.Object(card)).Colors;
        Assert.Equal(green, colors.Contains(Color.Green));
        // Negative case: Ancestral Vision is blue, not green, and not colorless either.
        Assert.Single(colors);
    }

    // Batch 997: Jace, Unraveler of Secrets' emblem countered Cut and then Ribbons, cast from the graveyard the same turn: the one
    // card cast twice was its controller's "first spell" both times, counted up to its first casting.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void A_card_cast_again_in_a_turn_isnt_the_first_spell_again(bool castBefore, bool first)
    {
        var game = Start();
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        var firstSpell = new MTGRulesIR.Model.ObjectFilter(Kinds: [new MTGRulesIR.Model.Term("Spell", nameof(MTGRulesIR.Model.ObjectKind))],
            Qualifiers: [new MTGRulesIR.Model.Qualifier("First", Vocabulary: "SpellOrdinal")]);
        var card = Put(game, Cards.Named("Cut // Ribbons"), P1, Zone.Hand);
        if (castBefore)
        {
            game.MoveToZone(card, Zone.Stack, P1);
            game.Emit(new SpellCast(new StackItem(game.State.NextStackId, P1, card, StackKind.Spell, [], [], Spell: card)));
            game.MoveToZone(card, Zone.Graveyard);
        }
        game.MoveToZone(card, Zone.Stack, P1);
        game.Emit(new SpellCast(new StackItem(game.State.NextStackId, P1, card, StackKind.Spell, [], [], Spell: card)));
        // Negative case: cast once, it is the first.
        Assert.Equal(first, Filters.Matches(game.State, firstSpell, game.State.Object(card), P0, null));
    }

    // Batch 997: Search's Unmoored Ego named Spell Shrivel and exiled none of the four: a fetch-land bot scored every search's
    // cards by whose they were, so the opponent's were worth less than taking nothing from an "up to four".
    [Fact]
    public void The_bot_takes_the_opponents_cards_its_search_finds()
    {
        var game = Start();
        var shrivels = Enumerable.Range(0, 4).Select(i => Put(game, Cards.Named("Lightning Bolt"), P0, i < 2 ? Zone.Library : Zone.Graveyard)).ToList();
        var bot = new MTGEngine.Agents.Heuristics.HeuristicAgent(1, fetchLands: true);
        var choose = new ChooseTargets(P1, "Search: choose cards", shrivels.Select(TargetRef.Of).ToImmutableList(), 0, 4);
        Assert.Equal(4, bot.Decide(game.State, choose).Targets.Count);
        // Negative case: searching its own library, it still takes its own cards.
        var own = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Named("Lightning Bolt"), P1, Zone.Library)).ToList();
        Assert.Equal(2, bot.Decide(game.State, choose with { Candidates = own.Select(TargetRef.Of).ToImmutableList(), Max = 2 }).Targets.Count);
    }

    // Batch 997: Cavern of Souls' creature type list offered "Forest", Dryad Arbor's land type.
    [Fact]
    public void A_creature_type_choice_offers_no_land_type()
    {
        var game = Start();
        var cavern = Put(game, Cards.Named("Cavern of Souls"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Dryad Arbor"), P0, Zone.Battlefield);
        var options = Choices.Options("CreatureType", P0, new EffectContext(game, P0, cavern, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)), []);
        Assert.DoesNotContain("Forest", options);
        // Negative case: its creature type is offered.
        Assert.Contains("Dryad", options);
    }

    // Sweep (batch 997): Unmoored Ego's "that player shuffles, then draws a card for each card exiled from their hand this way"
    // had its caster draw (Lost Legacy, Deadly Cover-Up, The Stone Brain, The End, Test of Talents too).
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Unmoored_Egos_victim_draws_for_the_cards_taken_from_their_hand(bool inHand)
    {
        static DecisionResponse Answer(GameState _, Decision d) => d switch
        {
            ChooseOne one when one.Options.Contains("Lightning Bolt") => new DecisionResponse(Index: one.Options.IndexOf("Lightning Bolt")),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates),
            _ => null,
        };
        var game = Start(new ScriptedAgent().Then(Answer).Then(Answer).Then(Answer).Then(Answer));
        for (var i = 0; i < 5; i++)
        {
            Put(game, Cards.Basic("Swamp"), P0, Zone.Library);
            Put(game, Cards.Basic("Mountain"), P1, Zone.Library);
        }
        var bolt = Put(game, Cards.Named("Lightning Bolt"), P1, inHand ? Zone.Hand : Zone.Graveyard);
        // (A name the caster knows to offer.)
        Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Graveyard);
        var ego = Put(game, Cards.Named("Unmoored Ego"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 1));
        game.Emit(new ManaAdded(P0, Color.Black, 1));
        game.Emit(new ManaAdded(P0, null, 1));
        var mine = game.State.Player(P0).Hand.Count;
        var theirs = game.State.Player(P1).Hand.Count;
        game.Take(new CastSpell(ego), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Exile, game.State.Object(bolt).Zone);
        Assert.Equal(mine - 1, game.State.Player(P0).Hand.Count);
        // Negative case: a Bolt taken from the graveyard draws nothing.
        Assert.Equal(theirs, game.State.Player(P1).Hand.Count);
        Assert.DoesNotContain(game.Log, e => e is ZoneMoved { From: Zone.Library, To: Zone.Hand });
    }
}
