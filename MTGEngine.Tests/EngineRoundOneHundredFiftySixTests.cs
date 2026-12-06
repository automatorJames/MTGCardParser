using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and fifty-six: single literal lines written by hand — conditions on a trigger (the second
/// land, a full party, a completed dungeon, two Auras, the second spell), four spells, and static rules for equip,
/// untapping and counters, coin flips, who can attack, unspent mana, damage dealt as though its source had wither or
/// infect, and transforming. Found on the way: an equip ability that names what it equips took any creature.
/// </summary>
public sealed class EngineRoundOneHundredFiftySixTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes or no, a number and a choice as told; passes priority.</summary>
    sealed class EagerAgent(bool yes = true, int pick = 0, int? number = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: Math.Clamp(number ?? asked.Max, asked.Min, asked.Max)),
                ChooseOne one => new DecisionResponse(Math.Min(pick, one.Options.Count - 1)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, ObjectId? attachTo = null, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner, attachTo: attachTo);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    /// <summary>A game in the first player's first main phase; the first player says yes, the second no.</summary>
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

    /// <summary>Four mana of every color.</summary>
    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    /// <summary>Exactly this mana: the colored symbols as written, the generic part colorless.</summary>
    static void Mana(Game game, string symbols, int player = 0)
    {
        var cost = ManaCost.Parse(symbols);
        foreach (var (color, amount) in cost.Colored)
            game.Emit(new ManaAdded(new PlayerId(player), color, amount));
        if (cost.Generic + cost.Colorless > 0)
            game.Emit(new ManaAdded(new PlayerId(player), null, cost.Generic + cost.Colorless));
    }

    static ObjectId[] Lands(Game game, string name, int count, int player = 0) =>
        Enumerable.Range(0, count).Select(_ => Put(game, Cards.Basic(name), player)).ToArray();

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = CastOnly(game, card);
        Settle(game);
        return spell;
    }

    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    static bool CanCast(Game game, ObjectId card, PlayerId? player = null) => game.LegalActions(player ?? P0).OfType<CastSpell>().Any(x => x.Card == card);

    static bool CanActivate(Game game, ObjectId source, PlayerId? player = null) => game.LegalActions(player ?? P0).OfType<ActivateAbility>().Any(x => x.Source == source);

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{3}{W}", 4, 4);

    static CardDefinition Bear(string name = "Bear", params string[] subtypes) => Cards.Vanilla(name, "{1}{G}", 2, 2, subtypes);

    static CardDefinition Courser => Cards.Vanilla("Courser", "{2}{G}", 3, 3);

    static int Pool(Game game) => game.State.Player(P0).Pool.Total;

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static void NextTurn(Game game, PlayerId player)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new StepBegan(Step.Main1, player));
    }
    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static int Counters(Game game, ObjectId id, string kind = "+1/+1") => game.State.Object(id).CountersOf(kind);

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static void Play(Game game, ObjectId land)
    {
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == land), P0);
        Settle(game);
    }

    static void BeginCombat(Game game)
    {
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
    }

    [Fact]
    public void FastbondBurnsForEachLandAfterTheFirst()
    {
        // "Whenever you play a land, if it wasn't the first land you played this turn, this enchantment deals 1 damage to you."
        var game = Started();
        Put(game, Cards.Named("Fastbond"), 0);
        var lands = new[] { Put(game, Cards.Basic("Forest"), 0, Zone.Hand), Put(game, Cards.Basic("Forest"), 0, Zone.Hand), Put(game, Cards.Basic("Forest"), 0, Zone.Hand) };

        Play(game, lands[0]);
        Assert.Equal(20, Life(game, P0));
        Play(game, lands[1]);
        Assert.Equal(19, Life(game, P0));
        Play(game, lands[2]);
        Assert.Equal(18, Life(game, P0));
    }

    [Fact]
    public void ArchpriestOfIonaBlessesWithAFullParty()
    {
        // "At the beginning of combat on your turn, if you have a full party, target creature gets +1/+1 and gains flying until end of turn."
        var game = Started();
        Put(game, Cards.Named("Archpriest of Iona"), 0);
        Put(game, Bear("Rogue", "Rogue"), 0);
        Put(game, Bear("Warrior", "Warrior"), 0);
        var ox = Put(game, Ox, 1);

        BeginCombat(game);
        Assert.Equal(4, Traits(game, ox).Power);

        Put(game, Bear("Wizard", "Wizard"), 0);
        BeginCombat(game);
        Assert.Equal(5, Traits(game, ox).Power);
        Assert.True(Traits(game, ox).HasKeyword("Flying"));
    }

    [Fact]
    public void EccentricApprenticeMakesABirdOnceADungeonIsDone()
    {
        // "At the beginning of combat on your turn, if you've completed a dungeon, up to one target creature becomes a Bird with base power and toughness 1/1 and flying until end of turn."
        var game = Started();
        Put(game, Cards.Named("Eccentric Apprentice"), 0);
        Settle(game);
        var ox = Put(game, Ox, 1);

        BeginCombat(game);
        Assert.Equal(4, Traits(game, ox).Power);

        game.Emit(new DungeonCompleted(P0));
        BeginCombat(game);
        var traits = Traits(game, ox);
        Assert.Equal((1, 1), (traits.Power, traits.Toughness));
        Assert.Contains("Bird", traits.Subtypes);
        Assert.True(traits.HasKeyword("Flying"));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void KitsuneMysticFlipsUnderTwoAuras(int auras, bool flipped)
    {
        // "At the beginning of the end step, if this creature is enchanted by two or more Auras, flip it."
        var game = Started();
        var mystic = Put(game, Cards.Named("Kitsune Mystic // Autumn-Tail, Kitsune Sage"), 0);
        for (var i = 0; i < auras; i++)
            Put(game, Cards.Named("Blossombind"), 0, attachTo: mystic);
        Settle(game);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(flipped, game.State.Object(mystic).Transformed);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    public void CodespellClericRewardsBeingTheSecondSpell(int before, int counters)
    {
        // "When this creature enters, if it was the second spell you cast this turn, put a +1/+1 counter on target creature."
        var game = Started();
        Flush(game);
        for (var i = 0; i < before; i++)
            Cast(game, Cub);

        Cast(game, Cards.Named("Codespell Cleric"));

        Assert.Equal(counters, game.BattlefieldOf(0).Sum(x => x.CountersOf("+1/+1")));
    }

    [Fact]
    public void FrontlineMedicCountersASpellWithX()
    {
        // "Sacrifice this creature: Counter target spell with {X} in its mana cost unless its controller pays {3}."
        var game = Started();
        var medic = Put(game, Cards.Named("Frontline Medic"), 1);
        Mana(game, "{G}");
        var cub = CastOnly(game, Cub);
        Assert.False(CanActivate(game, medic, P1));
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, cub));

        // Breakthrough for all the mana there is: nothing is left to pay {3} with.
        Mana(game, "{2}{U}");
        var hand = Hand(game, P0);
        var breakthrough = CastOnly(game, Cards.Named("Breakthrough"));
        game.Take(game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == medic), P1);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, medic));
        Assert.Equal(Zone.Graveyard, Where(game, breakthrough));
        Assert.Equal(hand, Hand(game, P0));
    }

    [Fact]
    public void SecondGuessCountersTheTurnsSecondSpell()
    {
        // "Counter target spell that's the second spell cast this turn" — whoever cast the first.
        var game = Started();
        var guess = Put(game, Cards.Named("Second Guess"), 0, Zone.Hand);
        var theirs = Put(game, Cards.Named("Harness Infinity"), 1, Zone.Hand);
        Flush(game);
        Flush(game, 1);

        // The first spell is mine; the opponent's first is the turn's second.
        var first = CastOnly(game, Cub);
        Assert.False(CanCast(game, guess));
        Settle(game);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == theirs), P1);
        Assert.True(CanCast(game, guess));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == guess), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, first));
        // Countered, it is in the graveyard; resolved, it would have exiled itself.
        Assert.Equal(Zone.Graveyard, Where(game, theirs));

        // The fourth spell is safe.
        var again = Put(game, Cards.Named("Second Guess"), 0, Zone.Hand);
        var fourth = Put(game, Cards.Named("Harness Infinity"), 1, Zone.Hand);
        Flush(game, 1);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == fourth), P1);
        Assert.False(CanCast(game, again));
    }

    [Theory]
    [InlineData(-4, 16, 20)]
    [InlineData(-10, 20, 10)]
    public void PsychicTransferExchangesLifeTotalsWithinFive(int change, int mine, int theirs)
    {
        // "If the difference between your life total and target player's life total is 5 or less, exchange life totals with that player."
        var game = Started();
        game.Emit(new LifeChanged(P1, change, "test"));
        Flush(game);

        Cast(game, Cards.Named("Psychic Transfer"));

        Assert.Equal((mine, theirs), (Life(game, P0), Life(game, P1)));
    }

    [Theory]
    [InlineData("Krark's Thumb", 1)]
    [InlineData("Steelclaw Lance", 0)]
    public void SplittingThePowerstoneDrawsForALegendaryArtifact(string artifact, int drawn)
    {
        // "As an additional cost to cast this spell, sacrifice an artifact. Create two tapped Powerstone tokens. If the sacrificed artifact was legendary, draw a card."
        var game = Started();
        var given = Put(game, Cards.Named(artifact), 0);
        Flush(game);
        var hand = Hand(game, P0);

        Cast(game, Cards.Named("Splitting the Powerstone"));

        Assert.Equal(Zone.Graveyard, Where(game, given));
        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.IsToken && x.Tapped));
        Assert.Equal(hand + drawn, Hand(game, P0));
    }

    [Fact]
    public void PrecipitousDropFallsFurtherAfterADungeon()
    {
        // "Enchanted creature gets -2/-2. It gets -5/-5 instead as long as you've completed a dungeon."
        var game = Started();
        var ox = Put(game, Ox, 1);
        Put(game, Cards.Named("Precipitous Drop"), 0, attachTo: ox);
        Settle(game);
        Assert.Equal((2, 2), (Traits(game, ox).Power, Traits(game, ox).Toughness));

        game.Emit(new DungeonCompleted(P0));
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Graveyard, Where(game, ox));
    }

    [Fact]
    public void SyrGwynEquipsKnightsForNothing()
    {
        // "Equipment you control have equip Knight {0}."
        var alone = Started();
        var costly = Put(alone, Cards.Named("Steelclaw Lance"), 0);
        Put(alone, Bear("Squire", "Knight"), 0);
        Assert.False(CanActivate(alone, costly));

        var game = Started();
        var gwyn = Put(game, Cards.Named("Syr Gwyn, Hero of Ashvale"), 0);
        Put(game, Bear(), 0);
        var lance = Put(game, Cards.Named("Steelclaw Lance"), 0);
        Assert.True(CanActivate(game, lance));

        Activate(game, lance);
        Assert.Equal(gwyn, game.State.Object(lance).AttachedTo);
    }

    [Fact]
    public void EquipKnightTakesOnlyAKnight()
    {
        // "Equip Knight {1}", "Equip {3}": with {1}, only a Knight can be equipped.
        var game = Started();
        var lance = Put(game, Cards.Named("Steelclaw Lance"), 0);
        Put(game, Bear(), 0);
        Mana(game, "{1}");
        Assert.False(CanActivate(game, lance));

        var knight = Put(game, Bear("Squire", "Knight"), 0);
        Assert.True(CanActivate(game, lance));
        Activate(game, lance);
        Assert.Equal(knight, game.State.Object(lance).AttachedTo);
    }

    [Fact]
    public void EquipLegendaryCreatureTakesOnlyALegend()
    {
        // "Equip legendary creature {3}", "Equip {7}".
        var game = Started();
        var blade = Put(game, Cards.Named("Blackblade Reforged"), 0);
        Put(game, Bear(), 0);
        Mana(game, "{3}");
        Assert.False(CanActivate(game, blade));

        var gwyn = Put(game, Cards.Named("Syr Gwyn, Hero of Ashvale"), 0);
        Assert.True(CanActivate(game, blade));
        Activate(game, blade);
        Assert.Equal(gwyn, game.State.Object(blade).AttachedTo);
    }

    [Fact]
    public void EquipCreatureTokenTakesOnlyAToken()
    {
        // "Equip creature token {1}", "Equip {3}".
        var game = Started();
        var pennant = Put(game, Cards.Named("Team Pennant"), 0);
        Put(game, Bear(), 0);
        Mana(game, "{1}");
        Assert.False(CanActivate(game, pennant));

        game.CreateToken(new TokenSpec(Types: ["Creature"], Subtypes: ["Soldier"], Colors: ["White"], Power: new Fixed(1), Toughness: new Fixed(1)), P0);
        Assert.True(CanActivate(game, pennant));
    }

    [Fact]
    public void BlossombindKeepsItsCreatureTappedAndBare()
    {
        // "When this Aura enters, tap enchanted creature. Enchanted creature can't become untapped and can't have counters put on it."
        var game = Started(new PassiveAgent(), new PassiveAgent());
        var ox = Put(game, Ox, 0);
        Put(game, Cards.Named("Blossombind"), 1, attachTo: ox);
        Settle(game);
        Assert.True(game.State.Object(ox).Tapped);

        game.Emit(new CountersChanged(ox, "+1/+1", 1));
        Assert.Equal(0, Counters(game, ox));

        game.PlayTurn(P1);
        game.PlayTurn(P0);
        Assert.True(game.State.Object(ox).Tapped);
    }

    [Fact]
    public void KrarksThumbFlipsTwoCoinsForOne()
    {
        // "If you would flip a coin, instead flip two coins and ignore one."
        double Won(Game game, PlayerId flipper)
        {
            var ctx = new EffectContext(game, flipper, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
            var won = 0;
            for (var i = 0; i < 800; i++)
            {
                Interpreter.Execute(new FlipCoin(new PlayerSelector(PlayerKind.You)), ctx);
                won += game.WonLastFlip ? 1 : 0;
            }
            return won / 800.0;
        }

        var game = Started();
        Put(game, Cards.Named("Krark's Thumb"), 0);
        Assert.Equal(1, game.CoinsIgnored(P0));
        Assert.Equal(0, game.CoinsIgnored(P1));
        Assert.InRange(Won(game, P0), 0.68, 0.82);
        Assert.InRange(Won(game, P1), 0.43, 0.57);
    }

    [Fact]
    public void AngelicArbiterGroundsWhoeverCastASpell()
    {
        // "Each opponent who cast a spell this turn can't attack with creatures."
        var game = Started();
        Put(game, Cards.Named("Angelic Arbiter"), 0);
        var theirs = Put(game, Courser, 1);
        var mine = Put(game, Courser, 0);
        var spell = Put(game, Cub, 1, Zone.Hand);
        NextTurn(game, P1);
        Flush(game, 1);
        Assert.DoesNotContain("Attack", Traits(game, theirs).Restrictions);

        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == spell), P1);
        Settle(game);

        Assert.Contains("Attack", Traits(game, theirs).Restrictions);
        Assert.DoesNotContain("Attack", Traits(game, mine).Restrictions);

        // The next turn starts clean.
        NextTurn(game, P0);
        Assert.DoesNotContain("Attack", Traits(game, theirs).Restrictions);
    }

    [Fact]
    public void OmnathGrowsWithUnspentGreenMana()
    {
        // "Omnath gets +1/+1 for each unspent green mana you have."
        var game = Started();
        var omnath = Put(game, Cards.Named("Omnath, Locus of Mana"), 0);
        Assert.Equal(1, Traits(game, omnath).Power);

        Mana(game, "{G}{G}{G}");
        Mana(game, "{R}{R}");
        Mana(game, "{G}", 1);

        Assert.Equal((4, 4), (Traits(game, omnath).Power, Traits(game, omnath).Toughness));
    }

    [Fact]
    public void EverlastingTormentMakesAllDamageWither()
    {
        // "All damage is dealt as though its source had wither."
        var control = Started();
        var plain = Put(control, Ox, 1);
        control.DealDamage(Put(control, Bear(), 0), TargetRef.Of(plain), 2, combat: false);
        Assert.Equal((2, 0), (control.State.Object(plain).Damage, Counters(control, plain, "-1/-1")));

        var game = Started();
        Put(game, Cards.Named("Everlasting Torment"), 0);
        var ox = Put(game, Ox, 1);
        game.DealDamage(Put(game, Bear(), 0), TargetRef.Of(ox), 2, combat: false);
        Assert.Equal((0, 2), (game.State.Object(ox).Damage, Counters(game, ox, "-1/-1")));

        // To a player it is damage like any other.
        game.DealDamage(ox, TargetRef.Of(P0), 3, combat: false);
        Assert.Equal((17, 0), (Life(game, P0), game.State.Player(P0).Poison));
    }

    [Fact]
    public void PhyrexianUnlifeTurnsDamageToPoisonAtNoLife()
    {
        // "As long as you have 0 or less life, all damage is dealt to you as though its source had infect."
        var game = Started();
        Put(game, Cards.Named("Phyrexian Unlife"), 0);
        var bear = Put(game, Bear(), 1);
        game.DealDamage(bear, TargetRef.Of(P0), 2, combat: false);
        Assert.Equal((18, 0), (Life(game, P0), game.State.Player(P0).Poison));

        game.Emit(new LifeChanged(P0, -18, "test"));
        game.CheckStateAndTriggers();
        Assert.False(game.P0().Lost);
        game.DealDamage(bear, TargetRef.Of(P0), 2, combat: false);
        Assert.Equal((0, 2), (Life(game, P0), game.State.Player(P0).Poison));

        // The opponent's damage is dealt as usual.
        game.DealDamage(bear, TargetRef.Of(P1), 2, combat: false);
        Assert.Equal((18, 0), (Life(game, P1), game.State.Player(P1).Poison));
    }

    [Fact]
    public void ImmerwolfKeepsWerewolvesFromTurningBack()
    {
        // "Non-Human Werewolves you control can't transform."
        var game = Started();
        var hermit = Put(game, Cards.Named("Hermit of the Natterknolls // Lone Wolf of the Natterknolls"), 0);
        var theirs = Put(game, Cards.Named("Hermit of the Natterknolls // Lone Wolf of the Natterknolls"), 1);
        Put(game, Cards.Named("Immerwolf"), 0);

        // A Human Werewolf still turns into its wolf.
        Assert.True(game.Transform(hermit));
        Assert.True(game.Transform(theirs));
        Assert.True(game.State.Object(hermit).Transformed);

        // The wolf doesn't turn back; the opponent's does.
        Assert.False(game.Transform(hermit));
        Assert.True(game.State.Object(hermit).Transformed);
        Assert.True(game.Transform(theirs));
        Assert.False(game.State.Object(theirs).Transformed);
    }

    [Theory]
    [InlineData("{R}", Zone.Battlefield)]
    [InlineData("{1}{R}", Zone.Graveyard)]
    public void WardGrantedByAnEquipmentIsPaidOrTheSpellIsCountered(string mana, Zone after)
    {
        // "Equipped creature gets +0/+1 and has ward {1}."
        var game = Started();
        var bear = Put(game, Bear(), 1);
        Put(game, Cards.Named("Leather Armor"), 1, attachTo: bear);
        Mana(game, mana);

        Cast(game, Cards.Named("Lightning Bolt"));

        Assert.Equal(after, Where(game, bear));
    }

    [Fact]
    public void AstorGivesEveryEquipmentACheapEquip()
    {
        // "Equipment you control have equip {1}."
        var game = Started();
        var lance = Put(game, Cards.Named("Steelclaw Lance"), 0);
        var bear = Put(game, Bear(), 0);
        Mana(game, "{1}");
        Assert.False(CanActivate(game, lance));

        Put(game, Cards.Named("Astor, Bearer of Blades"), 0);
        Assert.True(CanActivate(game, lance));
    }

    [Fact]
    public void ATokenCopyThatDiesKnowsItWasAToken()
    {
        // "When this creature dies, if it isn't a token, create a token that's a copy of it."
        var game = Started();
        var sphinx = Put(game, Cards.Named("Sphinx of False Conclusions"), 0);
        game.Destroy(sphinx);
        Settle(game);
        var copy = Assert.Single(game.BattlefieldOf(0), x => x.IsToken);

        game.Destroy(copy.Id);
        Settle(game);
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.IsToken);
        Assert.Empty(game.Log.OfType<EffectSkipped>());
    }

    [Fact]
    public void TheRoundsCardsAreExecutable()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Fastbond", "Archpriest of Iona", "Eccentric Apprentice", "Kitsune Mystic // Autumn-Tail, Kitsune Sage", "Codespell Cleric", "Frontline Medic", "Second Guess",
                     "Psychic Transfer", "Splitting the Powerstone", "Precipitous Drop", "Syr Gwyn, Hero of Ashvale", "Blossombind", "Krark's Thumb", "Angelic Arbiter",
                     "Omnath, Locus of Mana", "Everlasting Torment", "Phyrexian Unlife", "Immerwolf",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
