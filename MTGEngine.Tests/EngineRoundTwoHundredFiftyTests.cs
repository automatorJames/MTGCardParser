using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and fifty: override batch 145, a correctness audit of qualified keywords on cards already
/// counted executable — "hexproof from black" read as hexproof, "snow swampwalk" as swampwalk, affinity for elves and
/// outlaws counting nothing, keywords an aura or a one-shot effect gives that lost what they do or what they're from,
/// "bushido x" read as bushido 1 — and, found on the way, "loses flying until end of turn" that took nothing away and
/// "becomes the color of your choice" that kept the old colors.
/// </summary>
public sealed class EngineRoundTwoHundredFiftyTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes or no and a choice as told; passes priority.</summary>
    sealed class EagerAgent(bool yes = true, int pick = 0) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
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

    static bool CanCast(Game game, ObjectId card, PlayerId? player = null) => game.LegalActions(player ?? P0).OfType<CastSpell>().Any(x => x.Card == card);

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static CardDefinition Bear(string name = "Bear", params string[] subtypes) => Cards.Vanilla(name, "{1}{G}", 2, 2, subtypes);

    /// <summary>Whether <paramref name="player"/>'s <paramref name="spell"/> (a card in their hand) may target <paramref name="target"/>.</summary>
    static bool MayTarget(Game game, string spell, PlayerId player, ObjectId target)
    {
        var card = Cards.Named(spell);
        var id = Put(game, card, player.Value, Zone.Hand);
        var slot = TargetSlots.Of(card.SpellEffects).Single();
        return TargetSlots.Candidates(slot, game, player, id).Contains(TargetRef.Of(target));
    }

    /// <summary>A vanilla creature of a color, to source abilities and spells of that color.</summary>
    static CardDefinition Colored(string name, string cost) => Cards.Vanilla(name, cost, 2, 2);

    // ---- Hexproof from a quality ----

    [Fact]
    public void KnightOfGraceIsHexproofOnlyFromBlack()
    {
        // "Hexproof from black (This creature can't be the target of black spells or abilities your opponents control.)"
        var game = Started();
        var knight = Put(game, Cards.Named("Knight of Grace"), 1);

        // A red spell of an opponent's may target it; a black one may not.
        Assert.True(MayTarget(game, "Lightning Bolt", P0, knight));
        Assert.False(MayTarget(game, "Doom Blade", P0, knight));
        // Its controller's own black spell may.
        Assert.True(MayTarget(game, "Doom Blade", P1, knight));
        // It is still a creature with hexproof for what asks ("a hexproof from [quality] ability is a hexproof ability").
        Assert.True(Traits(game, knight).HasKeyword("Hexproof"));
    }

    [Fact]
    public void EradicatorValkyrieIsHexproofFromPlaneswalkersNotFromInstants()
    {
        // "Flying, lifelink, hexproof from planeswalkers."
        var game = Started();
        var valkyrie = Put(game, Cards.Named("Eradicator Valkyrie"), 1);
        Assert.True(MayTarget(game, "Lightning Bolt", P0, valkyrie));
    }

    [Fact]
    public void SkrelvGivesHexproofFromTheChosenColorOnly()
    {
        // "{W/P}, {T}: Choose a color. Another target creature you control gains toxic 1 and hexproof from that color until end of turn."
        var game = Started(new EagerAgent(pick: 0));
        var skrelv = Put(game, Cards.Named("Skrelv, Defector Mite"), 0);
        var bear = Put(game, Bear(), 0);
        Mana(game, "{W}");
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == skrelv), P0);
        Settle(game);

        var chosen = game.State.Object(skrelv).Chosen("Color");
        Assert.NotNull(chosen);
        Assert.True(Traits(game, bear).HasKeyword("Toxic:1"));
        Assert.Contains("HexproofFrom" + chosen, Traits(game, bear).Keywords);
        // Its controller may still target it; an opponent's spell of another color may too.
        Assert.True(MayTarget(game, "Lightning Bolt", P0, bear));
        Assert.Equal(chosen != "Red", MayTarget(game, "Lightning Bolt", P1, bear));
    }

    [Fact]
    public void MondoGeckoIsHexproofFromTheColorItBecame()
    {
        // "{1}, discard a card: Until end of turn, this creature becomes the color of your choice and gains hexproof from that color."
        var game = Started();
        var gecko = Put(game, Cards.Named("Mondo Gecko"), 0);
        Put(game, Bear(), 0, Zone.Hand);
        Mana(game, "{1}");
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == gecko), P0);
        Settle(game);

        var became = Assert.Single(Traits(game, gecko).Colors);
        Assert.Contains("HexproofFrom" + became, Traits(game, gecko).Keywords);
        Assert.Equal(became != Color.Red, MayTarget(game, "Lightning Bolt", P1, gecko));
    }

    // ---- Landwalk of a supertype and a land type ----

    static Game Combat(string land = "Plains", IDecisionMaker attacker = null, IDecisionMaker defender = null) =>
        GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic(land), 20)),
            attacker ?? new GreedyAgent(attacks: true), defender ?? new GreedyAgent(attacks: false, blocks: true));

    static CardDefinition SnowBasic(string type) => new("Snow-Covered " + type, ManaCost.Free, ["Basic", "Snow"], ["Land"], [type], null, null, null, [], [], []);

    [Theory]
    [InlineData("Legions of Lim-Dûl", "Swamp", true, false)]
    [InlineData("Legions of Lim-Dûl", "Swamp", false, true)]
    [InlineData("Rime Dryad", "Forest", true, false)]
    [InlineData("Rime Dryad", "Forest", false, true)]
    public void SnowLandwalkNeedsASnowLandOfTheType(string walker, string type, bool snow, bool blocked)
    {
        // "Snow swampwalk (This creature can't be blocked as long as defending player controls a snow Swamp.)"
        var game = Combat();
        Put(game, Cards.Named(walker), 0);
        Put(game, Cards.Vanilla("Wall", "{1}{W}", 0, 4), 1);
        Put(game, snow ? SnowBasic(type) : Cards.Basic(type), 1);

        game.PlayTurn(P0);

        Assert.Equal(blocked, game.Log.Any(x => x is BlockersDeclared { Blocks.Count: > 0 }));
    }

    // ---- Affinity for a creature type with an irregular plural, a group, a supertype ----

    [Theory]
    [InlineData(0, false)]
    [InlineData(2, true)]
    public void CantankerousKeepersHasAffinityForElves(int elves, bool castable)
    {
        // "Affinity for Elves (This spell costs {1} less to cast for each Elf you control.)" {5}{G}, with {3}{G} and two elves.
        var game = Started();
        for (var i = 0; i < elves; i++)
            Put(game, Bear("Elf", "Elf"), 0);
        for (var i = 0; i < 2 - elves; i++)
            Put(game, Bear(), 0);
        Mana(game, "{3}{G}");
        var keepers = Put(game, Cards.Named("Cantankerous Keepers"), 0, Zone.Hand);
        Assert.Equal(castable, CanCast(game, keepers));
    }

    [Theory]
    [InlineData("Mercenary", true)]
    [InlineData("Warlock", true)]
    [InlineData("Soldier", false)]
    public void HellspurBruteHasAffinityForOutlaws(string type, bool castable)
    {
        // "Affinity for outlaws (This spell costs {1} less to cast for each Assassin, Mercenary, Pirate, Rogue, and/or Warlock you control.)"
        var game = Started();
        Put(game, Bear("One", type), 0);
        Put(game, Bear("Two", type), 0);
        Mana(game, "{2}{R}");
        var brute = Put(game, Cards.Named("Hellspur Brute"), 0, Zone.Hand);
        Assert.Equal(castable, CanCast(game, brute));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IcebreakerKrakenHasAffinityForSnowLands(bool snow)
    {
        // "Affinity for snow lands (This spell costs {1} less to cast for each snow land you control.)" {10}{U}{U}.
        var game = Started();
        for (var i = 0; i < 10; i++)
            Put(game, snow ? SnowBasic("Island") : Cards.Basic("Island"), 0);
        foreach (var land in game.State.Battlefield.Where(x => x.Controller == P0 && x.Card.IsLand).Select(x => x.Id).ToList())
            game.Emit(new Tapped(land));
        Mana(game, "{U}{U}");
        var kraken = Put(game, Cards.Named("Icebreaker Kraken"), 0, Zone.Hand);
        Assert.Equal(snow, CanCast(game, kraken));
    }

    // ---- Keywords an aura gives: what they do comes with them ----

    [Fact]
    public void EldraziConscriptionGivesAnnihilator()
    {
        // "Enchanted creature gets +10/+10 and has trample and annihilator 2."
        var game = Combat(defender: new GreedyAgent(attacks: false));
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Eldrazi Conscription"), 0, attachTo: bear);
        var first = Put(game, Bear("Theirs"), 1);
        var second = Put(game, Bear("Also"), 1);

        game.PlayTurn(P0);

        Assert.Equal(Zone.Graveyard, game.State.Object(first).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(second).Zone);
    }

    [Fact]
    public void AgilityGivesFlanking()
    {
        // "Enchanted creature gets +1/+1 and has flanking." A 0/4 wall blocking the 3/3 becomes -1/3 and dies of its 3 damage.
        var game = Combat();
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Agility"), 0, attachTo: bear);
        var wall = Put(game, Cards.Vanilla("Wall", "{1}{W}", 0, 4), 1);

        game.PlayTurn(P0);

        Assert.Contains(game.Log, x => x is BlockersDeclared { Blocks.Count: > 0 });
        Assert.Equal(Zone.Graveyard, game.State.Object(wall).Zone);
    }

    // ---- Keywords a one-shot "becomes" gives: with what they're from ----

    [Fact]
    public void OpalGuardianBecomesProtectedFromRed()
    {
        // "When an opponent casts a creature spell, if this permanent is an enchantment, this enchantment becomes a 3/4
        // Gargoyle creature with flying and protection from red."
        var game = Started();
        var guardian = Put(game, Cards.Named("Opal Guardian"), 0);
        var sliver = Put(game, Cards.Named("Quick Sliver"), 1, Zone.Hand);
        Flush(game, 1);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == sliver), P1);
        Settle(game);

        var traits = Traits(game, guardian);
        Assert.True(traits.IsCreature);
        var red = Put(game, Colored("Red One", "{R}"), 1);
        var green = Put(game, Colored("Green One", "{G}"), 1);
        Assert.True(Keywords.ProtectedFrom(game.State, game.State.Object(guardian), Traits(game, guardian), game.State.Object(red)));
        Assert.False(Keywords.ProtectedFrom(game.State, game.State.Object(guardian), Traits(game, guardian), game.State.Object(green)));
    }

    [Fact]
    public void OpalTitanIsProtectedFromTheColorsOfTheSpellThatWokeIt()
    {
        // "When an opponent casts a creature spell, if this permanent is an enchantment, it becomes a 4/4 Giant creature with
        // protection from each of that spell's colors." Quick Sliver is green.
        var game = Started();
        var titan = Put(game, Cards.Named("Opal Titan"), 0);
        var sliver = Put(game, Cards.Named("Quick Sliver"), 1, Zone.Hand);
        Flush(game, 1);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == sliver), P1);
        Settle(game);

        Assert.True(Traits(game, titan).IsCreature);
        var green = Put(game, Colored("Green One", "{G}"), 1);
        var red = Put(game, Colored("Red One", "{R}"), 1);
        Assert.True(Keywords.ProtectedFrom(game.State, game.State.Object(titan), Traits(game, titan), game.State.Object(green)));
        Assert.False(Keywords.ProtectedFrom(game.State, game.State.Object(titan), Traits(game, titan), game.State.Object(red)));
    }

    [Fact]
    public void SamiteElderGivesProtectionFromTheChosenPermanentsColors()
    {
        // "{T}: Choose target permanent you control. Creatures you control gain protection from each of that permanent's colors
        // until end of turn." The elder is white, and the only permanent there is to choose.
        var game = Started();
        var elder = Put(game, Cards.Named("Samite Elder"), 0);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == elder), P0);
        Settle(game);

        var white = Put(game, Colored("White One", "{W}"), 1);
        var green = Put(game, Colored("Green One", "{G}"), 1);
        Assert.True(Keywords.ProtectedFrom(game.State, game.State.Object(elder), Traits(game, elder), game.State.Object(white)));
        Assert.False(Keywords.ProtectedFrom(game.State, game.State.Object(elder), Traits(game, elder), game.State.Object(green)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HallOfStormGiantsHasWardWhileItIsAGiant(bool animated)
    {
        // "{5}{U}: Until end of turn, this land becomes a 7/7 blue Giant creature with ward {3}. It's still a land."
        // The opponent's Lightning Bolt, with no {3} to pay, is countered; without ward it deals its 3 damage.
        var game = Started();
        var hall = Put(game, Cards.Named("Hall of Storm Giants"), 0);
        game.Emit(new ManaAdded(P0, Color.Blue, 6));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == hall), P0);
        Settle(game);
        Assert.True(Traits(game, hall).IsCreature);
        if (!animated)
            game.Emit(new TemporaryEffectAdded(new TemporaryEffect(hall, 0, 0, [], null, LosesAbilities: true)));

        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        Mana(game, "{R}", 1);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        Settle(game);

        Assert.Equal(animated ? 0 : 3, game.State.Object(hall).Damage);
    }

    [Fact]
    public void JabarisBannerGivesFlankingThatTriggers()
    {
        // "{1}, {T}: Target creature gains flanking until end of turn."
        var game = Started();
        var banner = Put(game, Cards.Named("Jabari's Banner"), 0);
        var bear = Put(game, Bear(), 0);
        Mana(game, "{1}");
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == banner), P0);
        Settle(game);

        Assert.True(Traits(game, bear).HasKeyword("Flanking"));
        Assert.Contains(Characteristics.AbilitiesOf(game.State, game.State.Object(bear)), x => x is TriggeredAbility { Trigger: CombatEncounterEvent });
    }

    [Theory]
    [InlineData(1, 4)]
    [InlineData(2, 5)]
    public void FumikoHasBushidoXForTheAttackingCreatures(int attackers, int power)
    {
        // "Fumiko has bushido X, where X is the number of attacking creatures." Fumiko is 3/2; blocking, +X/+X.
        var game = Started();
        var fumiko = Put(game, Cards.Named("Fumiko the Lowblood"), 1);
        var bears = Enumerable.Range(0, attackers).Select(i => Put(game, Bear("Bear" + i), 0)).ToImmutableList();
        game.Emit(new AttackersDeclared(P0, bears));
        game.Emit(new BlockersDeclared(P1, [(fumiko, bears[0])]));
        Settle(game);

        Assert.Equal(power, Traits(game, fumiko).Power);
    }

    // ---- Keywords a one-shot effect takes away ----

    static readonly CardDefinition Flier = CardDefinition.From(new CardRules("Flier", "Creature", [new LineRules(0, "flying", [new KeywordLine([new KeywordInstance("Flying")])], [])],
        new CardInfo("{1}{W}", Power: "1", Toughness: "1")));

    [Fact]
    public void CanopyClawsTakesFlyingAwayForTheTurn()
    {
        // "Target creature loses flying until end of turn."
        var game = Started();
        var bird = Put(game, Flier, 1);
        Assert.True(Traits(game, bird).HasKeyword("Flying"));
        Mana(game, "{G}");
        var claws = Put(game, Cards.Named("Canopy Claws"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == claws), P0);
        Settle(game);

        Assert.False(Traits(game, bird).HasKeyword("Flying"));
    }

    [Fact]
    public void XathridSlybladeLosesHexproofWhenItGainsDeathtouch()
    {
        // "{3}{B}: Until end of turn, this creature loses hexproof and gains first strike and deathtouch."
        var game = Started();
        var blade = Put(game, Cards.Named("Xathrid Slyblade"), 0);
        Assert.False(MayTarget(game, "Lightning Bolt", P1, blade));
        Mana(game, "{3}{B}");
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == blade), P0);
        Settle(game);

        Assert.True(Traits(game, blade).HasKeyword("Deathtouch"));
        Assert.True(MayTarget(game, "Lightning Bolt", P1, blade));
    }

    [Fact]
    public void HammerheimTakesEveryLandwalkAway()
    {
        // "{T}: Target creature loses all landwalk abilities until end of turn." Bog Wraith has swampwalk.
        var game = Started();
        var hammerheim = Put(game, Cards.Named("Hammerheim"), 0);
        var wraith = Put(game, Cards.Named("Bog Wraith"), 1);
        Assert.True(Traits(game, wraith).HasKeyword("Swampwalk"));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Last(x => x.Source == hammerheim), P0);
        Settle(game);

        Assert.False(Traits(game, wraith).HasKeyword("Swampwalk"));
    }

    [Theory]
    [InlineData("Dwarven Forge-Chanter", true)]
    [InlineData("Dwarven Forge-Chanter", false)]
    [InlineData("Phyrexian Fleshgorger", true)]
    public void WardThatCostsLifeIsPaidByTheTargetingPlayer(string warded, bool pays)
    {
        // "Ward—Pay 2 life." "Ward—Pay life equal to this creature's power." Paid, the spell resolves and its controller has lost
        // the life; not paid, it's countered.
        var game = Started(second: new EagerAgent(pays));
        var creature = Put(game, Cards.Named(warded), 0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        Mana(game, "{R}", 1);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        Settle(game);

        var chanter = warded == "Dwarven Forge-Chanter";
        Assert.Equal(pays ? 20 - (chanter ? 2 : 7) : 20, game.P1().Life);
        // The 1/3 chanter dies of the bolt; the 7/5 gorger keeps its damage.
        var after = game.State.Object(creature);
        Assert.Equal(pays && chanter ? Zone.Graveyard : Zone.Battlefield, after.Zone);
        if (after.Zone == Zone.Battlefield)
            Assert.Equal(pays ? 3 : 0, after.Damage);
    }
}
