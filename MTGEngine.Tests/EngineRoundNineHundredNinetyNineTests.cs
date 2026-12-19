
namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredNinetyNineTests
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

    // Sweep backlog (r931): "can't be blocked except by three or more creatures" (Phyrexian Colossus) offered a lone blocker,
    // which was then dropped; the bots' blocks knew only menace.
    [Theory]
    [InlineData("Phyrexian Colossus", 3)]
    [InlineData("Boggart Brute", 2)]
    [InlineData("Grizzly Bears", 1)]
    public void The_fewest_blockers_an_attacker_needs(string name, int least)
    {
        var game = Start();
        var attacker = Put(game, Cards.Named(name), P1, Zone.Battlefield);
        // Negative case: a plain creature needs one.
        Assert.Equal(least, Game.FewestBlockers(game.State, game.State.Object(attacker)));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(3, true)]
    public void The_bots_block_a_colossus_only_with_three(int bears, bool blocks)
    {
        var game = Start();
        var colossus = Put(game, Cards.Named("Phyrexian Colossus"), P1, Zone.Battlefield);
        // (A lethal attack, which a sensible player chump-blocks if it can.)
        game.Emit(new LifeChanged(P0, 5 - game.State.Player(P0).Life, "test", null));
        for (var i = 0; i < bears; i++)
            Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        game.Emit(new AttackersDeclared(P1, [colossus], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(colossus, TargetRef.Of(P0))));
        var chosen = MTGEngine.Agents.Search.CombatPlans.Sensible(game.State, P0);
        // Negative case: three bears may block it.
        Assert.Equal(blocks, chosen.Count(x => x.Attacker == colossus) >= 3);
        Assert.DoesNotContain(chosen, x => x.Attacker == colossus && chosen.Count(y => y.Attacker == colossus) < 3);
    }

    // Batch 998: Valakut Awakening put one card on the bottom and drew one, not two ("draw that many cards plus one").
    [Theory]
    [InlineData(1, 2)]
    [InlineData(0, 1)]
    public void Valakut_Awakening_draws_one_more_than_it_bottomed(int bottomed, int draws)
    {
        static DecisionResponse Answer(int n, Decision d) => d switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(n)),
            ChooseNumber number => new DecisionResponse(Number: n),
            _ => null,
        };
        var game = Start(new ScriptedAgent().Then((_, d) => Answer(bottomed, d)));
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Library);
        Put(game, Cards.Basic("Island"), P0, Zone.Hand);
        var awakening = Put(game, Cards.Named("Valakut Awakening // Valakut Stoneforge"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 3));
        game.Take(new CastSpell(awakening), P0);
        var hand = game.State.Player(P0).Hand.Count;
        game.ResolveStack();
        // Negative case: bottoming nothing draws one.
        Assert.Equal(hand - bottomed + draws, game.State.Player(P0).Hand.Count);
    }

    // Sweep backlog (r970/975): a token's quoted "this token can't block" read as a spell's (Satyr's Cunning and 6 more) stayed a
    // spell ability on the token, which blocked; with a keyword too (Charge of the Mites) neither was given.
    [Theory]
    [InlineData("Satyr's Cunning", false)]
    [InlineData("Charge of the Mites", true)]
    public void A_spells_token_that_cant_block_doesnt(string name, bool toxic)
    {
        var spec = Cards.Named(name).Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<TokenSpec>().First();
        var game = Start();
        var token = game.CreateToken(spec, P0);
        var traits = Characteristics.Of(game.State, game.State.Object(token));
        Assert.True(traits.Cant("Block"));
        Assert.Equal(toxic, traits.HasKeyword("Toxic"));
        Assert.DoesNotContain(traits.Abilities, x => x is SpellAbility);
        // Negative case: a plain creature can block.
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        Assert.False(Characteristics.Of(game.State, game.State.Object(bears)).Cant("Block"));
    }

    // Batch 998: Shaman of Forgotten Ways' "add two mana in any combination of colors" paid as one, so it and two Forests
    // couldn't cast Sylvan Advocate after Deathmist Raptor.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shaman_of_Forgotten_Ways_pays_two(bool shaman)
    {
        var game = Start();
        var source = Put(game, shaman ? Cards.Named("Shaman of Forgotten Ways") : Cards.Basic("Forest"), P0, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        // Negative case: one Forest can't pay for the Bears.
        Assert.Equal(shaman, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == bears));
        if (shaman)
        {
            game.Take(new CastSpell(bears), P0);
            Assert.Equal(Zone.Stack, game.State.Object(bears).Zone);
        }
    }

    // Batch 998: Search cast Sudden Spoiling twice in its opponent's end step, where "until end of turn" ends unused.
    [Theory]
    [InlineData(Step.End, true)]
    [InlineData(Step.DeclareAttackers, false)]
    public void An_until_end_of_turn_instant_in_the_end_step_is_wasted(Step step, bool wasted)
    {
        var game = Start();
        game.Emit(new StepBegan(step, P0));
        var spoiling = Put(game, Cards.Named("Sudden Spoiling"), P1, Zone.Hand);
        Assert.Equal(wasted, MTGEngine.Agents.Heuristics.Restraint.ExpiresUnused(game.State, P1, new CastSpell(spoiling)));
        // Negative case: a spell that kills isn't, even then.
        var bolt = Put(game, Cards.Named("Lightning Bolt"), P1, Zone.Hand);
        Assert.False(MTGEngine.Agents.Heuristics.Restraint.ExpiresUnused(game.State, P1, new CastSpell(bolt)));
    }

    // Batch 998: Declaration in Stone exiled Search's Korlash and gave its caster the Clue; "that player investigates".
    [Fact]
    public void Declaration_in_Stones_clue_goes_to_the_exiled_creatures_controller()
    {
        var game = Start();
        var bears = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        var declaration = Put(game, Cards.Named("Declaration in Stone"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 2));
        game.Take(new CastSpell(declaration), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Exile, game.State.Object(bears).Zone);
        Assert.Contains(game.State.Battlefield, x => x.Card.IsToken && x.Controller == P1 && x.Card.Subtypes.Contains("Clue"));
        // Negative case: the caster gets none.
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.IsToken && x.Controller == P0);
    }

    // Batch 998: Bring to Light was paid with three colors from five lands that made all five, so its converge search
    // found only mana value 3 or less.
    [Fact]
    public void A_converge_spell_is_paid_with_as_many_colors_as_the_lands_make()
    {
        var game = Start();
        foreach (var land in new[] { "Tundra", "Badlands", "Taiga" })
            Put(game, Cards.Named(land), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        var bring = Put(game, Cards.Named("Bring to Light"), P0, Zone.Hand);
        var plan = ManaPayment.Plan(game.State, P0, game.State.Object(bring).Card.ManaCost, purpose: new ManaPayment.Purpose(Spell: game.State.Object(bring)));
        Assert.NotNull(plan);
        Assert.Equal(5, plan.Select(x => x.Color).Where(c => c is not null).Distinct().Count());
    }
}
