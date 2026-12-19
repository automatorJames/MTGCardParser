
namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandThreeTests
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

    // Batch 1001 (unfiled): Search cast Stonecloaker over and over with no other creature, so "return a creature you control to
    // its owner's hand" returned Stonecloaker itself each time.
    [Theory]
    [InlineData("Stonecloaker", false, true)]
    [InlineData("Stonecloaker", true, false)]
    [InlineData("Whitemane Lion", false, true)]
    [InlineData("Whitemane Lion", true, false)]
    public void The_bot_doesnt_cast_a_creature_that_only_returns_itself(string name, bool other, bool restrained)
    {
        var game = Start();
        if (other)
            Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Battlefield);
        var spell = Put(game, Cards.Named(name), P0, Zone.Hand);
        // Negative case: with a creature of its own to save or replay, the return does something.
        Assert.Equal(restrained, MTGEngine.Agents.Heuristics.Restraint.ReturnsOnlyItself(game.State, P0, new CastSpell(spell)));
    }

    // Batch 1002: Search passed the mana window for Summoner's Pact's upkeep {2}{G}{G} (two Forests and Llanowar Elves paid
    // three; Heritage Druid's "tap three untapped Elves" was offered for the rest) and lost the game.
    [Theory]
    [InlineData("{2}{G}{G}", true)]
    [InlineData("{G}{G}", false)]
    public void The_bot_activates_mana_abilities_to_finish_a_payment(string cost, bool druidTapped)
    {
        var game = Start(new MTGEngine.Agents.Heuristics.HeuristicAgent(1, restrain: true));
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Llanowar Elves"), P0, Zone.Battlefield);
        var druid = Put(game, Cards.Named("Heritage Druid"), P0, Zone.Battlefield);
        // (Two elves besides Llanowar Elves, a mana source of its own: payment doesn't crew the Druid with it, since round
        // 1007, so the window's activation is what pays.)
        Put(game, Cards.Named("Elvish Visionary"), P0, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        game.ManaAbilitiesToPay(P0, ManaCost.Parse(cost));
        Assert.True(ManaPayment.CanPay(game.State, P0, ManaCost.Parse(cost)));
        // Negative case: payable already, no window and nothing tapped for it.
        Assert.Equal(druidTapped, game.State.Object(druid).Tapped);
    }

    // Batch 1002: Search cleaved Parasitic Grasp onto its own Fearsome Werewolf for 3 life at 19 life, the opponent having no
    // creature: the search's candidates never asked whether a spell's harm had a target worth it.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void The_search_bot_doesnt_aim_a_cleaved_harm_at_its_own_creature(bool theirs, bool candidate)
    {
        var game = Start();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        Put(game, Cards.Vanilla("Wolf", "{1}{G}", 2, 2, "Wolf"), P0, Zone.Battlefield);
        if (theirs)
            Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P1, Zone.Battlefield);
        var grasp = Put(game, Cards.Named("Parasitic Grasp"), P0, Zone.Hand);
        var search = new MTGEngine.Agents.Search.SearchAgent(new PassiveAgent(), new MTGEngine.Agents.Search.SearchOptions(Rollouts: 8, Seed: 1));
        var options = game.LegalActions(P0);
        Assert.Contains(options, x => x is CastSpell { Alternative: Game.CleaveCast } c && c.Card == grasp);
        var kept = search.Candidates(game.State, options).Select(i => options[i]);
        // Negative case: with a creature of the opponent's to hit, the cleaved cast stays a candidate.
        Assert.Equal(candidate, kept.Any(x => x is CastSpell { Alternative: Game.CleaveCast } c && c.Card == grasp));
    }

    // Batch 1002: Sundering Titan's "choose a land of each basic land type, then destroy those lands" destroyed all four
    // Forests and every Island and Mountain.
    [Fact]
    public void Sundering_Titan_destroys_one_land_of_each_basic_type()
    {
        var game = Start();
        var titan = Put(game, Cards.Named("Sundering Titan"), P0, Zone.Battlefield);
        var lands = new[] { Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield), Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield),
            Put(game, Cards.Basic("Mountain"), P1, Zone.Battlefield), Put(game, Cards.Basic("Mountain"), P1, Zone.Battlefield) };
        Interpreter.Execute(Cards.Named("Sundering Titan").Abilities.OfType<TriggeredAbility>().First().Effect,
            new EffectContext(game, P0, titan, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        // Negative case: the second Forest and the second Mountain stay.
        Assert.Equal(2, lands.Count(x => game.State.Object(x)?.Zone == Zone.Battlefield));
        Assert.Single(lands.Take(2), x => game.State.Object(x)?.Zone == Zone.Battlefield);
    }

    // Batch 1002: Search aimed Prismari Command's "target player creates a Treasure token" at its opponent.
    [Theory]
    [InlineData("CreateTokens", 0)]
    [InlineData("DealDamage", 1)]
    public void The_bot_gives_its_own_treasure_and_aims_damage_away(string kind, int player)
    {
        var game = Start();
        var command = Put(game, Cards.Named("Prismari Command"), P0, Zone.Hand);
        var effect = MTGRulesIR.Lowering.NodeWalker.Nodes(Cards.Named("Prismari Command").Abilities[0]).OfType<Effect>().First(x => x.GetType().Name == kind);
        IrNode slot = MTGRulesIR.Lowering.NodeWalker.Nodes(effect).First(x => x is PlayerSelector { Kind: PlayerKind.TargetPlayer } or ObjectSelector { Quantifier: Quantifier.Target });
        var decision = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(P0), TargetRef.Of(P1)], 1, 1, command, slot);
        var picked = new MTGEngine.Agents.Heuristics.HeuristicAgent(1).Decide(game.State, decision).Targets.Single();
        // Negative case: the damage still goes to the opponent.
        Assert.Equal(new PlayerId(player), picked.Player);
    }

    // Batch 1002: with Forest, Forest, Mountain and an untapped Servant of the Conduit ("{t}, pay {e}: add one mana of any
    // color"), Bristling Hydra wasn't offered until the Servant was tapped by hand.
    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void A_pay_energy_mana_source_counts_toward_casting(int energy, bool castable)
    {
        var game = Start();
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var servant = Put(game, Cards.Named("Servant of the Conduit"), P0, Zone.Battlefield);
        game.Emit(new EnergyChanged(P0, energy - game.State.Player(P0).Energy));
        game.Emit(new SummoningSicknessCleared(P0));
        var hydra = Put(game, Cards.Named("Bristling Hydra"), P0, Zone.Hand);
        // Negative case: without the energy, the Servant makes nothing.
        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == hydra));
        if (!castable)
            return;
        game.Take(new CastSpell(hydra), P0);
        Assert.Equal(Zone.Stack, game.State.Object(hydra).Zone);
        Assert.True(game.State.Object(servant).Tapped);
        Assert.Equal(0, game.State.Player(P0).Energy);
    }

    // Found with the Parasitic Grasp fix: Restraint.Wasted skipped the IR's modal nodes but not the engine's ModalEffect, so a
    // modal spell was judged by one mode alone (Boros Charm's "4 damage to target player or planeswalker", no planeswalker).
    [Theory]
    [InlineData("Boros Charm", false)]
    [InlineData("Parasitic Grasp", true)]
    public void A_modal_spell_isnt_judged_wasted_by_one_mode(string name, bool wasted)
    {
        var game = Start();
        var spell = Put(game, Cards.Named(name), P0, Zone.Hand);
        // Negative case: a lone harm with no creature on the table is still wasted.
        Assert.Equal(wasted, MTGEngine.Agents.Heuristics.Restraint.SpellWasted(game.State, P0, new CastSpell(spell)));
    }
}
