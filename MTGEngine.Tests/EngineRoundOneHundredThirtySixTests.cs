namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and thirty-six: whether a permanent escaped, a player losing their unspent mana, a number
/// the spell a trigger is about has, the creature that died, a spell its caster doesn't own, opponents counted by the
/// size of their hands, a copy that keeps the copier's name, an emblem with two abilities, an ability any player may
/// activate, cards put into a graveyard "this way", and a legend named by the first part of its name.
/// </summary>
public sealed class EngineRoundOneHundredThirtySixTests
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
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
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

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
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

    static bool Offered(Game game, ObjectId source, PlayerId? to = null) => game.LegalActions(to ?? P0).OfType<ActivateAbility>().Any(x => x.Source == source);

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static Zone ZoneOf(Game game, ObjectId id) => game.State.Object(id).Zone;

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    static IEnumerable<GameObject> Tokens(Game game, string name) => game.State.Battlefield.Where(x => x.IsToken && x.Card.Name == name);

    /// <summary>So many cards put into a player's hand (the game starts with none dealt).</summary>
    static void HandOf(Game game, PlayerId player, int cards)
    {
        for (var i = 0; i < cards; i++)
            Put(game, Cub, player.Value, Zone.Hand);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void KroxaIsSacrificedUnlessItEscaped(bool escaped)
    {
        // "When Kroxa enters, sacrifice it unless it escaped." "Escape—{B}{B}{R}{R}, Exile five other cards from your graveyard."
        var game = Started();
        Lands(game, "Swamp", 2);
        Lands(game, "Mountain", 2);
        var kroxa = Put(game, Cards.Named("Kroxa, Titan of Death's Hunger"), 0, escaped ? Zone.Graveyard : Zone.Hand);
        if (escaped)
            for (var i = 0; i < 5; i++)
                Put(game, Cub, 0, Zone.Graveyard);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == kroxa), P0);
        Settle(game);
        Assert.Equal(escaped ? Zone.Battlefield : Zone.Graveyard, ZoneOf(game, kroxa));
    }

    [Fact]
    public void CelestialKirinDestroysPermanentsWithTheSpellsManaValue()
    {
        // "Whenever you cast a Spirit or Arcane spell, destroy all permanents with that spell's mana value."
        var game = Started();
        Lands(game, "Plains", 2);
        var kirin = Put(game, Cards.Named("Celestial Kirin"), 0);
        var ox = Put(game, Ox, 1);
        var cub = Put(game, Cub, 1);
        var ghost = Cast(game, Cards.Vanilla("Ghost", "{1}{W}", 1, 1, "Spirit"));
        Assert.Equal(Zone.Graveyard, ZoneOf(game, ox));
        Assert.Equal(Zone.Battlefield, ZoneOf(game, cub));
        Assert.Equal(Zone.Battlefield, ZoneOf(game, kirin));
        Assert.Equal(Zone.Battlefield, ZoneOf(game, ghost));
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Card.IsLand && x.Controller == P0));
    }

    [Fact]
    public void DeathsPresenceGivesCountersForThePowerOfTheCreatureThatDied()
    {
        // "Whenever a creature you control dies, put X +1/+1 counters on target creature you control, where X is the power of the creature that died."
        var game = Started();
        Put(game, Cards.Named("Death's Presence"), 0);
        var cub = Put(game, Cub, 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{2}{G}", 3, 3), 0);
        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        game.DealDamage(cub, TargetRef.Of(bear), 9, false);
        Settle(game);
        Assert.Equal(Zone.Graveyard, ZoneOf(game, bear));
        Assert.Equal(4, game.State.Object(cub).CountersOf("+1/+1"));
    }

    [Fact]
    public void ManaShortTapsTheLandsAndEmptiesThePool()
    {
        // "Tap all lands target player controls and that player loses all unspent mana."
        var game = Started();
        Lands(game, "Island", 3);
        var theirs = Lands(game, "Plains", 2, 1);
        game.Emit(new ManaAdded(P1, Color.White, 2));
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        Assert.Equal(2, game.State.Player(P1).Pool.Total);
        Cast(game, Cards.Named("Mana Short"));
        Assert.All(theirs, x => Assert.True(game.State.Object(x).Tapped));
        Assert.Equal(0, game.State.Player(P1).Pool.Total);
    }

    [Fact]
    public void NitaCountsASpellYouDontOwn()
    {
        // "Whenever you cast a spell you don't own, put a +1/+1 counter on each creature you control."
        // "{2}, Sacrifice another creature: Exile target instant or sorcery card from an opponent's graveyard. You may cast it this turn …"
        var game = Started();
        Lands(game, "Mountain", 3);
        Lands(game, "Forest", 1);
        var nita = Put(game, Cards.Named("Nita, Forum Conciliator"), 0);
        Put(game, Cub, 0);
        var shock = Put(game, Cards.Named("Shock"), 1, Zone.Graveyard);
        Cast(game, Cub);
        Assert.Equal(0, game.State.Object(nita).CountersOf("+1/+1"));
        Activate(game, nita);
        Assert.Equal(Zone.Exile, ZoneOf(game, shock));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == shock), P0);
        Settle(game);
        Assert.Equal(1, game.State.Object(nita).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData(6, 1)]
    [InlineData(7, 0)]
    public void WojekInvestigatorCountsOpponentsWithMoreCardsInHand(int mine, int clues)
    {
        // "At the beginning of your upkeep, investigate once for each opponent who has more cards in hand than you."
        var game = Started();
        Put(game, Cards.Named("Wojek Investigator"), 0);
        HandOf(game, P0, mine);
        HandOf(game, P1, 7);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(clues, Tokens(game, "Clue").Count());
    }

    [Fact]
    public void WindfallDrawsTheGreatestNumberDiscarded()
    {
        // "Each player discards their hand, then draws cards equal to the greatest number of cards a player discarded this way."
        var game = Started();
        Lands(game, "Island", 3);
        HandOf(game, P0, 2);
        HandOf(game, P1, 5);
        Cast(game, Cards.Named("Windfall"));
        Assert.Equal(5, game.State.Player(P0).Hand.Count);
        Assert.Equal(5, game.State.Player(P1).Hand.Count);
        Assert.Equal(5, game.State.Player(P1).Graveyard.Count);
    }

    [Fact]
    public void ChameleonKeepsHisNameAsACopy()
    {
        // "You may have Chameleon enter as a copy of a creature you control, except his name is Chameleon, Master of Disguise."
        var game = Started();
        Put(game, Ox, 0);
        var chameleon = Put(game, Cards.Named("Chameleon, Master of Disguise"), 0);
        Settle(game);
        Assert.Equal("Chameleon, Master of Disguise", game.State.Object(chameleon).Card.Name);
        Assert.Equal(2, Traits(game, chameleon).Power);
        Assert.Equal(4, Traits(game, chameleon).Toughness);
    }

    [Fact]
    public void SarkhanBecomesTheDragonButKeepsHisNameAndIsLegendary()
    {
        // "Whenever a Dragon you control enters, you may have Sarkhan become a copy of it until end of turn, except its name is Sarkhan, Soul Aflame and it's legendary in addition to its other types."
        var game = Started();
        var sarkhan = Put(game, Cards.Named("Sarkhan, Soul Aflame"), 0);
        Put(game, Cards.Vanilla("Drake", "{4}{R}", 5, 6, "Dragon"), 0);
        Settle(game);
        Assert.Equal("Sarkhan, Soul Aflame", game.State.Object(sarkhan).Card.Name);
        Assert.Equal(5, Traits(game, sarkhan).Power);
        Assert.Contains("Dragon", Traits(game, sarkhan).Subtypes);
        Assert.Contains("Legendary", Traits(game, sarkhan).Supertypes);
    }

    [Fact]
    public void AnyPlayerMayActivateScandalmongerAsASorcery()
    {
        // "{2}: Target player discards a card. Any player may activate this ability but only as a sorcery."
        var game = Started();
        Lands(game, "Swamp", 2);
        Lands(game, "Plains", 2, 1);
        var scandalmonger = Put(game, Cards.Named("Scandalmonger"), 0);
        Assert.True(Offered(game, scandalmonger));
        Assert.False(Offered(game, scandalmonger, P1));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Assert.False(Offered(game, scandalmonger));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Assert.True(Offered(game, scandalmonger, P1));
    }

    [Theory]
    [InlineData(2, false, true)]
    [InlineData(2, true, false)]
    [InlineData(4, true, true)]
    public void SuppressionFieldMakesAbilitiesCostTwoMore(int lands, bool field, bool offered)
    {
        // "Activated abilities cost {2} more to activate unless they're mana abilities."
        var game = Started();
        Lands(game, "Swamp", lands);
        var scandalmonger = Put(game, Cards.Named("Scandalmonger"), 0);
        if (field)
            Put(game, Cards.Named("Suppression Field"), 1);
        Assert.Equal(offered, Offered(game, scandalmonger));
    }

    [Fact]
    public void SorinReturnsWhatHeDestroyedUnderYourControl()
    {
        // "[−6]: Destroy up to three target creatures and/or other planeswalkers. Return each card put into a graveyard this way to the battlefield under your control."
        var game = Started();
        var sorin = Put(game, Cards.Named("Sorin, Lord of Innistrad"), 0);
        game.Emit(new CountersChanged(sorin, "loyalty", 3));
        var theirs = new[] { Put(game, Ox, 1), Put(game, Cub, 1), Put(game, Cub, 1) };
        Activate(game, sorin, "[-6]");
        Assert.All(theirs, x => Assert.Equal(Zone.Battlefield, ZoneOf(game, x)));
        Assert.All(theirs, x => Assert.Equal(P0, game.State.Object(x).Controller));
        Assert.All(theirs, x => Assert.Equal(1, game.State.Object(x).ZoneChangeCount > 1 ? 1 : 0));
    }

    [Fact]
    public void ZeroPointBalladReturnsOneOfTheCreaturesItDestroyed()
    {
        // "Destroy all creatures with toughness X or less. You lose X life. If X is 6 or more, return a creature card put into a graveyard this way to the battlefield under your control."
        var game = Started();
        Lands(game, "Swamp", 7);
        var ox = Put(game, Ox, 1);
        var giant = Put(game, Cards.Vanilla("Giant", "{5}{G}", 7, 7), 1);
        Cast(game, Cards.Named("Zero Point Ballad"));
        Assert.Equal(14, game.State.Player(P0).Life);
        Assert.Equal(Zone.Battlefield, ZoneOf(game, giant));
        Assert.Equal(Zone.Battlefield, ZoneOf(game, ox));
        Assert.Equal(P0, game.State.Object(ox).Controller);
    }

    [Fact]
    public void TamiyosEmblemHasBothAbilities()
    {
        // "[−8]: You get an emblem with 'You have no maximum hand size' and 'Whenever a card is put into your graveyard from anywhere, you may return it to your hand.'"
        var game = Started();
        var tamiyo = Put(game, Cards.Named("Tamiyo, the Moon Sage"), 0);
        game.Emit(new CountersChanged(tamiyo, "loyalty", 4));
        Activate(game, tamiyo, "[-8]");
        Assert.Equal(2, game.State.Emblems.Count());
        var cub = Put(game, Cub, 0);
        game.DealDamage(tamiyo, TargetRef.Of(cub), 3, false);
        Settle(game);
        Assert.Equal(Zone.Hand, ZoneOf(game, cub));
    }

    [Fact]
    public void TyvarNamedByHisFirstNameIsTyvarHimself()
    {
        // "Tap another untapped creature you control: Tyvar gains indestructible until end of turn. Tap it."
        var game = Started();
        var tyvar = Put(game, Cards.Named("Tyvar, the Pummeler"), 0);
        Put(game, Cub, 0);
        Assert.False(Traits(game, tyvar).HasKeyword("Indestructible"));
        Activate(game, tyvar);
        Assert.True(Traits(game, tyvar).HasKeyword("Indestructible"));
        Assert.True(game.State.Object(tyvar).Tapped);
    }

    [Fact]
    public void KothNamedByHisFirstNameDealsTheDamage()
    {
        // "Landfall — Whenever a land you control enters, Koth deals 1 damage to each opponent. If that land is a Mountain, add {R}."
        var game = Started();
        Put(game, Cards.Named("Koth, the Geomancer"), 0);
        Put(game, Cards.Basic("Mountain"), 0);
        Settle(game);
        Assert.Equal(19, game.State.Player(P1).Life);
    }

    [Fact]
    public void ChandraNamedByHerFirstNameDealsTheDamage()
    {
        // "{T}: Chandra deals 1 damage to target player or planeswalker."
        var game = Started();
        var chandra = Put(game, Cards.Named("Chandra, Fire of Kaladesh // Chandra, Roaring Flame"), 0);
        Activate(game, chandra);
        Assert.Equal(19, game.State.Player(P1).Life);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Kroxa, Titan of Death's Hunger", "Celestial Kirin", "Skyfire Kirin", "Death's Presence", "Mana Short", "Worldpurge", "Nita, Forum Conciliator", "Wojek Investigator",
                     "Bandit's Talent", "Windfall", "Jace's Archivist", "Chameleon, Master of Disguise", "Sarkhan, Soul Aflame", "Scandalmonger", "Task Mage Assembly", "Suppression Field",
                     "Sorin, Lord of Innistrad", "Zero Point Ballad", "Starfall Invocation", "Tamiyo, the Moon Sage", "Nyx Lotus", "Flesh // Blood", "Tyvar, the Pummeler", "Koth, the Geomancer", "Whispering Madness",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
