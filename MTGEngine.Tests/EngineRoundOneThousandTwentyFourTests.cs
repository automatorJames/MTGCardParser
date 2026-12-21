using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandTwentyFourTests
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

    sealed class Picks(int option) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseOne => DecisionResponse.Choose(option),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    // Batch 1024: riot's haste lasted only until end of turn (Ghor-Clan Wrecker); "if you don't, it gains haste" keeps it.
    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void Riots_haste_outlasts_the_turn(int option, bool haste)
    {
        var game = Start(new Picks(option));
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var vandal = Put(game, Cards.Named("Burning-Tree Vandal"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == vandal), P0);
        Settle(game);
        game.PlayTurn(P1);

        var traits = Characteristics.Of(game.State, game.State.Object(vandal));
        Assert.Equal(haste, traits.Keywords.Contains("Haste"));
        // Negative case: the counter instead.
        Assert.Equal(haste ? 0 : 1, game.State.Object(vandal).CountersOf("+1/+1"));
    }

    sealed class Combat : IDecisionMaker
    {
        public ObjectId? Attacker;
        public ObjectId? Desert;
        public Step ActivateIn = Step.EndCombat;
        public bool Offered;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAttackers attackers:
                    return new DecisionResponse(Objects: attackers.Candidates.Where(x => x == Attacker).ToImmutableList());
                case ChooseBlockers:
                    return new DecisionResponse(Blocks: []);
                case ChooseTargets targets:
                    return DecisionResponse.Of(targets.Candidates.Take(1));
                case ChooseAction act:
                {
                    var i = act.Options.FindIndex(x => x is ActivateAbility a && a.Source == Desert && a.Text.Contains("damage"));
                    if (i >= 0 && state.Step == ActivateIn && !Offered)
                    {
                        Offered = true;
                        return DecisionResponse.Choose(i);
                    }
                    return DecisionResponse.Pass;
                }
                default:
                    return new DecisionResponse();
            }
        }
    }

    // Batch 1024: combat ended as the end of combat step began, so Desert ("activate only during the end of combat step")
    // had no attacking creature to target. Creatures leave combat as that step ends (511.3).
    [Fact]
    public void Desert_shoots_an_attacker_during_the_end_of_combat_step()
    {
        var us = new Combat();
        var them = new Combat();
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, us, them, 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        us.Desert = Put(game, Cards.Named("Desert"), P0, Zone.Battlefield);
        var squirrel = Put(game, Cards.Vanilla("Squirrel", "{G}", 1, 1), P1, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P1));
        them.Attacker = squirrel;

        game.PlayTurn(P1);

        Assert.True(us.Offered);
        Assert.Equal(Zone.Graveyard, game.State.Object(squirrel).Zone);
        Assert.Equal(19, game.State.Player(P0).Life);
        // Negative case: nothing is still attacking once the step is over.
        Assert.DoesNotContain(game.State.Battlefield, x => x.Attacking);
    }

    sealed class TakesAll(bool reveal) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: reveal),
                ChooseTargets targets => DecisionResponse.Of(reveal ? targets.Candidates.Take(targets.Max) : targets.Candidates.Take(targets.Min)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    // Batch 1024: with four of the five cards revealed and taken, the fifth stayed on top (Lead the Stampede).
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Lead_the_stampede_puts_the_unrevealed_card_on_the_bottom(bool reveal)
    {
        var game = Start(new TakesAll(reveal));
        ObjectId OnTop(CardDefinition card)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
            game.MoveToZone(id, Zone.Library, P0, position: 0);
            return id;
        }
        var spare = OnTop(Cards.Named("Lead the Stampede"));
        var bears = Enumerable.Range(0, 4).Select(_ => OnTop(Cards.Vanilla("Bear", "{1}{G}", 2, 2))).ToList();
        game.Emit(new ObjectCreated(new GameObject(new ObjectId(game.State.NextObjectId), Cards.Basic("Forest"), P0, P0, Zone.Hand)));
        var spell = Put(game, Cards.Named("Lead the Stampede"), P0, Zone.Hand);
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);

        var library = game.State.Player(P0).Library;
        Assert.Equal(reveal ? Zone.Hand : Zone.Library, game.State.Object(bears[0]).Zone);
        Assert.DoesNotContain(library.Take(library.Count - 5), x => x == spare || bears.Contains(x));
    }

    // Batch 1024: Gifts Ungiven put all four found cards into the hand, then the opponent's two from the hand into the
    // graveyard; they go from the library to the graveyard, the rest to the hand.
    [Fact]
    public void Gifts_ungiven_puts_the_chosen_cards_into_the_graveyard_from_the_library()
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Island"), 30));
        var game = GameExtensions.Started(deck, deck, new TakesAll(true), new TakesAll(true), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var names = new[] { "Ant", "Bat", "Cat", "Dog" };
        var found = names.Select(n => Put(game, Cards.Vanilla(n, "{1}{G}", 1, 1), P0, Zone.Library)).ToList();
        for (var n = 0; n < 4; n++)
            Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        var gifts = Put(game, Cards.Named("Gifts Ungiven"), P0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == gifts), P0);
        Settle(game);

        var start = game.Log.ToList().FindIndex(x => x is SpellCast);
        var moves = game.Log.Skip(start).OfType<ZoneMoved>().Where(x => x.Object != gifts).ToList();
        Assert.Equal(2, moves.Count(x => x is { From: Zone.Library, To: Zone.Graveyard }));
        Assert.Equal(2, moves.Count(x => x is { From: Zone.Library, To: Zone.Hand }));
        // Negative case: nothing went on from the hand to the graveyard.
        Assert.DoesNotContain(moves, x => x is { From: Zone.Hand, To: Zone.Graveyard });
    }

    // Batch 1024: with Mishra's Workshop untapped (artifact spells only), Hangarback Walker was offered only X = 0 under
    // Sphere of Resistance.
    [Fact]
    public void Restricted_mana_counts_toward_x_for_a_spell_it_can_pay_for()
    {
        var game = Start();
        Put(game, Cards.Named("Mishra's Workshop"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Mox Sapphire"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Sphere of Resistance"), P0, Zone.Battlefield);
        var walker = Put(game, Cards.Named("Hangarback Walker"), P0, Zone.Hand);

        // {x}{x} with x = 1 is {2}, and the Sphere adds {1}: three of the four mana.
        Assert.Equal(1, game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == walker).MaxX);
    }

    // Batch 1024: Indomitable Creativity was offered X = 2 counting a Powerstone's mana, which can't be spent on a nonartifact spell.
    [Fact]
    public void Powerstone_mana_doesnt_count_toward_x_for_a_nonartifact_spell()
    {
        var game = Start();
        for (var n = 0; n < 4; n++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        System.Collections.Immutable.ImmutableList<MTGRulesIR.Model.Ability> rules =
        [
            new MTGRulesIR.Model.ActivatedAbility([new MTGRulesIR.Model.TapSelf()], new MTGRulesIR.Model.AddMana([new MTGRulesIR.Model.ManaAmount(["{c}"])])),
            new MTGRulesIR.Model.StaticAbility(new MTGRulesIR.Model.ManaRestriction("NotFor", [new MTGRulesIR.Model.Playable("Cast", new MTGRulesIR.Model.ObjectSelector(MTGRulesIR.Model.Quantifier.Any,
                new MTGRulesIR.Model.ObjectFilter(Kinds: [new MTGRulesIR.Model.Term("Spell", "ObjectKind")], Qualifiers: [new MTGRulesIR.Model.Qualifier("Artifact", Negated: true, Vocabulary: "CardType")])))])),
        ];
        var powerstone = new CardDefinition("Powerstone", ManaCost.Parse(""), [], ["Artifact"], ["Powerstone"], null, null, null, rules, [], [], IsToken: true);
        Put(game, powerstone, P0, Zone.Battlefield);
        var creativity = Put(game, Cards.Named("Indomitable Creativity"), P0, Zone.Hand);

        Assert.Equal(1, game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == creativity).MaxX);
    }

    // Batch 1024: the Workshop mana Sphere of Resistance didn't need stayed in the pool without its restriction and paid for
    // Inventors' Fair's ability.
    [Fact]
    public void Leftover_workshop_mana_keeps_its_restriction()
    {
        var game = Start();
        Put(game, Cards.Named("Mishra's Workshop"), P0, Zone.Battlefield);
        var sphere = Put(game, Cards.Named("Sphere of Resistance"), P0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == sphere), P0);

        var you = game.State.Player(P0);
        Assert.Equal(0, you.Pool.Colorless);
        var left = Assert.Single(you.RestrictedList);
        Assert.Equal(1, left.Amount);
        // Negative case: it can't pay for {1} of anything but an artifact spell.
        Assert.False(ManaPayment.CanPay(game.State, P0, ManaCost.Parse("{1}"), purpose: new ManaPayment.Purpose(Activating: game.State.Object(sphere))));
    }

    // Batch 1024: Giada, Font of Hope counted an angel entering together with another (Kayla's Reconstruction) as one already
    // controlled, so the second got three counters instead of two.
    [Fact]
    public void Giada_doesnt_count_angels_entering_together()
    {
        var game = Start();
        Put(game, Cards.Named("Giada, Font of Hope"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Serra Angel"), P0, Zone.Battlefield);
        var first = Put(game, Cards.Named("Serra Angel"), P0, Zone.Hand);
        var second = Put(game, Cards.Named("Serra Angel"), P0, Zone.Hand);

        game.MoveToZone(first, Zone.Battlefield, P0);
        game.MoveToZone(second, Zone.Battlefield, P0);

        Assert.Equal(2, game.State.Object(first).Counters.GetValueOrDefault("+1/+1"));
        Assert.Equal(2, game.State.Object(second).Counters.GetValueOrDefault("+1/+1"));

        // Negative case: one entering after the other resolved apart sees it.
        var third = Put(game, Cards.Named("Serra Angel"), P0, Zone.Hand);
        game.MoveToZone(third, Zone.Battlefield, P0);
        Assert.Equal(4, game.State.Object(third).Counters.GetValueOrDefault("+1/+1"));
    }

    // Batch 1024: Omnath, Locus of Creation's first landfall added {r}{g}{w}{u}: the draw as it entered counted as a resolution of
    // its landfall ability.
    [Fact]
    public void Omnaths_first_landfall_gains_life_after_its_enter_draw()
    {
        var game = Start();
        foreach (var land in new[] { "Mountain", "Forest", "Plains", "Island" })
            Put(game, Cards.Basic(land), P0, Zone.Battlefield);
        var omnath = Put(game, Cards.Named("Omnath, Locus of Creation"), P0, Zone.Hand);
        var plains = Put(game, Cards.Basic("Plains"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == omnath), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(omnath).Zone);

        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == plains), P0);
        Settle(game);

        Assert.Equal(24, game.State.Player(P0).Life);
        Assert.Equal(0, game.State.Player(P0).Pool.Total);
    }

    sealed class Records(int option) : IDecisionMaker
    {
        public readonly List<Decision> Asked = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            return decision switch
            {
                ChooseOne => DecisionResponse.Choose(option),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    // Batch 1024: Bring to Light asked twice whether to cast the card it found, and never offered Deadly Vanity, the back face of
    // Selfless Glyphweaver.
    [Theory]
    [InlineData(1, Zone.Graveyard)]
    [InlineData(0, Zone.Battlefield)]
    public void Bring_to_light_asks_once_and_offers_either_face(int option, Zone ends)
    {
        var agent = new Records(option);
        var game = Start(agent);
        foreach (var land in new[] { "Forest", "Island", "Plains", "Plains", "Plains" })
            Put(game, Cards.Basic(land), P0, Zone.Battlefield);
        var weaver = Put(game, Cards.Named("Selfless Glyphweaver // Deadly Vanity"), P0, Zone.Library);
        var bring = Put(game, Cards.Named("Bring to Light"), P0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bring), P0);
        game.ResolveStack();

        // Deadly Vanity resolves into the graveyard; Selfless Glyphweaver onto the battlefield.
        Assert.Equal(ends, game.State.Object(weaver).Zone);
        // One "you may cast" question, then which face: no second "cast it without paying its mana cost?".
        Assert.Single(agent.Asked.OfType<YesNo>(), x => x.Prompt.Contains("cast", StringComparison.OrdinalIgnoreCase));
        Assert.Single(agent.Asked.OfType<ChooseOne>(), x => x.Prompt.Contains("face", StringComparison.OrdinalIgnoreCase));
    }

    sealed class PicksLast : IDecisionMaker
    {
        public readonly List<ChooseTargets> Asked = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets choose)
            {
                Asked.Add(choose);
                return new DecisionResponse(Targets: choose.Candidates.TakeLast(Math.Max(1, choose.Min)).ToImmutableList());
            }
            return decision is ChooseAction ? DecisionResponse.Pass : new DecisionResponse();
        }
    }

    // Batch 1024: Tangle Wire's "that player taps an untapped artifact, creature, or land they control" was chosen by Tangle
    // Wire's controller; the upkeep player chooses.
    [Fact]
    public void Tangle_wire_lets_the_upkeep_player_choose_what_to_tap()
    {
        var them = new PicksLast();
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, new PassiveAgent(), them, 0);
        var wire = Put(game, Cards.Named("Tangle Wire"), P0, Zone.Battlefield);
        // (Fading 4: it entered with four fade counters, so three or four of the five lands are tapped.)
        var lands = Enumerable.Range(0, 5).Select(_ => Put(game, Cards.Basic("Forest"), P1, Zone.Battlefield)).ToList();
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);

        Assert.NotEmpty(them.Asked);
        Assert.All(them.Asked, x => Assert.Equal(P1, x.Player));
        // P1 tapped what P1 picked, the last of the untapped ones each time.
        Assert.False(game.State.Object(lands[0]).Tapped);
        Assert.True(game.State.Object(lands[4]).Tapped);
    }

    // Batch 1024: Phyrexian Revoker naming Krosan Tusker still let Tusker cycle from the hand.
    [Fact]
    public void Revoker_naming_a_card_stops_its_cycling_from_hand()
    {
        var game = Start();
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        var tusker = Put(game, Cards.Named("Krosan Tusker"), P0, Zone.Hand);
        Assert.Contains(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == tusker);

        var revoker = Put(game, Cards.Named("Phyrexian Revoker"), P1, Zone.Battlefield);
        game.Emit(new ChoiceRecorded(revoker, "CardName", "Krosan Tusker"));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == tusker);

        // Negative case: another name leaves it.
        game.Emit(new ChoiceRecorded(revoker, "CardName", "Blastoderm"));
        Assert.Contains(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == tusker);
    }

    // Batch 1024: Fable of the Mirror-Breaker returned to its owner's hand with chapter III on the stack was exiled from the hand
    // and returned transformed; the card in the hand is a new object the ability can't find.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fable_chapter_three_cant_find_the_saga_once_bounced(bool bounced)
    {
        var game = Start();
        var fable = Put(game, Cards.Named("Fable of the Mirror-Breaker // Reflection of Kiki-Jiki"), P0, Zone.Battlefield);
        Settle(game);
        game.Emit(new CountersChanged(fable, "lore", 2));
        game.CheckStateAndTriggers();
        if (bounced)
            game.MoveToZone(fable, Zone.Hand);
        Settle(game);

        var card = game.State.Object(fable);
        Assert.Equal(bounced ? Zone.Hand : Zone.Battlefield, card.Zone);
        Assert.Equal(!bounced, card.Transformed);
    }

    sealed class TargetsOpponent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets choose when choose.Candidates.Contains(TargetRef.Of(P1)) => new DecisionResponse(Targets: [TargetRef.Of(P1)]),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    // Batch 1024: Sirocco discarded only the first of two blue instants the player didn't pay 4 life for.
    [Fact]
    public void Sirocco_discards_each_unpaid_blue_instant()
    {
        var game = Start(new TargetsOpponent());
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var sirocco = Put(game, Cards.Named("Sirocco"), P0, Zone.Hand);
        var pierces = new[] { Put(game, Cards.Named("Spell Pierce"), P1, Zone.Hand), Put(game, Cards.Named("Spell Pierce"), P1, Zone.Hand) };
        var land = Put(game, Cards.Basic("Mountain"), P1, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == sirocco), P0);
        Settle(game);

        Assert.All(pierces, x => Assert.Equal(Zone.Graveyard, game.State.Object(x).Zone));
        // Negative case: what isn't a blue instant stays.
        Assert.Equal(Zone.Hand, game.State.Object(land).Zone);
        Assert.Equal(20, game.State.Player(P1).Life);
    }

    sealed class SeesSearch : IDecisionMaker
    {
        public readonly List<ChooseTargets> Asked = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets choose)
                Asked.Add(choose);
            return decision switch
            {
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    // Batch 1024: Green Sun's Zenith didn't offer Dryad Arbor, a green creature card with mana value 0.
    [Fact]
    public void Green_suns_zenith_offers_dryad_arbor()
    {
        var agent = new SeesSearch();
        var game = Start(agent);
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        var arbor = Put(game, Cards.Named("Dryad Arbor"), P0, Zone.Library);
        var zenith = Put(game, Cards.Named("Green Sun's Zenith"), P0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == zenith), P0);
        Settle(game);

        Assert.Contains(agent.Asked, x => x.Candidates.Contains(TargetRef.Of(arbor)));
    }

    // Batch 1024: Chancellor of the Annex revealed from the opening hand never countered the opponent's first spell.
    [Fact]
    public void Chancellor_revealed_from_the_opening_hand_taxes_the_first_spell()
    {
        var game = Start();
        var chancellor = Put(game, Cards.Named("Chancellor of the Annex"), P0, Zone.Hand);
        var reveal = game.State.Object(chancellor).Card.Abilities.OfType<EffectLine>().Select(x => x.Effect).OfType<Conditional>().First();
        Interpreter.Execute(reveal.Then, new EffectContext(game, P0, chancellor, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), 0, new Dictionary<string, ImmutableList<TargetRef>>()));

        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Put(game, Cards.Basic("Island"), P1, Zone.Battlefield);
        var opt = Put(game, Cards.Named("Opt"), P1, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == opt), P1);
        game.CheckStateAndTriggers();

        Assert.Equal(2, game.State.Stack.Count);
        Settle(game);

        // Negative case: only the first spell of the game.
        Put(game, Cards.Basic("Island"), P1, Zone.Battlefield);
        var second = Put(game, Cards.Named("Opt"), P1, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == second), P1);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
    }

    // Batch 1024: the initiative's upkeep venture happened without a trigger on the stack, Arena offered no choice of exit, and
    // Archives led on to Catacombs instead of Throne of the Dead Three.
    [Theory]
    [InlineData(5, 1, 8)]
    [InlineData(5, 0, 7)]
    [InlineData(7, 0, 9)]
    [InlineData(6, 0, 8)]
    public void Undercity_follows_its_map_from_a_trigger_on_the_stack(int from, int option, int to)
    {
        var game = Start(new Picks(option));
        game.Emit(new TookInitiative(P0));
        game.Emit(new Ventured(P0, from, Game.Undercity));

        game.PlayTurn(P0);

        // (Throne of the Dead Three, the last room, completes the dungeon.)
        Assert.Equal(to, game.Log.OfType<Ventured>().Last().Room);
        Assert.Contains(game.Log, x => x is Triggered { Item.Description: var said } && said.Contains("initiative", StringComparison.OrdinalIgnoreCase));
    }

    // Batch 1024: Search cast Drown in the Loch's destroy mode with none of the opponent's creatures small enough, and destroyed
    // its own token (a Shark, a Goblin Shaman).
    [Theory]
    [InlineData(0, true)]
    [InlineData(5, false)]
    public void Drown_in_the_loch_destroy_mode_is_dead_without_a_small_enough_opposing_creature(int graveyard, bool dead)
    {
        var game = Start();
        Put(game, Cards.Named("Serra Angel"), P1, Zone.Battlefield);
        Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        for (var n = 0; n < graveyard; n++)
            Put(game, Cards.Basic("Mountain"), P1, Zone.Graveyard);
        var drown = Put(game, Cards.Named("Drown in the Loch"), P0, Zone.Hand);
        var destroy = game.State.Object(drown).Card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<Destroy>().First();

        Assert.Equal(dead, MTGEngine.Agents.Heuristics.Restraint.DeadMode(game.State, P0, destroy, drown));
    }

    // Batch 1024: Search's Phyrexian Revoker named Blastoderm, which has no activated abilities, over Priest of Titania.
    [Fact]
    public void Bot_revoker_names_a_card_with_activated_abilities()
    {
        var game = Start();
        Put(game, Cards.Named("Blastoderm"), P1, Zone.Battlefield);
        Put(game, Cards.Named("Priest of Titania"), P1, Zone.Battlefield);
        var revoker = Put(game, Cards.Named("Phyrexian Revoker"), P0, Zone.Battlefield);
        var bot = new MTGEngine.Agents.Heuristics.HeuristicAgent(0);
        var options = ImmutableList.Create("Blastoderm", "Priest of Titania");

        var named = bot.Decide(game.State, new ChooseOne(P0, "Name a nonland card name", options) { NamingFor = revoker }).Index;
        Assert.Equal("Priest of Titania", options[named]);

        // Negative case: naming for anything else still takes the biggest creature.
        var other = bot.Decide(game.State, new ChooseOne(P0, "Name a nonland card name", options)).Index;
        Assert.Equal("Blastoderm", options[other]);
    }

    // Batch 1024: Search's Karn animated its own Mox Sapphire and Lotus Petal (mana value 0), which died as 0/0s.
    [Fact]
    public void Bot_karn_animates_no_artifact_of_its_own_that_would_die()
    {
        var game = Start();
        var karn = Put(game, Cards.Named("Karn, the Great Creator"), P0, Zone.Battlefield);
        var mox = Put(game, Cards.Named("Mox Sapphire"), P0, Zone.Battlefield);
        var stone = Put(game, Cards.Named("Mind Stone"), P0, Zone.Battlefield);
        var theirs = Put(game, Cards.Named("Mox Sapphire"), P1, Zone.Battlefield);
        var slot = game.State.Object(karn).Card.Abilities.OfType<LoyaltyAbility>().Select(x => x.Effect).OfType<Animate>().First().Objects;
        var prompt = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(mox), TargetRef.Of(stone), TargetRef.Of(theirs)], 0, 1, karn, slot);

        var ranked = MTGEngine.Agents.Heuristics.HeuristicAgent.Rank(game.State, prompt).ToDictionary(x => x.Target, x => x.Score);

        Assert.True(ranked[TargetRef.Of(mox)] < 0);
        // Negative cases: the opponent's Mox dies (the best), its own Mind Stone survives as a 2/2.
        Assert.True(ranked[TargetRef.Of(theirs)] > ranked[TargetRef.Of(stone)]);
        Assert.True(ranked[TargetRef.Of(stone)] > ranked[TargetRef.Of(mox)]);
    }

    // Batch 1024: Search cracked Scalding Tarn with no Island or Mountain left in its library.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Bot_doesnt_crack_a_fetch_land_with_nothing_to_find(bool islandLeft, bool pointless)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var tarn = Put(game, Cards.Named("Scalding Tarn"), P0, Zone.Battlefield);
        if (islandLeft)
            Put(game, Cards.Basic("Island"), P0, Zone.Library);
        var crack = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == tarn);

        Assert.Equal(pointless, MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, crack));
    }

    // Batch 1024: Search cast Hurkyl's Recall at an opponent who controlled no artifacts.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Bot_holds_hurkyls_recall_with_no_opposing_artifact(bool theyHaveOne, bool nothing)
    {
        var game = Start();
        Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Mind Stone"), P0, Zone.Battlefield);
        if (theyHaveOne)
            Put(game, Cards.Named("Mox Sapphire"), P1, Zone.Battlefield);
        var recall = Put(game, Cards.Named("Hurkyl's Recall"), P0, Zone.Hand);
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == recall);

        Assert.Equal(nothing, MTGEngine.Agents.Heuristics.Restraint.FindsNothing(game.State, P0, cast));
    }

    // Batch 1024: on the legend rule Search kept its tapped Nykthos over the untapped one it had just played.
    [Fact]
    public void Bot_keeps_the_untapped_copy_on_the_legend_rule()
    {
        var game = Start();
        var tapped = Put(game, Cards.Named("Nykthos, Shrine to Nyx"), P0, Zone.Battlefield);
        game.Tap(tapped, P0);
        var fresh = Put(game, Cards.Named("Nykthos, Shrine to Nyx"), P0, Zone.Battlefield);
        var bot = new MTGEngine.Agents.Heuristics.HeuristicAgent(0);
        var prompt = new ChooseTargets(P0, "Legend rule: keep one", [TargetRef.Of(tapped), TargetRef.Of(fresh)], 1, 1);

        Assert.Equal(TargetRef.Of(fresh), Assert.Single(bot.Decide(game.State, prompt).Targets));
    }

    // Batch 1024: Search re-equipped Accorder's Shield onto the creature it was on, and paid equip {3} beside Puresteel
    // Paladin's metalcraft equip {0}.
    [Fact]
    public void Bot_equips_neither_where_it_is_nor_for_more_than_it_must()
    {
        var game = Start();
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Basic("Plains"), P0, Zone.Battlefield);
        var bear = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        var other = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        var shield = Put(game, Cards.Named("Accorder's Shield"), P0, Zone.Battlefield);
        game.Emit(new Attached(shield, bear));

        var equip = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == shield);
        var slot = game.State.Object(shield).Card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<Attach>().FirstOrDefault()?.To
            ?? Characteristics.AbilitiesOf(game.State, game.State.Object(shield)).OfType<ActivatedAbility>().Select(x => x.Effect).OfType<Attach>().First().To;
        var prompt = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(bear), TargetRef.Of(other)], 1, 1, shield, slot);
        var ranked = MTGEngine.Agents.Heuristics.HeuristicAgent.Rank(game.State, prompt).ToDictionary(x => x.Target, x => x.Score);
        Assert.True(ranked[TargetRef.Of(bear)] < 0);
        Assert.True(ranked[TargetRef.Of(other)] > 0);
        Assert.False(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, equip));

        // With metalcraft's equip {0} as well, the equip {3} is pointless.
        Put(game, Cards.Named("Puresteel Paladin"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Mind Stone"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Mind Stone"), P0, Zone.Battlefield);
        var equips = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == shield).ToList();
        Assert.Equal(2, equips.Count);
        Assert.Single(equips, x => MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, x));
    }

    // Batch 1024: Search at 1 life cast a spell under its own Treacherous Blessing and lost to the life-loss trigger.
    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Bot_doesnt_cast_into_its_own_lethal_cast_trigger(int life, bool lethal)
    {
        var game = Start();
        Put(game, Cards.Named("Treacherous Blessing"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Hand);
        game.Emit(new LifeChanged(P0, life - game.State.Player(P0).Life, "test"));
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt);

        Assert.Equal(lethal, MTGEngine.Agents.Heuristics.Restraint.FindsNothing(game.State, P0, cast));
    }

    // Batch 1024: Search's Yorion exiled its own Knight tokens with its enters trigger, losing them for good.
    [Fact]
    public void Bot_yorion_blinks_no_token()
    {
        var game = Start(new MTGEngine.Agents.Heuristics.HeuristicAgent(0));
        game.CreateToken(new TokenSpec(Predefined: "Food"), P0);
        var token = game.State.Battlefield.Single(x => x.IsToken).Id;
        var wall = Put(game, Cards.Named("Wall of Omens"), P0, Zone.Battlefield);
        var yorion = Put(game, Cards.Named("Yorion, Sky Nomad"), P0, Zone.Battlefield);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(token)?.Zone);
        // Negative case: a permanent with an enters ability is blinked.
        Assert.NotEqual(Zone.Battlefield, game.State.Object(wall).Zone);
    }

    // Batch 1024: Search sacrificed Pernicious Deed at x = 0 for one token.
    [Theory]
    [InlineData(0, true)]
    [InlineData(3, false)]
    public void Bot_holds_pernicious_deed_until_it_sweeps_enough(int lands, bool pointless)
    {
        var game = Start();
        for (var n = 0; n < lands; n++)
            Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        var deed = Put(game, Cards.Named("Pernicious Deed"), P0, Zone.Battlefield);
        game.CreateToken(new TokenSpec(Predefined: "Food"), P1);
        Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        Put(game, Cards.Named("Mind Stone"), P1, Zone.Battlefield);
        var sacrifice = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == deed);

        Assert.Equal(pointless, MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, sacrifice));
    }

    // Batch 1024: Search activated Hopeless Nightmare's "sacrifice this enchantment" again in response to the first.
    [Fact]
    public void Bot_doesnt_sacrifice_hopeless_nightmare_twice()
    {
        var game = Start();
        for (var n = 0; n < 6; n++)
            Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        var nightmare = Put(game, Cards.Named("Hopeless Nightmare"), P0, Zone.Battlefield);
        var first = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == nightmare);
        Assert.False(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, first));
        game.Take(first, P0);

        Assert.Contains(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == nightmare);
        Assert.All(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == nightmare), again => Assert.True(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, again)));
    }

    // Batch 1024: Search cast Infernal Tutor revealing the last copy of a card, so it found nothing.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Bot_holds_infernal_tutor_with_nothing_to_find(bool copyLeft, bool nothing)
    {
        var game = Start();
        Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Dark Ritual"), P0, Zone.Hand);
        if (copyLeft)
            Put(game, Cards.Named("Dark Ritual"), P0, Zone.Library);
        var tutor = Put(game, Cards.Named("Infernal Tutor"), P0, Zone.Hand);
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == tutor);

        Assert.Equal(nothing, MTGEngine.Agents.Heuristics.Restraint.FindsNothing(game.State, P0, cast));
    }

    // Batch 1024: Search cast Find with no targets while Hydroid Krasis was in its graveyard.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bot_finds_the_creature_in_its_graveyard(bool search)
    {
        var game = Start(search
            ? new MTGEngine.Agents.Search.SearchAgent(new MTGEngine.Agents.Heuristics.HeuristicAgent(0), new MTGEngine.Agents.Search.SearchOptions(Rollouts: 2, Seed: 1, Parallelism: 1))
            : new MTGEngine.Agents.Heuristics.HeuristicAgent(0));
        Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        var krasis = Put(game, Cards.Named("Hydroid Krasis"), P0, Zone.Graveyard);
        var find = Put(game, Cards.Named("Find // Finality"), P0, Zone.Hand);
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == find);
        game.Take(cast, P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(krasis).Zone);
    }

    // Batch 1024: Search cast Dark Ritual (and Cabal Ritual) then passed with the mana floating instead of casting Ad Nauseam.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bot_follows_its_ritual_with_ad_nauseam(bool search)
    {
        var game = Start(new MTGEngine.Agents.Heuristics.HeuristicAgent(0));
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        var ritual = Put(game, Cards.Named("Dark Ritual"), P0, Zone.Hand);
        var nauseam = Put(game, Cards.Named("Ad Nauseam"), P0, Zone.Hand);
        foreach (var _ in Enumerable.Range(0, 10)) Put(game, Cards.Basic("Swamp"), P0, Zone.Library);
        var searcher = new MTGEngine.Agents.Search.SearchAgent(new MTGEngine.Agents.Heuristics.HeuristicAgent(0), new MTGEngine.Agents.Search.SearchOptions(Rollouts: 8, Seed: 1, Parallelism: 1));
        var heuristic = new MTGEngine.Agents.Heuristics.HeuristicAgent(0);
        for (var n = 0; n < 6 && game.State.Object(nauseam).Zone == Zone.Hand; n++)
        {
            var actions = game.LegalActions(P0);
            var prompt = new ChooseAction(P0, actions);
            var chosen = actions[(search ? searcher.Decide(game, prompt) : heuristic.Decide(game.State, prompt)).Index];
            if (chosen is PassPriority) break;
            game.Take(chosen, P0);
            game.ResolveStack();
        }

        Assert.NotEqual(Zone.Hand, game.State.Object(ritual).Zone);
        Assert.NotEqual(Zone.Hand, game.State.Object(nauseam).Zone);
    }

    // Batch 1024: after Infernal Tutor Search cast Dark Ritual for a second Infernal Tutor that had nothing to find, and
    // passed with the mana floating.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Bot_casts_no_ritual_for_a_tutor_with_nothing_to_find(bool copyLeft, bool forNothing)
    {
        var game = Start();
        Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        var ritual = Put(game, Cards.Named("Dark Ritual"), P0, Zone.Hand);
        Put(game, Cards.Named("Infernal Tutor"), P0, Zone.Hand);
        Put(game, Cards.Named("Ad Nauseam"), P0, Zone.Hand);
        if (copyLeft)
            Put(game, Cards.Named("Ad Nauseam"), P0, Zone.Library);
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ritual);

        Assert.Equal(forNothing, MTGEngine.Agents.Heuristics.Restraint.RitualForNothing(game.State, P0, cast));
    }

    // Batch 1024: Dark Petition with spell mastery fetched Polluted Delta, not the Dark Ritual that would have cast Ad Nauseam.
    [Fact]
    public void Bot_petitions_for_the_ritual_that_casts_ad_nauseam()
    {
        var game = Start(new MTGEngine.Agents.Heuristics.HeuristicAgent(0));
        for (var n = 0; n < 5; n++)
            Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Gitaxian Probe"), P0, Zone.Graveyard);
        Put(game, Cards.Named("Gitaxian Probe"), P0, Zone.Graveyard);
        Put(game, Cards.Named("Ad Nauseam"), P0, Zone.Hand);
        var petition = Put(game, Cards.Named("Dark Petition"), P0, Zone.Hand);
        Put(game, Cards.Named("Polluted Delta"), P0, Zone.Library);
        var ritual = Put(game, Cards.Named("Dark Ritual"), P0, Zone.Library);
        Put(game, Cards.Named("Polluted Delta"), P0, Zone.Library);
        // (A card worth more on its own, which it can't cast this turn.)
        Put(game, Cards.Named("Hydroid Krasis"), P0, Zone.Library);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == petition), P0);
        game.ResolveStack();

        Assert.Equal(Zone.Hand, game.State.Object(ritual).Zone);
    }

    // Batch 1024: Preordain's scry put both lands on the bottom with 2 lands in play, 1 in hand and 4-mana spells to cast.
    [Fact]
    public void Bot_scry_keeps_a_land_while_short_of_lands()
    {
        var game = Start();
        Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Island"), P0, Zone.Hand);
        Put(game, Cards.Named("Hydroid Krasis"), P0, Zone.Hand);
        Put(game, Cards.Named("Serra Angel"), P0, Zone.Hand);
        var land = Put(game, Cards.Basic("Island"), P0, Zone.Library);
        var spell = Put(game, Cards.Named("Serra Angel"), P0, Zone.Library);
        var bot = new MTGEngine.Agents.Heuristics.HeuristicAgent(0);
        var prompt = new ChooseTargets(P0, "Scry: cards to put on the bottom", [TargetRef.Of(land), TargetRef.Of(spell)], 0, 2);
        var bottom = bot.Decide(game.State, prompt).Targets ?? [];

        Assert.DoesNotContain(TargetRef.Of(land), bottom);

        // With lands enough (six in play) a land is bottomed, and the spell kept.
        for (var n = 0; n < 4; n++)
            Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        bottom = bot.Decide(game.State, prompt).Targets ?? [];
        Assert.Contains(TargetRef.Of(land), bottom);
        Assert.DoesNotContain(TargetRef.Of(spell), bottom);
    }

    // Batch 1024: with Sneak Attack out, Search's Ponder put Scalding Tarn on top of Emrakul and then shuffled all three away.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bot_ponder_keeps_emrakul_on_top_with_sneak_attack(bool sneak)
    {
        var game = Start(new MTGEngine.Agents.Heuristics.HeuristicAgent(0));
        for (var n = 0; n < 5; n++)
            Put(game, Cards.Named("Volcanic Island"), P0, Zone.Battlefield);
        if (sneak)
            Put(game, Cards.Named("Sneak Attack"), P0, Zone.Battlefield);
        ObjectId OnTop(CardDefinition card)
        {
            var id = Put(game, card, P0, Zone.Hand);
            game.MoveToZone(id, Zone.Library, position: 0);
            return id;
        }
        var emrakul = OnTop(Cards.Named("Emrakul, the Aeons Torn"));
        OnTop(Cards.Basic("Island"));
        OnTop(Cards.Basic("Island"));
        // (Emrakul third from the top.)
        var ponder = Put(game, Cards.Named("Ponder"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ponder), P0);
        game.ResolveStack();

        // Drawn by Ponder itself, with Sneak Attack; without it, a land while short of none is still drawn over an uncastable Emrakul.
        Assert.Equal(sneak ? Zone.Hand : Zone.Library, game.State.Object(emrakul).Zone);
    }

    // Batch 1024: Search held Emrakul with Sneak Attack and an untapped Mountain through its own main phase.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bot_sneaks_emrakul_in_on_its_turn(bool search)
    {
        var game = Start(new MTGEngine.Agents.Heuristics.HeuristicAgent(0));
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var sneak = Put(game, Cards.Named("Sneak Attack"), P0, Zone.Battlefield);
        var emrakul = Put(game, Cards.Named("Emrakul, the Aeons Torn"), P0, Zone.Hand);
        var searcher = new MTGEngine.Agents.Search.SearchAgent(new MTGEngine.Agents.Heuristics.HeuristicAgent(0), new MTGEngine.Agents.Search.SearchOptions(Rollouts: 8, Seed: 1, Parallelism: 1));
        var heuristic = new MTGEngine.Agents.Heuristics.HeuristicAgent(0);
        var actions = game.LegalActions(P0);
        Assert.Contains(actions, x => x is ActivateAbility { Source: var s } && s == sneak);
        var prompt = new ChooseAction(P0, actions);
        var chosen = actions[(search ? searcher.Decide(game, prompt) : heuristic.Decide(game.State, prompt)).Index];

        Assert.True(chosen is ActivateAbility { Source: var source } && source == sneak, $"chose {chosen}");
    }

    // Batch 1024: Search kept Phyrexian Revoker (and Ghor-Clan Wrecker) home with no creature of the opponent's able to block.
    [Theory]
    [InlineData("Phyrexian Revoker")]
    [InlineData("Ghor-Clan Wrecker")]
    public void Bot_attacks_into_no_blockers(string name)
    {
        var game = Start();
        var attacker = Put(game, Cards.Named(name), P0, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        var tapped = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        game.Tap(tapped, P1);
        var bot = new MTGEngine.Agents.Heuristics.HeuristicAgent(0);
        var prompt = new ChooseAttackers(P0, [attacker], [TargetRef.Of(P1)]);

        Assert.Contains(attacker, bot.Decide(game.State, prompt).Objects ?? []);
    }

    // Batch 1024: Search (at 17) kept Phyrexian Revoker home four turns with the opponent at 3, no creatures and its lands tapped.
    [Fact]
    public void Search_attacks_with_revoker_into_an_empty_board()
    {
        var game = Start();
        var revoker = Put(game, Cards.Named("Phyrexian Revoker"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Tangle Wire"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Chalice of the Void"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Sphere of Resistance"), P0, Zone.Battlefield);
        var golem = Put(game, Cards.Named("Lodestone Golem"), P0, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        game.Tap(golem, P0);
        for (var n = 0; n < 7; n++)
            Put(game, Cards.Basic("Swamp"), P1, Zone.Hand);
        game.Emit(new LifeChanged(P1, 3 - game.State.Player(P1).Life, "test"));
        var search = new MTGEngine.Agents.Search.SearchAgent(new MTGEngine.Agents.Heuristics.HeuristicAgent(0), new MTGEngine.Agents.Search.SearchOptions(Rollouts: 8, Seed: 1, Parallelism: 1));
        var prompt = new ChooseAttackers(P0, [revoker], [TargetRef.Of(P1)]);

        Assert.Contains(revoker, search.Decide(game, prompt).Objects ?? []);
    }

    // Batch 1024: Search attacked with two 0/1 Noble Hierarchs beside Qasali Pridemage into an empty board, losing exalted.
    [Fact]
    public void Bot_attacks_alone_for_exalted()
    {
        var game = Start();
        var hierarchs = new[] { Put(game, Cards.Named("Noble Hierarch"), P0, Zone.Battlefield), Put(game, Cards.Named("Noble Hierarch"), P0, Zone.Battlefield) };
        var pridemage = Put(game, Cards.Named("Qasali Pridemage"), P0, Zone.Battlefield);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        var prompt = new ChooseAttackers(P0, [.. hierarchs, pridemage, bears], [TargetRef.Of(P1)]);
        for (var seed = 0; seed < 8; seed++)
        {
            var chosen = new MTGEngine.Agents.Heuristics.HeuristicAgent(seed).Decide(game.State, prompt).Objects ?? [];
            // Pridemage (2/2, exalted itself) alone with three exalted triggers deals 5; with the Bears, 4.
            Assert.Equal([pridemage], chosen);
        }
    }

    // Batch 1024: Search cast Ghor-Clan Wrecker in its second main phase and chose haste for riot.
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Bot_riots_for_haste_only_before_combat(bool precombat, int expected)
    {
        var game = Start();
        if (!precombat)
            game.Emit(new StepBegan(Step.Main2, P0));
        var prompt = new ChooseOne(P0, "Riot", ["Enter with a +1/+1 counter", "Enter with haste"]);

        Assert.Equal(expected, new MTGEngine.Agents.Heuristics.HeuristicAgent(0).Decide(game.State, prompt).Index);
    }

    // Batch 1024: Search attacked Skymarch Bloodletter (2/2 flying) into an untapped 3/3 flier with cards in hand it never cast.
    [Theory]
    [InlineData("Counterspell", false)]
    [InlineData("Giant Growth", true)]
    public void Search_feeds_no_flier_to_a_bigger_flier_without_a_trick(string held, bool attacks)
    {
        var game = Start();
        foreach (var land in new[] { "Island", "Island", "Forest", "Swamp" })
            Put(game, Cards.Basic(land), P0, Zone.Battlefield);
        var bloodletter = Put(game, Cards.Named("Skymarch Bloodletter"), P0, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        Put(game, Cards.Named(held), P0, Zone.Hand);
        Put(game, Cards.Named("Serra Angel"), P1, Zone.Battlefield);

        var plans = MTGEngine.Agents.Search.CombatPlans.Attacks(game.State, P0);
        Assert.Equal(attacks, plans.Any(x => x.Contains(bloodletter)));
    }

    // Batch 1024: Search used Dack Fayden's +1 before its land drop and discarded both lands in hand.
    [Fact]
    public void Search_plays_its_land_before_looting()
    {
        var game = Start();
        var dack = Put(game, Cards.Named("Dack Fayden"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Wasteland"), P0, Zone.Hand);
        Put(game, Cards.Named("Serra Angel"), P0, Zone.Hand);
        var search = new MTGEngine.Agents.Search.SearchAgent(new MTGEngine.Agents.Heuristics.HeuristicAgent(0), new MTGEngine.Agents.Search.SearchOptions(Rollouts: 4, Seed: 1, Parallelism: 1));
        var options = game.LegalActions(P0);
        var loot = options.FindIndex(x => x is ActivateAbility { Source: var s } && s == dack && game.State.Object(dack).Card.Abilities[((ActivateAbility)x).Index] is LoyaltyAbility { Effect: var e } && MTGRulesIR.Lowering.NodeWalker.Nodes(e).OfType<Discard>().Any());
        Assert.True(loot >= 0);

        Assert.DoesNotContain(loot, search.Candidates(game.State, options));
        Assert.Contains(search.Candidates(game.State, options), i => options[i] is PlayLand);
    }

    // Batch 1024: Search didn't block a 3-power attacker at its Jace (3 loyalty) with its untapped creature, and lost Jace.
    [Fact]
    public void Bot_blocks_to_save_its_planeswalker()
    {
        var game = Start();
        var jace = Put(game, Cards.Named("Jace, the Mind Sculptor"), P1, Zone.Battlefield);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        var giant = Put(game, Cards.Named("Hill Giant"), P0, Zone.Battlefield);
        Assert.Equal(3, game.State.Object(jace).CountersOf("loyalty"));
        game.Emit(new AttackersDeclared(P0, [giant], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(giant, TargetRef.Of(jace))));

        Assert.Contains((bears, giant), MTGEngine.Agents.Search.CombatPlans.Sensible(game.State, P1));
    }

    // Batch 1024: Search cast Drown in the Loch in destroy mode at its own mana value 0 token (a Shark, a Goblin Shaman), the
    // opponent's creatures too costly for their graveyard.
    [Fact]
    public void Drown_in_the_loch_destroy_mode_is_dead_with_only_its_own_creature_small_enough()
    {
        var game = Start();
        Put(game, Cards.Named("Serra Angel"), P1, Zone.Battlefield);
        Put(game, Cards.Named("Ornithopter"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Mountain"), P1, Zone.Graveyard);
        var drown = Put(game, Cards.Named("Drown in the Loch"), P0, Zone.Hand);
        var destroy = game.State.Object(drown).Card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<Destroy>().First();

        Assert.True(MTGEngine.Agents.Heuristics.Restraint.DeadMode(game.State, P0, destroy, drown));
    }

    // Batch 1024: Izzet Charm shot a tapped Paradise Druid over countering a tapped-out opponent's Liliana, Dreadhorde General.
    [Theory]
    [InlineData(0, true)]
    [InlineData(2, false)]
    public void Search_tries_only_the_certain_counter_of_a_big_spell(int opponentLands, bool onlyCounter)
    {
        var game = Start();
        Put(game, Cards.Named("Volcanic Island"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Volcanic Island"), P0, Zone.Battlefield);
        var charm = Put(game, Cards.Named("Izzet Charm"), P0, Zone.Hand);
        Put(game, Cards.Named("Paradise Druid"), P1, Zone.Battlefield);
        for (var n = 0; n < opponentLands; n++)
            Put(game, Cards.Basic("Swamp"), P1, Zone.Battlefield);
        var liliana = Put(game, Cards.Named("Liliana, Dreadhorde General"), P1, Zone.Hand);
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new ManaAdded(P1, Color.Black, 6));
        game.Take(new CastSpell(liliana), P1);
        Assert.Equal(Zone.Stack, game.State.Object(liliana).Zone);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(P0, game.State.Priority);

        var modes = game.State.Object(charm).Card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<Mode>().Select(x => x.Effect).ToImmutableList();
        Assert.Equal(3, modes.Count);
        var prompt = new ChooseOne(P0, "Choose a mode", ["counter", "damage", "draw"]) { Modes = modes, ModeSource = charm };
        var hard = MTGEngine.Agents.Search.SearchAgent.HardCounter(game.State, prompt);
        Assert.Equal(onlyCounter ? 0 : null, hard);
    }

    // Batch 1024: at 11 life Search blocked the 1/1 Arcbound Ravager; the other Ravager grew on sacrifices to 7/7 and, with
    // Thought-Knot Seer's 4, killed it.
    [Theory]
    [InlineData(3, true)]
    [InlineData(0, false)]
    public void Bot_blocks_a_big_attacker_when_ravager_sacrifices_would_be_lethal(int otherArtifacts, bool chumps)
    {
        var game = Start();
        game.Emit(new LifeChanged(P1, 11 - game.State.Player(P1).Life, "test"));
        var blocker = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        var big = Put(game, Cards.Named("Arcbound Ravager"), P0, Zone.Battlefield);
        game.Emit(new CountersChanged(big, "+1/+1", 3));
        var small = Put(game, Cards.Named("Arcbound Ravager"), P0, Zone.Battlefield);
        var seer = Put(game, Cards.Named("Thought-Knot Seer"), P0, Zone.Battlefield);
        for (var n = 0; n < otherArtifacts; n++)
            Put(game, Cards.Named("Sphere of Resistance"), P0, Zone.Battlefield);
        game.Emit(new AttackersDeclared(P0, [big, small, seer]));

        var blocks = MTGEngine.Agents.Search.CombatPlans.Sensible(game.State, P1);
        Assert.Equal(chumps, blocks.Any(x => x.Blocker == blocker && x.Attacker != small));
    }
}
