namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and thirty: nine more glyphs that had no lowering rule. What was put into a zone this turn
/// ("if a creature card was put into your graveyard from anywhere this turn"), what a creature devoured, a card with
/// the same mana value or name as another, an attachment that is or was attached and the creature it's attached to,
/// ties for the least, damage that can't be prevented said along with something else, the damage a player was dealt
/// this turn, the times an ability was activated, and a life total exchanged with a creature's toughness or power.
/// </summary>
public sealed class EngineRoundOneHundredThirtyTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes as much as it may: every target offered, the other player's first, yes to every question; passes priority.</summary>
    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), new EagerAgent(), 0);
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

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    /// <summary>A card in a player's hand, cast and left on the stack.</summary>
    static ObjectId OnTheStack(Game game, CardDefinition card, int player = 0)
    {
        var spell = Put(game, card, player, Zone.Hand);
        var caster = new PlayerId(player);
        game.Take(game.LegalActions(caster).OfType<CastSpell>().First(x => x.Card == spell), caster);
        return spell;
    }

    /// <summary>A card in the first player's hand, cast and resolved with all it sets off.</summary>
    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = OnTheStack(game, card);
        Settle(game);
        return spell;
    }

    static void Activate(Game game, ObjectId source, int which = 0)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == source).ElementAt(which), P0);
        Settle(game);
    }

    static void EndStep(Game game)
    {
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
    }

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static Zone ZoneOf(Game game, ObjectId id) => game.State.Object(id).Zone;

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IchorShadeGrowsWhenACreatureWasPutIntoAGraveyardFromTheBattlefield(bool died)
    {
        // "At the beginning of your end step, if an artifact or creature was put into a graveyard from the battlefield this turn, put a +1/+1 counter on this creature."
        var game = Started();
        var shade = Put(game, Cards.Named("Ichor Shade"), 0);
        var cub = Put(game, Cub, 1);
        // A card discarded isn't from the battlefield.
        Put(game, Cub, 1, Zone.Graveyard);
        if (died)
            game.Destroy(cub);
        EndStep(game);
        Assert.Equal(died ? 1 : 0, game.State.Object(shade).CountersOf("+1/+1"));
    }

    [Fact]
    public void MacabreReconstructionCostsLessAfterACreatureCardWentToYourGraveyard()
    {
        // "This spell costs {2} less to cast if a creature card was put into your graveyard from anywhere this turn."
        var game = Started();
        Lands(game, "Swamp", 2);
        var spell = Put(game, Cards.Named("Macabre Reconstruction"), 0, Zone.Hand);
        Assert.False(CanCast(game, spell));
        // The other player's graveyard doesn't count, nor does a card that isn't a creature.
        Put(game, Cub, 1, Zone.Graveyard);
        Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard);
        Assert.False(CanCast(game, spell));
        Put(game, Cub, 0, Zone.Graveyard);
        Assert.True(CanCast(game, spell));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void BarrinDrawsWhenAPermanentWentToYourHandFromTheBattlefield(int owner, int drawn)
    {
        // "At the beginning of your end step, if a permanent was put into your hand from the battlefield this turn, draw a card."
        var game = Started();
        Put(game, Cards.Named("Barrin, Tolarian Archmage"), 0);
        Settle(game);
        var cub = Put(game, Cub, owner);
        game.MoveToZone(cub, Zone.Hand);
        var before = game.P0().Hand.Count;
        EndStep(game);
        Assert.Equal(before + drawn, game.P0().Hand.Count);
    }

    [Fact]
    public void KamiOfTransienceReturnsWhenAnEnchantmentOfYoursWentToTheGraveyard()
    {
        // "At the beginning of each end step, if an enchantment was put into your graveyard from the battlefield this turn, you may return this card from your graveyard to your hand."
        var game = Started();
        var kami = Put(game, Cards.Named("Kami of Transience"), 0, Zone.Graveyard);
        EndStep(game);
        Assert.Equal(Zone.Graveyard, ZoneOf(game, kami));
        var enchantment = Put(game, Cards.Named("Divine Visitation"), 0);
        game.Destroy(enchantment);
        EndStep(game);
        Assert.Equal(Zone.Hand, ZoneOf(game, kami));
    }

    [Fact]
    public void SkullmulcherDrawsForEachCreatureItDevoured()
    {
        // "Devour 1. When this creature enters, draw a card for each creature it devoured."
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        Put(game, Cub, 0);
        Put(game, Ox, 0);
        var hand = game.P0().Hand.Count;
        var mulcher = Put(game, Cards.Named("Skullmulcher"), 0);
        Settle(game);
        Assert.Equal(2, game.State.Object(mulcher).CountersOf("+1/+1"));
        Assert.Equal(hand + 2, game.P0().Hand.Count);
    }

    [Fact]
    public void MarrowChomperGainsLifeForEachCreatureItDevoured()
    {
        // "Devour 2. When this creature enters, you gain 2 life for each creature it devoured."
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        Put(game, Cub, 0);
        Put(game, Ox, 0);
        Put(game, Ox, 0);
        var life = game.P0().Life;
        Put(game, Cards.Named("Marrow Chomper"), 0);
        Settle(game);
        Assert.Equal(life + 6, game.P0().Life);
        // One that devoured nothing gains nothing.
        var other = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        Put(other, Cards.Named("Marrow Chomper"), 0);
        Settle(other);
        Assert.Equal(life, other.P0().Life);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CounterbalanceCountersASpellWithTheRevealedCardsManaValue(bool same)
    {
        // "Whenever an opponent casts a spell, you may reveal the top card of your library. If you do, counter that spell if it has the same mana value as the revealed card."
        var game = Started();
        Put(game, Cards.Named("Counterbalance"), 0);
        var top = Put(game, same ? Cub : Ox, 0, Zone.Hand);
        game.MoveToZone(top, Zone.Library, position: 0);
        Lands(game, "Mountain", 1, 1);
        var shock = OnTheStack(game, Cards.Named("Shock"), 1);
        Settle(game);
        Assert.Equal(Zone.Graveyard, ZoneOf(game, shock));
        Assert.Equal(same, game.Log.OfType<Countered>().Any());
        Assert.Equal(same ? 20 : 18, game.P0().Life);
        Assert.Equal(top, game.P0().Library[0]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HisokaCountersASpellWithTheDiscardedCardsManaValue(bool same)
    {
        // "{2}{U}, Discard a card: Counter target spell if it has the same mana value as the discarded card."
        var game = Started();
        var hisoka = Put(game, Cards.Named("Hisoka, Minamo Sensei"), 0);
        Lands(game, "Island", 3);
        var discarded = Put(game, same ? Cub : Ox, 0, Zone.Hand);
        Lands(game, "Mountain", 1, 1);
        OnTheStack(game, Cards.Named("Shock"), 1);
        Activate(game, hisoka);
        Assert.Equal(Zone.Graveyard, ZoneOf(game, discarded));
        Assert.Equal(same, game.Log.OfType<Countered>().Any());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RetracedImagePutsACardOntoTheBattlefieldIfAPermanentHasItsName(bool named)
    {
        // "Reveal a card in your hand, then put that card onto the battlefield if it has the same name as a permanent."
        var game = Started();
        Lands(game, "Island", 1);
        if (named)
            Put(game, Cub, 1);
        var image = Put(game, Cards.Named("Retraced Image"), 0, Zone.Hand);
        var cub = Put(game, Cub, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == image), P0);
        Settle(game);
        Assert.Equal(named ? Zone.Battlefield : Zone.Hand, ZoneOf(game, cub));
    }

    [Fact]
    public void TheRealityChipPlaysFromTheTopOfTheLibraryOnlyWhileAttached()
    {
        // "As long as The Reality Chip is attached to a creature, you may play lands and cast spells from the top of your library."
        var game = Started();
        var chip = Put(game, Cards.Named("The Reality Chip"), 0);
        var cub = Put(game, Cub, 0);
        var top = game.P0().Library[0];
        Assert.DoesNotContain(game.LegalActions(P0).OfType<PlayLand>(), x => x.Card == top);
        game.Emit(new Attached(chip, cub));
        Assert.Contains(game.LegalActions(P0).OfType<PlayLand>(), x => x.Card == top);
    }

    [Fact]
    public void ArtificersHexDestroysTheCreatureTheEquipmentIsAttachedTo()
    {
        // "Enchant Equipment. At the beginning of your upkeep, if enchanted Equipment is attached to a creature, destroy that creature."
        var game = Started();
        var worn = Put(game, Cards.Named("Bonesplitter"), 1);
        var wearer = Put(game, Ox, 1);
        var other = Put(game, Ox, 1);
        var hex = Put(game, Cards.Named("Artificer's Hex"), 0);
        game.Emit(new Attached(hex, worn));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(Zone.Battlefield, ZoneOf(game, wearer));
        game.Emit(new Attached(worn, wearer));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(Zone.Graveyard, ZoneOf(game, wearer));
        Assert.Equal(Zone.Battlefield, ZoneOf(game, other));
    }

    [Fact]
    public void UnforgeDealsDamageToTheCreatureTheEquipmentWasAttachedTo()
    {
        // "Destroy target Equipment. If that Equipment was attached to a creature, Unforge deals 2 damage to that creature."
        var game = Started();
        var worn = Put(game, Cards.Named("Bonesplitter"), 1);
        var wearer = Put(game, Cards.Vanilla("Pup", "{W}", 2, 2), 1);
        var other = Put(game, Cards.Vanilla("Pup", "{W}", 2, 2), 1);
        game.Emit(new Attached(worn, wearer));
        Lands(game, "Mountain", 3);
        Cast(game, Cards.Named("Unforge"));
        Assert.Equal(Zone.Graveyard, ZoneOf(game, worn));
        Assert.Equal(Zone.Graveyard, ZoneOf(game, wearer));
        Assert.Equal(Zone.Battlefield, ZoneOf(game, other));
        Assert.Equal(20, game.P1().Life);
    }

    [Fact]
    public void DropOfHoneyDestroysOneOfTheCreaturesTiedForLeastPower()
    {
        // "At the beginning of your upkeep, destroy the creature with the least power. It can't be regenerated. If two or more creatures are tied for least power, you choose one of them."
        var game = Started();
        Put(game, Cards.Named("Drop of Honey"), 0);
        var mine = Put(game, Cub, 0);
        var theirs = Put(game, Cub, 1);
        var ox = Put(game, Ox, 1);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(Zone.Battlefield, ZoneOf(game, ox));
        Assert.Single(new[] { mine, theirs }, x => ZoneOf(game, x) == Zone.Graveyard);
    }

    [Fact]
    public void PurgingScytheDealsDamageToTheCreatureWithTheLeastToughness()
    {
        // "At the beginning of your upkeep, this artifact deals 2 damage to the creature with the least toughness."
        var game = Started();
        Put(game, Cards.Named("Purging Scythe"), 0);
        var pup = Put(game, Cards.Vanilla("Pup", "{W}", 2, 2), 0);
        var ox = Put(game, Ox, 1);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(Zone.Graveyard, ZoneOf(game, pup));
        Assert.Equal(Zone.Battlefield, ZoneOf(game, ox));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(12, true)]
    public void UrzasRageKickedDealsDamageThatCantBePrevented(int mountains, bool dies)
    {
        // "Urza's Rage deals 3 damage to any target. If this spell was kicked, instead it deals 10 damage to that permanent or player and the damage can't be prevented."
        var game = Started();
        var shielded = Put(game, Cards.Named("Cho-Manno, Revolutionary"), 1);
        Lands(game, "Mountain", mountains);
        Cast(game, Cards.Named("Urza's Rage"));
        Assert.Equal(dies ? Zone.Graveyard : Zone.Battlefield, ZoneOf(game, shielded));
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    public void BanefireWithXFiveOrMoreCantBePrevented(int mountains, bool dies)
    {
        // "Banefire deals X damage to any target. If X is 5 or more, this spell can't be countered and the damage can't be prevented."
        var game = Started();
        var shielded = Put(game, Cards.Named("Cho-Manno, Revolutionary"), 1);
        Lands(game, "Mountain", mountains);
        Cast(game, Cards.Named("Banefire"));
        Assert.Equal(dies ? Zone.Graveyard : Zone.Battlefield, ZoneOf(game, shielded));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void BanefireWithXFiveOrMoreCantBeCountered(int mountains, bool countered)
    {
        var game = Started();
        Lands(game, "Mountain", mountains);
        Lands(game, "Island", 2, 1);
        OnTheStack(game, Cards.Named("Banefire"));
        OnTheStack(game, Cards.Named("Counterspell"), 1);
        Settle(game);
        Assert.Equal(countered ? 20 : 15, game.P1().Life);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ArrowStormAfterAttackingCantBePrevented(bool attacked)
    {
        // "Arrow Storm deals 4 damage to any target. Raid — If you attacked this turn, instead Arrow Storm deals 5 damage to that permanent or player and the damage can't be prevented."
        var game = Started();
        var shielded = Put(game, Cards.Named("Cho-Manno, Revolutionary"), 1);
        var cub = Put(game, Cub, 0);
        Lands(game, "Mountain", 5);
        if (attacked)
            game.Emit(new AttackersDeclared(P0, [cub]));
        Cast(game, Cards.Named("Arrow Storm"));
        Assert.Equal(attacked ? Zone.Graveyard : Zone.Battlefield, ZoneOf(game, shielded));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void BoardedWindowIsExiledAfterItsControllerWasDealtFourDamage(int damage, bool exiled)
    {
        // "At the beginning of each end step, if you were dealt 4 or more damage this turn, exile this artifact."
        var game = Started();
        var window = Put(game, Cards.Named("Boarded Window"), 0);
        game.Emit(new DamageDealt(null, TargetRef.Of(P0), damage - 2, false));
        game.Emit(new DamageDealt(null, TargetRef.Of(P0), 2, false));
        // What the other player was dealt isn't the controller's.
        game.Emit(new DamageDealt(null, TargetRef.Of(P1), 5, false));
        EndStep(game);
        Assert.Equal(exiled ? Zone.Exile : Zone.Battlefield, ZoneOf(game, window));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void DragonWhelpIsSacrificedAfterFourActivations(int times, bool sacrificed)
    {
        // "{R}: This creature gets +1/+0 until end of turn. If this ability has been activated four or more times this turn, sacrifice this creature at the beginning of the next end step."
        var game = Started();
        var whelp = Put(game, Cards.Named("Dragon Whelp"), 0);
        Lands(game, "Mountain", times);
        for (var i = 0; i < times; i++)
            Activate(game, whelp);
        Assert.Equal(2 + times, Traits(game, whelp).Power);
        EndStep(game);
        Assert.Equal(sacrificed ? Zone.Graveyard : Zone.Battlefield, ZoneOf(game, whelp));
    }

    [Fact]
    public void TreeOfRedemptionExchangesLifeWithItsToughness()
    {
        // "{T}: Exchange your life total with this creature's toughness."
        var game = Started();
        var tree = Put(game, Cards.Named("Tree of Redemption"), 0);
        game.ChangeLife(P0, -15, "test");
        Activate(game, tree);
        Assert.Equal(13, game.P0().Life);
        Assert.Equal((0, 5), (Traits(game, tree).Power, Traits(game, tree).Toughness));
    }

    [Fact]
    public void TreeOfPerditionExchangesAnOpponentsLifeWithItsToughness()
    {
        // "{T}: Exchange target opponent's life total with this creature's toughness."
        var game = Started();
        var tree = Put(game, Cards.Named("Tree of Perdition"), 0);
        Activate(game, tree);
        Assert.Equal(13, game.P1().Life);
        Assert.Equal(20, game.P0().Life);
        Assert.Equal(20, Traits(game, tree).Toughness);
    }

    [Fact]
    public void EvraExchangesLifeWithItsPower()
    {
        // "{4}: Exchange your life total with Evra's power."
        var game = Started();
        var evra = Put(game, Cards.Named("Evra, Halcyon Witness"), 0);
        Lands(game, "Plains", 4);
        Activate(game, evra);
        Assert.Equal(4, game.P0().Life);
        Assert.Equal((20, 4), (Traits(game, evra).Power, Traits(game, evra).Toughness));
    }

    [Theory]
    [InlineData(3, 17)]
    [InlineData(12, 10)]
    public void UrzasRageKickedDealsTenInsteadOfThree(int mountains, int life)
    {
        var game = Started();
        Lands(game, "Mountain", mountains);
        Cast(game, Cards.Named("Urza's Rage"));
        Assert.Equal(life, game.P1().Life);
    }

    [Theory]
    [InlineData(false, 16)]
    [InlineData(true, 15)]
    public void ArrowStormAfterAttackingDealsFiveInsteadOfFour(bool attacked, int life)
    {
        var game = Started();
        var cub = Put(game, Cub, 0);
        Lands(game, "Mountain", 5);
        if (attacked)
            game.Emit(new AttackersDeclared(P0, [cub]));
        Cast(game, Cards.Named("Arrow Storm"));
        Assert.Equal(life, game.P1().Life);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(7, 16)]
    public void KamahlsSledgeAtThresholdAlsoDealsDamageToTheCreaturesController(int cards, int life)
    {
        // "Kamahl's Sledge deals 4 damage to target creature. Threshold — If there are seven or more cards in your graveyard, instead Kamahl's Sledge deals 4 damage to that creature and 4 damage to that creature's controller."
        var game = Started();
        var ox = Put(game, Ox, 1);
        for (var i = 0; i < cards; i++)
            Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard);
        Lands(game, "Mountain", 7);
        Cast(game, Cards.Named("Kamahl's Sledge"));
        Assert.Equal(Zone.Graveyard, ZoneOf(game, ox));
        Assert.Equal(life, game.P1().Life);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Ichor Shade", "Macabre Reconstruction", "Barrin, Tolarian Archmage", "Kami of Transience", "Skullmulcher", "Marrow Chomper", "Tar Fiend", "Counterbalance",
                     "Hisoka, Minamo Sensei", "Jester's Scepter", "Retraced Image", "The Reality Chip", "Artificer's Hex", "Unforge", "Drop of Honey", "Porphyry Nodes", "Purging Scythe",
                     "Urza's Rage", "Banefire", "Demonfire", "Arrow Storm", "Lightning Surge", "Spinerock Knoll", "Boarded Window", "Dragon Whelp", "Farrelite Priest",
                     "Initiates of the Ebon Hand", "Tree of Redemption", "Tree of Perdition", "Evra, Halcyon Witness",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
