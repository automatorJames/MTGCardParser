namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and seventy-six, from Sonnet subagent playtests.
/// </summary>
public sealed class EngineRoundNineHundredSeventySixTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    [Fact]
    public void A_second_return_of_the_same_card_is_pointless()
    {
        // Search sacrificed two Foods to return one Cauldron Familiar.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var familiar = Put(game, Cards.Named("Cauldron Familiar"), P0, Zone.Graveyard);
        game.CreateToken(new TokenSpec(Predefined: "Food"), P0);
        game.CreateToken(new TokenSpec(Predefined: "Food"), P0);
        ActivateAbility Return() => game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == familiar);
        var first = Return();
        Assert.False(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, first));
        game.Take(first, P0);
        Assert.True(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, Return()));
    }

    [Fact]
    public void Crew_is_offered_beside_the_vehicles_other_ability()
    {
        // Voyager Glidecar offered only "tap three other untapped creatures", never crew 1.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var car = Put(game, Cards.Named("Voyager Glidecar"), P0);
        Put(game, Cards.Named("Grizzly Bears"), P0);
        var texts = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == car).Select(x => x.Text).ToList();
        Assert.Contains(texts, x => x.Contains("Crew", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Mockingbird_asks_what_to_copy()
    {
        // Answered yes to "enter as a copy" with X 3, never asked which creature: a 1/1 flier.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Copier(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Island"), P0);
        Put(game, Cards.Named("Grizzly Bears"), P1);
        var bird = Put(game, Cards.Named("Mockingbird"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bird), P0);
        game.ResolveStack();
        var copy = Characteristics.Of(game.State, Assert.Single(game.State.Battlefield, x => x.Controller == P0 && !x.Card.IsLand));
        Assert.Equal(2, copy.Power);
    }

    sealed class Copier : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    sealed class Fighter : IDecisionMaker
    {
        public ImmutableList<ObjectId> Attack = [];
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates.Where(Attack.Contains)),
            ChooseBlockers blockers => new DecisionResponse(Blocks: blockers.LegalBlocks.Take(1).ToImmutableList()),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void First_strike_damage_has_a_step_of_its_own(bool firstStrike)
    {
        // Kokusho, dying to Glissa Sunslayer's first strike, drained only after the rest of the attackers' damage was dealt.
        var attacker = new Fighter();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Swamp"), 30)), attacker, new Fighter(), 0);
        var striker = Put(game, firstStrike ? Cards.Named("Glissa Sunslayer") : Cards.Vanilla("Deathless", "{3}", 3, 3), P0);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0);
        Put(game, Cards.Named("Kokusho, the Evening Star"), P1);
        attacker.Attack = [striker, bears];
        game.Run(maxTurns: 1);
        var events = game.Log.ToList();
        var steps = events.OfType<StepBegan>().Count(x => x.Step == Step.CombatDamage);
        Assert.Equal(firstStrike ? 2 : 1, steps);
        if (firstStrike)
        {
            var drained = events.FindIndex(x => x is LifeChanged { Player.Value: 0, Delta: -5 });
            var bearsHit = events.FindIndex(x => x is DamageDealt { Source: var s } && s == bears);
            Assert.True(drained >= 0 && bearsHit > drained);
        }
    }

    [Fact]
    public void A_revealed_face_down_instant_isnt_a_creature_card()
    {
        // Hauntwoods Shrieker turned a manifested Go for the Throat face up.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Copier(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Forest"), P0);
        var shrieker = Put(game, Cards.Named("Hauntwoods Shrieker"), P0);
        var instant = Put(game, Cards.Named("Go for the Throat"), P0, Zone.Library);
        game.Emit(new TurnedFace(instant, true));
        game.MoveToZone(instant, Zone.Battlefield, P0);
        Assert.True(game.State.Object(instant).FaceDown);
        Assert.True(Characteristics.Of(game.State, game.State.Object(instant)).IsCreature);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == shrieker), P0);
        game.ResolveStack();
        Assert.True(game.State.Object(instant).FaceDown);
    }

    [Fact]
    public void Calix_copies_one_enchantment()
    {
        // All three nonlegendary enchantments were copied.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Copier(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Named("Calix, Guided by Fate"), P0);
        Put(game, Cards.Named("Glorious Anthem"), P0);
        Put(game, Cards.Named("Crusade"), P0);
        var before = game.State.Battlefield.Count(x => x.IsToken);
        var calix = game.State.Battlefield.First(x => x.Card.Name == "Calix, Guided by Fate");
        var trigger = calix.Card.Abilities.OfType<TriggeredAbility>().First(x => MTGRulesIR.Lowering.NodeWalker.Nodes(x).OfType<TokenCopy>().Any());
        Interpreter.Execute(trigger.Effect, new EffectContext(game, P0, calix.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Assert.True(before + 1 == game.State.Battlefield.Count(x => x.IsToken), string.Join(" | ", game.Log.TakeLast(12)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_sacrifice_mode_with_nothing_to_sacrifice_is_dead(bool enchantment)
    {
        // Search's Dromoka's Command made the opponent sacrifice an enchantment they didn't have.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        if (enchantment)
            Put(game, Cards.Named("Ossification"), P1);
        var mode = Cards.Rules("Dromoka's Command").Lines.SelectMany(x => x.Abilities).OfType<Mode>().Select(x => x.Effect).OfType<Sacrifice>().First();
        Assert.Equal(!enchantment, MTGEngine.Agents.Heuristics.Restraint.DeadMode(game.State, P0, mode, null));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(6, false)]
    public void A_fight_mode_no_creature_can_win_is_dead(int power, bool dead)
    {
        // Search fought its 2/2 Pridemage into a 6/6 Doom Whisperer.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        Put(game, Cards.Vanilla("Mine", "{2}", power, 2), P0);
        Put(game, Cards.Vanilla("Theirs", "{6}", 6, 6), P1);
        var mode = Cards.Rules("Dromoka's Command").Lines.SelectMany(x => x.Abilities).OfType<Mode>().Select(x => x.Effect).OfType<Fight>().First();
        Assert.Equal(dead, MTGEngine.Agents.Heuristics.Restraint.DeadMode(game.State, P0, mode, null));
    }
}
