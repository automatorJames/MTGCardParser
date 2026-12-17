using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and fifty-eight: correctness fixes in cards already counted executable. "If that spell is
/// countered this way, exile it instead" replaces the countering's move to the graveyard rather than following it;
/// "any number of" untargeted is chosen, from none to all; a keyword lost takes the ability it stands for; "a permanent's
/// ability countered this way" names that permanent; "loses all abilities until end of turn" ends; "if it would leave the
/// battlefield, exile it instead" on an ability is set up for what the ability returned; and Light-Paws' search wants a
/// new name.
/// </summary>
public sealed class EngineRoundTwoHundredFiftyEightTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the first option; passes priority.</summary>
    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Lands(Game game, string basic, int count, int player = 0)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(basic), player);
    }

    /// <summary>A card in a player's hand, cast and left on the stack.</summary>
    static ObjectId OnTheStack(Game game, CardDefinition card, int player = 0)
    {
        var spell = Put(game, card, player, Zone.Hand);
        var caster = new PlayerId(player);
        game.Take(game.LegalActions(caster).OfType<CastSpell>().First(x => x.Card == spell), caster);
        return spell;
    }

    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = OnTheStack(game, card);
        Settle(game);
        return spell;
    }

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    // ---- "If that spell is countered this way, exile it instead of putting it into its owner's graveyard" ----------

    [Theory]
    [InlineData("Dissipate")]
    [InlineData("Syncopate")]
    [InlineData("Spell Shrivel")]
    [InlineData("No More Lies")]
    public void ACounteredSpellIsExiledInsteadOfGoingToTheGraveyard(string counter)
    {
        // "Counter target spell [unless its controller pays …]. If that spell is countered this way, exile it instead of
        // putting it into its owner's graveyard." The countered spell never reaches the graveyard.
        var game = Started();
        Lands(game, "Island", 4);
        Lands(game, "Plains", 2);
        Lands(game, "Mountain", 1, 1);
        var shock = OnTheStack(game, Cards.Named("Shock"), 1);
        Cast(game, Cards.Named(counter));
        Assert.Contains(game.Log, x => x is Countered);
        Assert.Equal(Zone.Exile, Where(game, shock));
        Assert.DoesNotContain(game.Log, x => x is ZoneMoved { To: Zone.Graveyard } moved && moved.Object == shock);
        Assert.Equal(20, game.P0().Life);
    }

    [Fact]
    public void SyncopatePaidForLeavesTheSpellAlone()
    {
        // "Unless its controller pays {x}": paid, nothing is countered and nothing is exiled.
        var game = Started(second: new EagerAgent());
        Lands(game, "Island", 2);
        Lands(game, "Mountain", 4, 1);
        var shock = OnTheStack(game, Cards.Named("Shock"), 1);
        Cast(game, Cards.Named("Syncopate"));
        Assert.DoesNotContain(game.Log, x => x is Countered);
        Assert.Equal(Zone.Graveyard, Where(game, shock));
        Assert.Equal(18, game.P0().Life);
    }

    [Fact]
    public void DefabricatesCounteringModeExilesAndItsOtherModeIsStillThere()
    {
        // "Choose one — • Counter target artifact or enchantment spell. If that spell is countered this way, exile it
        // instead of putting it into its owner's graveyard. • Exile target artifact or enchantment." The rider had split
        // the first bullet in two, and the second bullet was lost.
        var defabricate = Cards.Named("Defabricate");
        var modal = Assert.IsType<ModalEffect>(Assert.Single(defabricate.Abilities.OfType<SpellAbility>()).Effect);
        Assert.Equal(2, modal.Modes.Count);
        var game = Started();
        Lands(game, "Island", 3);
        Lands(game, "Plains", 3, 1);
        var relic = OnTheStack(game, Cards.Vanilla("Relic", "{1}", 0, 0) with { Types = ["Artifact"], Power = null, Toughness = null, Keywords = ["Flash"] }, 1);
        Cast(game, defabricate);
        Assert.Contains(game.Log, x => x is Countered);
        Assert.Equal(Zone.Exile, Where(game, relic));
    }

    [Theory]
    [InlineData(true, Zone.Exile)]
    [InlineData(false, Zone.Graveyard)]
    public void ThranduilsDecreeExilesAPermanentSpellInsteadOfBurying(bool permanent, Zone where)
    {
        // "Counter target spell. If a permanent spell is countered this way, exile it instead of putting it into its owner's
        // graveyard. You may cast that card without paying its mana cost for as long as it remains exiled." The spell had
        // gone to the graveyard first and been exiled from there.
        var game = Started();
        Lands(game, "Island", 6);
        Lands(game, permanent ? "Forest" : "Mountain", 2, 1);
        var spell = OnTheStack(game, permanent ? Bear() with { Keywords = ["Flash"] } : Cards.Named("Shock"), 1);
        Cast(game, Cards.Named("Thranduil's Decree"));
        Assert.Contains(game.Log, x => x is Countered);
        Assert.Equal(where, Where(game, spell));
        Assert.Equal(!permanent, game.Log.Any(x => x is ZoneMoved { To: Zone.Graveyard } moved && moved.Object == spell));
        Assert.Equal(permanent, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell));
    }

    [Fact]
    public void DelayExilesTheSpellWithThreeTimeCounters()
    {
        // "Counter target spell. If the spell is countered this way, exile it with three time counters on it instead of
        // putting it into its owner's graveyard."
        var game = Started();
        Lands(game, "Island", 2);
        Lands(game, "Forest", 2, 1);
        var bear = OnTheStack(game, Bear() with { Keywords = ["Flash"] }, 1);
        Cast(game, Cards.Named("Delay"));
        Assert.Equal(Zone.Exile, Where(game, bear));
        Assert.Equal(3, (game.State.Object(bear).Counters ?? ImmutableDictionary<string, int>.Empty).GetValueOrDefault("time"));
    }

    // ---- "Any number of" chosen, not taken all ----------------------------------------------------------------------

    /// <summary>Picks the first <paramref name="pick"/> of an untargeted "choose any number"; otherwise as <see cref="EagerAgent"/>.</summary>
    sealed class PickingAgent(int pick) : IDecisionMaker
    {
        readonly EagerAgent _eager = new();

        public List<ChooseTargets> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets { Min: 0 } choose && choose.Prompt.StartsWith("Choose", StringComparison.Ordinal))
            {
                Asked.Add(choose);
                return DecisionResponse.Of(choose.Candidates.Take(pick));
            }
            return _eager.Decide(state, decision);
        }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 2)]
    [InlineData(3, 6)]
    public void BarrelDownSokenzanReturnsTheMountainsChosen(int returned, int damage)
    {
        // "Sweep — Return any number of mountains you control to their owner's hand. Barrel Down Sokenzan deals damage to
        // target creature equal to twice the number of mountains returned this way." All five had always gone back.
        var picking = new PickingAgent(returned);
        var game = Started(picking);
        Lands(game, "Mountain", 5);
        var giant = Put(game, Cards.Vanilla("Giant", "{4}{G}", 7, 7), 1);
        var hand = game.P0().Hand.Count;
        Cast(game, Cards.Named("Barrel Down Sokenzan"));
        var asked = Assert.Single(picking.Asked);
        Assert.Equal(5, asked.Candidates.Count);
        Assert.Equal(returned, game.P0().Hand.Count - hand);
        Assert.Equal(5 - returned, game.State.Battlefield.Count(x => x.Card.Name == "Mountain"));
        Assert.Equal(damage, game.State.Object(giant).Damage);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void DevoutInvocationTapsTheCreaturesChosen(int tapped)
    {
        // "Tap any number of untapped creatures you control. Create a 4/4 white angel creature token with flying for each
        // creature tapped this way."
        var game = Started(new PickingAgent(tapped));
        Lands(game, "Plains", 7);
        for (var i = 0; i < 3; i++)
            Put(game, Bear(), 0);
        Cast(game, Cards.Named("Devout Invocation"));
        Assert.Equal(tapped, game.State.Battlefield.Count(x => x.Card.Name == "Bear" && x.Tapped));
        Assert.Equal(tapped, game.State.Battlefield.Count(x => x.IsToken));
    }

    // ---- A keyword lost takes the ability it stands for ---------------------------------------------------------------

    static Game Combat(IDecisionMaker attacker = null, IDecisionMaker defender = null) =>
        GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)),
            attacker ?? new GreedyAgent(attacks: true), defender ?? new GreedyAgent(attacks: false, blocks: true));

    /// <summary>A 3/3 with flanking printed on it: the keyword line and the trigger it stands for, as a card has them.</summary>
    static CardDefinition FlankingKnight() =>
        Cards.Vanilla("Knight", "{2}{W}", 3, 3) with
        {
            Abilities = KeywordAbilities.Expand([new KeywordLine([new KeywordInstance("Flanking")])], false).ToImmutableList(),
            Keywords = ["Flanking"],
        };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BarbedFoliageTakesFlankingsTriggerWithTheKeyword(bool foliage)
    {
        // "Whenever a creature attacks you, it loses flanking until end of turn." Flanking is the trigger "whenever a
        // creature without flanking blocks this creature, the blocking creature gets -1/-1" (702.25a); without the
        // keyword there's no trigger, so the 0/4 wall stays 0/4 and lives through the knight's 3 damage.
        var game = Combat();
        var knight = Put(game, FlankingKnight(), 0);
        var wall = Put(game, Cards.Vanilla("Wall", "{1}{W}", 0, 4), 1);
        if (foliage)
            Put(game, Cards.Named("Barbed Foliage"), 1);

        game.PlayTurn(P0);

        Assert.Contains(game.Log, x => x is BlockersDeclared { Blocks.Count: > 0 });
        Assert.Equal(foliage ? Zone.Battlefield : Zone.Graveyard, game.State.Object(wall).Zone);
        // "Whenever a creature without flying attacks you, this enchantment deals 1 damage to it."
        Assert.Equal(Zone.Battlefield, game.State.Object(knight).Zone);
    }

    // ---- "If a permanent's ability is countered this way": the permanent ----------------------------------------------

    static readonly ObjectSelector TargetLand = new(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Land", "CardType")]));

    /// <summary>A creature with "{t}: destroy target land."</summary>
    static CardDefinition Miner() =>
        new("Miner", ManaCost.Parse("{1}{R}"), [], ["Creature"], [], 1, 1, null, [new ActivatedAbility([new TapSelf()], new Destroy(TargetLand))], [], [Color.Red]);

    /// <summary>The second player's miner, its ability on the stack aimed at the first player's island.</summary>
    static (ObjectId Miner, ObjectId Island) MinerAtWork(Game game)
    {
        var island = Put(game, Cards.Basic("Island"), 0);
        var miner = Put(game, Miner(), 1);
        game.Take(game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == miner), P1);
        Assert.Contains(game.State.Stack, x => x.Source == miner);
        return (miner, island);
    }

    [Fact]
    public void TeferisResponseDestroysThePermanentWhoseAbilityItCounters()
    {
        // "Counter target spell or ability an opponent controls that targets a land you control. If a permanent's ability
        // is countered this way, destroy that permanent. Draw two cards." "That permanent" had been bound to nothing.
        var game = Started();
        Lands(game, "Plains", 2);
        var (miner, island) = MinerAtWork(game);
        var hand = game.P0().Hand.Count;
        Cast(game, Cards.Named("Teferi's Response"));
        Assert.Equal(Zone.Battlefield, Where(game, island));
        Assert.Equal(Zone.Graveyard, Where(game, miner));
        Assert.Equal(hand + 2, game.P0().Hand.Count);
    }

    [Fact]
    public void TeferisResponseCounteringASpellDestroysNothing()
    {
        // A spell countered is no permanent's ability: the permanents stay.
        var game = Started();
        Lands(game, "Plains", 2);
        var island = Put(game, Cards.Basic("Island"), 0);
        var bystander = Put(game, Miner(), 1);
        Lands(game, "Mountain", 1, 1);
        var crack = new CardDefinition("Crack", ManaCost.Parse("{R}"), [], ["Instant"], [], null, null, null, [new SpellAbility(new Destroy(TargetLand))], [], [Color.Red]);
        var spell = OnTheStack(game, crack, 1);
        Cast(game, Cards.Named("Teferi's Response"));
        Assert.Equal(Zone.Graveyard, Where(game, spell));
        Assert.Equal(Zone.Battlefield, Where(game, island));
        Assert.Equal(Zone.Battlefield, Where(game, bystander));
    }

    [Fact]
    public void TishanasTidebinderTakesTheAbilitiesOfThePermanentWhoseAbilityItCounters()
    {
        // "When this creature enters, counter up to one target activated or triggered ability. If an ability of an artifact,
        // creature, or planeswalker is countered this way, that permanent loses all abilities for as long as this creature
        // remains on the battlefield."
        var game = Started();
        Lands(game, "Island", 3);
        var (miner, island) = MinerAtWork(game);
        var tidebinder = Cast(game, Cards.Named("Tishana's Tidebinder"));
        Assert.Equal(Zone.Battlefield, Where(game, island));
        Assert.Empty(Characteristics.AbilitiesOf(game.State, game.State.Object(miner)));
        game.MoveToZone(tidebinder, Zone.Graveyard);
        Assert.NotEmpty(Characteristics.AbilitiesOf(game.State, game.State.Object(miner)));
    }

    [Theory]
    [InlineData("Humble")]
    [InlineData("Turn to Frog")]
    public void LosingAllAbilitiesUntilEndOfTurnEndsWithTheTurn(string spell)
    {
        // "Until end of turn, target creature loses all abilities and has base power and toughness 0/1." The loss had been
        // held for good.
        var game = Started();
        Lands(game, "Island", 2);
        Lands(game, "Plains", 2);
        var miner = Put(game, Miner(), 1);
        Cast(game, Cards.Named(spell));
        Assert.Empty(Characteristics.AbilitiesOf(game.State, game.State.Object(miner)));
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Assert.NotEmpty(Characteristics.AbilitiesOf(game.State, game.State.Object(miner)));
        Assert.Equal(1, Characteristics.Of(game.State, game.State.Object(miner)).Power);
    }

    // ---- Light-Paws: "with a different name than each aura you control" ------------------------------------------------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LightPawsFindsOnlyAnAuraWithANewName(bool another)
    {
        // "Whenever an aura you control enters, if you cast it, you may search your library for an aura card with mana value
        // less than or equal to that aura and with a different name than each aura you control, put that card onto the
        // battlefield attached to Light-Paws, then shuffle." A second Holy Strength isn't one.
        var game = Started();
        var lightPaws = Put(game, Cards.Named("Light-Paws, Emperor's Voice"), 0);
        Lands(game, "Plains", 1);
        var copy = Put(game, Cards.Named("Holy Strength"), 0, Zone.Library);
        var ward = another ? Put(game, Cards.Named("Black Ward"), 0, Zone.Library) : (ObjectId?)null;
        Cast(game, Cards.Named("Holy Strength"));
        Assert.Equal(Zone.Library, Where(game, copy));
        if (ward is { } found)
        {
            Assert.Equal(Zone.Battlefield, Where(game, found));
            Assert.Equal(lightPaws, game.State.Object(found).AttachedTo);
        }
    }

    // ---- "If it would leave the battlefield, exile it instead": a replacement the ability sets up ----------------------

    [Fact]
    public void WhipOfErebosExilesTheCreatureItReturnedWhenItWouldLeave()
    {
        // "{2}{b}{b}, {t}: Return target creature card from your graveyard to the battlefield. It gains haste. Exile it at
        // the beginning of the next end step. If it would leave the battlefield, exile it instead of putting it anywhere
        // else." The last sentence had been a rule of the whip about no object at all.
        var game = Started();
        var whip = Put(game, Cards.Named("Whip of Erebos"), 0);
        Lands(game, "Swamp", 4);
        var bear = Put(game, Bear(), 0, Zone.Graveyard);
        var other = Put(game, Bear("Other Bear"), 0);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == whip), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, bear));
        game.Destroy(bear);
        Assert.Equal(Zone.Exile, Where(game, bear));
        // Only that creature: another one dies as usual.
        game.Destroy(other);
        Assert.Equal(Zone.Graveyard, Where(game, other));
    }

    [Fact]
    public void NineRingedBoExilesTheSpiritItKills()
    {
        // "{t}: This artifact deals 1 damage to target spirit creature. If that creature would die this turn, exile it instead."
        var game = Started();
        var bo = Put(game, Cards.Named("Nine-Ringed Bo"), 0);
        var spirit = Put(game, Cards.Vanilla("Spirit", "{W}", 1, 1, "Spirit"), 1);
        var bystander = Put(game, Bear(), 1);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == bo), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, Where(game, spirit));
        game.Destroy(bystander);
        Assert.Equal(Zone.Graveyard, Where(game, bystander));
    }

    [Fact]
    public void DreamsOfTheDeadExilesTheCreatureItReturnedWhenItWouldLeave()
    {
        // "{1}{u}: Return target white or black creature card from your graveyard to the battlefield. That creature gains
        // 'cumulative upkeep {2}.' If the creature would leave the battlefield, exile it instead of putting it anywhere else."
        var game = Started();
        var dreams = Put(game, Cards.Named("Dreams of the Dead"), 0);
        Lands(game, "Island", 2);
        var zombie = Put(game, Cards.Vanilla("Zombie", "{1}{B}", 2, 2), 0, Zone.Graveyard);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == dreams), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, zombie));
        game.MoveToZone(zombie, Zone.Hand);
        Assert.Equal(Zone.Exile, Where(game, zombie));
        // The enchantment itself leaves as usual.
        game.Destroy(dreams);
        Assert.Equal(Zone.Graveyard, Where(game, dreams));
    }
}
