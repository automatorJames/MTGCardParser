namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and thirty-seven: one creature having greater power or toughness than another, mana for
/// each different power, how many times a pair of mana symbols was spent, a counter of the player's choice, a copy
/// that enters with counters, another counter of each kind or one fewer, sharing the most common color, a cost paid
/// rather than the mana cost, and a permanent that becomes legendary with what else it becomes.
/// </summary>
public sealed class EngineRoundOneHundredThirtySevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes as much as it may: every target offered, the other player's first, yes to every question; passes priority.</summary>
    sealed class EagerAgent(bool yes = true, bool own = false) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? (own ? -1 : 2) : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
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

    static Game Started(bool yes = true, bool own = false)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(yes, own), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static List<ObjectId> Lands(Game game, string basic, int count, int player = 0) =>
        Enumerable.Range(0, count).Select(_ => Put(game, Cards.Basic(basic), player)).ToList();

    /// <summary>A card in the first player's hand, cast and resolved with all it sets off.</summary>
    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        return spell;
    }

    /// <summary>An ability of a permanent, activated and resolved.</summary>
    static void Activate(Game game, ObjectId source, string starting = null)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source && (starting is null || x.Text.StartsWith(starting, StringComparison.Ordinal))), P0);
        Settle(game);
    }

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    static CardDefinition Giant => Cards.Vanilla("Giant", "{5}{G}", 7, 7);

    static IEnumerable<GameObject> Tokens(Game game) => game.State.Battlefield.Where(x => x.IsToken);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HulklingGrowsWhenSomethingGreaterEnters(bool greater)
    {
        // "Whenever another creature you control enters, if it has greater power or toughness than Hulkling, put a +1/+1 counter on Hulkling."
        var game = Started();
        var hulkling = Put(game, Cards.Named("Hulkling, Burgeoning Bruiser"), 0);
        Settle(game);
        Put(game, greater ? Giant : Cards.Vanilla("Mite", "{G}", 0, 1), 0);
        Settle(game);
        Assert.Equal(greater ? 1 : 0, game.State.Object(hulkling).CountersOf("+1/+1"));
    }

    [Fact]
    public void SelvalaAddsManaForEachDifferentPower()
    {
        // "{T}: Choose a color. Add one mana of that color for each different power among creatures you control."
        var game = Started();
        var selvala = Put(game, Cards.Named("Selvala, Eager Trailblazer"), 0);
        Put(game, Cub, 0);
        Put(game, Cub, 0);
        Put(game, Giant, 0);
        Put(game, Cards.Vanilla("Troll", "{4}{G}", 5, 5), 1);
        var powers = game.State.Battlefield.Where(x => x.Controller == P0 && Traits(game, x.Id).IsCreature).Select(x => Traits(game, x.Id).Power).Distinct().Count();
        Activate(game, selvala);
        Assert.Equal(powers, game.State.Player(P0).Pool.Total);
        Assert.True(powers >= 2);
    }

    [Fact]
    public void ClayChampionCountsThePairsOfManaSpent()
    {
        // "This creature enters with three +1/+1 counters on it for each {G}{G} spent to cast it."
        // "When this creature enters, choose up to two other target creatures you control. For each {W}{W} spent to cast this creature, put a +1/+1 counter on each of them."
        var game = Started(own: true);
        var cubs = new[] { Put(game, Cub, 0), Put(game, Cub, 0) };
        var champion = Put(game, Cards.Named("Clay Champion"), 0, Zone.Hand);
        var mana = game.State.Object(champion).Card.ManaCost.ManaValue;
        Lands(game, "Forest", 2);
        Lands(game, "Plains", 2);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == champion), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(champion).Zone);
        Assert.True(mana >= 0);
        Assert.Equal(3, game.State.Object(champion).CountersOf("+1/+1"));
        Assert.All(cubs, x => Assert.Equal(1, game.State.Object(x).CountersOf("+1/+1")));
    }

    [Fact]
    public void ViviensBeastGetsOneCounterOfTheChoice()
    {
        // "[+1]: Create a 3/3 green Beast creature token. Put your choice of a reach counter, a vigilance counter, or a trample counter on it."
        var game = Started();
        var vivien = Put(game, Cards.Named("Vivien, Monsters' Advocate"), 0);
        Activate(game, vivien, "[+1]");
        var beast = Assert.Single(Tokens(game));
        Assert.Equal(1, beast.CountersOf("reach") + beast.CountersOf("vigilance") + beast.CountersOf("trample"));
    }

    [Fact]
    public void InvokeTheAncientsGivesEachSpiritACounter()
    {
        // "Create two 4/5 green Spirit creature tokens. For each of them, put your choice of a reach counter, a vigilance counter, or a trample counter on it."
        var game = Started();
        Lands(game, "Forest", 5);
        Cast(game, Cards.Named("Invoke the Ancients"));
        var spirits = Tokens(game).ToList();
        Assert.Equal(2, spirits.Count);
        Assert.All(spirits, x => Assert.Equal(1, x.CountersOf("reach") + x.CountersOf("vigilance") + x.CountersOf("trample")));
    }

    [Fact]
    public void AlteredEgoEntersAsACopyWithXCounters()
    {
        // "You may have this creature enter as a copy of any creature on the battlefield, except it enters with X additional +1/+1 counters on it."
        var game = Started();
        Put(game, Ox, 1);
        Lands(game, "Forest", 3);
        Lands(game, "Island", 3);
        var ego = Cast(game, Cards.Named("Altered Ego"));
        Assert.Equal("Ox", game.State.Object(ego).Card.Name);
        Assert.Equal(2, game.State.Object(ego).CountersOf("+1/+1"));
        Assert.Equal(4, Traits(game, ego).Power);
    }

    [Fact]
    public void AHydraEntersWithTheXItWasCastWith()
    {
        // "This creature enters with X +1/+1 counters on it." ({X}{G}{G} with five Forests: X is 3.)
        var game = Started();
        Lands(game, "Forest", 5);
        var hydra = Cast(game, Cards.Named("Vastwood Hydra"));
        Assert.Equal(Zone.Battlefield, game.State.Object(hydra).Zone);
        Assert.Equal(3, game.State.Object(hydra).CountersOf("+1/+1"));
        Assert.Equal(3, Traits(game, hydra).Power);
    }

    [Fact]
    public void MorlunsTriggerReadsTheXHeWasCastWith()
    {
        // "Morlun enters with X +1/+1 counters on him." "When Morlun enters, he deals X damage to target opponent." ({X}{B}{B} with five Swamps: X is 3.)
        var game = Started();
        Lands(game, "Swamp", 5);
        var morlun = Cast(game, Cards.Named("Morlun, Devourer of Spiders"));
        Assert.Equal(3, game.State.Object(morlun).CountersOf("+1/+1"));
        Assert.Equal(17, game.State.Player(P1).Life);
        Assert.Equal(23, game.State.Player(P0).Life);
    }

    [Fact]
    public void LostInTheMazeTapsXTargetCreatures()
    {
        // "When this enchantment enters, tap X target creatures. Put a stun counter on each of those creatures you don't control." ({X}{U}{U} with four Islands: X is 2.)
        var game = Started();
        Lands(game, "Island", 4);
        var oxen = new[] { Put(game, Ox, 1), Put(game, Ox, 1), Put(game, Ox, 1) };
        Cast(game, Cards.Named("Lost in the Maze"));
        Assert.Equal(2, oxen.Count(x => game.State.Object(x).Tapped));
        Assert.Equal(2, oxen.Count(x => game.State.Object(x).CountersOf("stun") == 1));
    }

    [Fact]
    public void MeathookMassacreTwoHasEachPlayerSacrificeX()
    {
        // "When Meathook Massacre II enters, each player sacrifices X creatures of their choice." ({X}{X}{B}{B}{B}{B} with eight Swamps: X is 2.)
        var game = Started();
        Lands(game, "Swamp", 8);
        var oxen = new[] { Put(game, Ox, 1), Put(game, Ox, 1), Put(game, Ox, 1) };
        Cast(game, Cards.Named("Meathook Massacre II"));
        Assert.Equal(1, oxen.Count(x => game.State.Object(x).Zone == Zone.Battlefield && game.State.Object(x).Controller == P1));
    }

    [Fact]
    public void IcyBlastTapsXTargetCreatures()
    {
        // "Tap X target creatures." ({X}{U} with four Islands: X is 3.)
        var game = Started();
        Lands(game, "Island", 4);
        var oxen = new[] { Put(game, Ox, 1), Put(game, Ox, 1), Put(game, Ox, 1), Put(game, Ox, 1) };
        Cast(game, Cards.Named("Icy Blast"));
        Assert.Equal(3, oxen.Count(x => game.State.Object(x).Tapped));
    }

    [Fact]
    public void CandelabraOfTawnosUntapsXTargetLands()
    {
        // "{X}, {T}: Untap X target lands."
        var game = Started();
        var forests = Lands(game, "Forest", 3);
        foreach (var forest in forests)
            game.Emit(new Tapped(forest, null));
        Lands(game, "Island", 2);
        var candelabra = Put(game, Cards.Named("Candelabra of Tawnos"), 0);
        Activate(game, candelabra);
        Assert.Equal(1, forests.Count(x => game.State.Object(x).Tapped));
    }

    [Fact]
    public void MogissMarauderTargetsAsManyAsYourDevotion()
    {
        // "When this creature enters, up to X target creatures each gain intimidate and haste until end of turn, where X is your devotion to black." ({2}{B} and a {B}{B} Rat: three.)
        var game = Started();
        for (var i = 0; i < 3; i++)
            Put(game, Cub, 0);
        Put(game, Cards.Vanilla("Rat", "{B}{B}", 1, 1), 0);
        Put(game, Cards.Named("Mogis's Marauder"), 0);
        Settle(game);
        Assert.Equal(3, game.State.Battlefield.Count(x => Traits(game, x.Id).HasKeyword("Haste")));
    }

    [Fact]
    public void LittjaraMirrorlakesTokenHasAnAdditionalCounter()
    {
        // "{2}{G}{G}{U}, {T}, Sacrifice this land: Create a token that's a copy of target creature you control, except it enters with an additional +1/+1 counter on it."
        var game = Started();
        Lands(game, "Forest", 4);
        Lands(game, "Island", 1);
        Put(game, Ox, 0);
        var mirrorlake = Put(game, Cards.Named("Littjara Mirrorlake"), 0);
        game.Emit(new Untapped(mirrorlake));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == mirrorlake && x.Index == 2), P0);
        Settle(game);
        var token = Assert.Single(Tokens(game));
        Assert.Equal("Ox", token.Card.Name);
        Assert.Equal(1, token.CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 1)]
    public void QuarryHaulerAddsOrRemovesACounterOfEachKind(bool another, int counters)
    {
        // "When this creature enters, for each kind of counter on target permanent, put another counter of that kind on it or remove one from it."
        var game = Started(yes: another);
        var ox = Put(game, Ox, 1);
        game.Emit(new CountersChanged(ox, "+1/+1", 2));
        Put(game, Cards.Named("Quarry Hauler"), 0);
        Settle(game);
        Assert.Equal(counters, game.State.Object(ox).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(3, 2)]
    public void HeroicDefianceAsksAboutTheMostCommonColor(int moreWhite, int power)
    {
        // "Enchanted creature gets +3/+3 unless it shares a color with the most common color among all permanents or a color tied for most common."
        var game = Started();
        var ox = Put(game, Ox, 0);
        for (var i = 0; i < 3; i++)
            Put(game, Cub, 1);
        for (var i = 0; i < moreWhite; i++)
            Put(game, Ox, 1);
        var defiance = Put(game, Cards.Named("Heroic Defiance"), 0);
        game.Emit(new Attached(defiance, ox));
        Assert.Equal(power, Traits(game, ox).Power);
    }

    [Theory]
    [InlineData("Forest", true)]
    [InlineData("Plains", false)]
    public void InvigorateMayBeCastForAnOpponentsLife(string land, bool offered)
    {
        // "If you control a Forest, rather than pay this spell's mana cost, you may have an opponent gain 3 life." "Target creature gets +4/+4 until end of turn."
        var game = Started();
        Lands(game, land, 1);
        var ox = Put(game, Ox, 1);
        var invigorate = Put(game, Cards.Named("Invigorate"), 0, Zone.Hand);
        var casts = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == invigorate).ToList();
        Assert.Equal(offered, casts.Count > 0);
        if (!offered)
            return;
        game.Take(casts[0], P0);
        Settle(game);
        Assert.Equal(23, game.State.Player(P1).Life);
        Assert.Equal(6, Traits(game, ox).Power);
    }

    [Fact]
    public void GenjuOfTheRealmMakesTheLandALegendaryCreature()
    {
        // "{2}: Enchanted land becomes a legendary 8/12 Spirit creature with trample until end of turn. It's still a land."
        var game = Started();
        var lands = Lands(game, "Forest", 3);
        var genju = Put(game, Cards.Named("Genju of the Realm"), 0);
        game.Emit(new Attached(genju, lands[0]));
        Activate(game, genju);
        var traits = Traits(game, lands[0]);
        Assert.Equal(8, traits.Power);
        Assert.Equal(12, traits.Toughness);
        Assert.Contains("Land", traits.Types);
        Assert.Contains("Creature", traits.Types);
        Assert.Contains("Legendary", traits.Supertypes);
        Assert.True(traits.HasKeyword("Trample"));
    }

    [Fact]
    public void SarkhanBecomesADragon()
    {
        // "[+1]: Until end of turn, Sarkhan becomes a legendary 4/4 red Dragon creature with flying, indestructible, and haste."
        var game = Started();
        var sarkhan = Put(game, Cards.Named("Sarkhan, the Dragonspeaker"), 0);
        Activate(game, sarkhan, "[+1]");
        var traits = Traits(game, sarkhan);
        Assert.True(traits.IsCreature);
        Assert.Equal(4, traits.Power);
        Assert.Contains("Dragon", traits.Subtypes);
        Assert.True(traits.HasKeyword("Flying"));
        Assert.True(traits.HasKeyword("Indestructible"));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Altered Ego", "Bladecoil Serpent", "Clay Champion", "Dramatist's Puppet", "Evolving Adaptive", "Genju of the Realm", "Heroic Defiance", "Hulkling, Burgeoning Bruiser",
                     "Invigorate", "Invoke the Ancients", "Littjara Mirrorlake", "Loot, the Nexus", "Origin of Spider-Man", "Quarry Hauler", "Reverent Silence", "Sarkhan, the Dragonspeaker",
                     "Selvala, Eager Trailblazer", "Skyshroud Cutter", "Tsabo's Assassin", "Vivien, Monsters' Advocate",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
