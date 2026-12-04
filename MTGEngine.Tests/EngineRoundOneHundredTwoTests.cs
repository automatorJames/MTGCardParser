using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and two: abilities that work from the hand or the graveyard. "{1}{b}: return this card from
/// your graveyard to the battlefield", "exile this card from your graveyard: …", "discard this card: …", "exile this card
/// from your hand: add {g}", forecast, and "as long as this card is in your graveyard" work where they say and nowhere else.
/// </summary>
public sealed class EngineRoundOneHundredTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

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

    static Game Started(string land = "Swamp", int lands = 0)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    static bool Offers(Game game, PlayerId player, ObjectId source) => game.LegalActions(player).Any(x => x is ActivateAbility activate && activate.Source == source);

    static void Activate(Game game, PlayerId player, ObjectId source)
    {
        game.Take(game.LegalActions(player).First(x => x is ActivateAbility activate && activate.Source == source), player);
        game.ResolveStack();
    }

    [Fact]
    public void ReassemblingSkeletonReturnsFromTheGraveyardAndOnlyFromThere()
    {
        // "{1}{b}: return this card from your graveyard to the battlefield tapped."
        var game = Started(lands: 2);
        var onBattlefield = Put(game, Cards.Named("Reassembling Skeleton"), 0);
        var inHand = Put(game, Cards.Named("Reassembling Skeleton"), 0, Zone.Hand);
        var skeleton = Put(game, Cards.Named("Reassembling Skeleton"), 0, Zone.Graveyard);
        Assert.False(Offers(game, P0, onBattlefield));
        Assert.False(Offers(game, P0, inHand));
        Activate(game, P0, skeleton);
        Assert.Equal(Zone.Battlefield, game.State.Object(skeleton).Zone);
        Assert.True(game.State.Object(skeleton).Tapped);
    }

    [Fact]
    public void DauntlessCatharIsExiledFromTheGraveyardForASpirit()
    {
        // "{1}{w}, exile this card from your graveyard: create a 1/1 white spirit creature token with flying. activate only as a sorcery."
        var game = Started(land: "Plains", lands: 2);
        var onBattlefield = Put(game, Cards.Named("Dauntless Cathar"), 0);
        var cathar = Put(game, Cards.Named("Dauntless Cathar"), 0, Zone.Graveyard);
        Assert.False(Offers(game, P0, onBattlefield));
        Activate(game, P0, cathar);
        Assert.Equal(Zone.Exile, game.State.Object(cathar).Zone);
        Assert.Contains(game.BattlefieldOf(0), x => x.IsToken && x.Card.Subtypes.Contains("Spirit"));
        Assert.Equal(Zone.Battlefield, game.State.Object(onBattlefield).Zone);
    }

    [Fact]
    public void ElvishSpiritGuideIsExiledFromTheHandForMana()
    {
        // "Exile this card from your hand: add {g}."
        var game = Started();
        var onBattlefield = Put(game, Cards.Named("Elvish Spirit Guide"), 0);
        var guide = Put(game, Cards.Named("Elvish Spirit Guide"), 0, Zone.Hand);
        Assert.False(Offers(game, P0, onBattlefield));
        Activate(game, P0, guide);
        Assert.Equal(Zone.Exile, game.State.Object(guide).Zone);
        Assert.Equal(1, game.P0().Pool.Total);
    }

    [Fact]
    public void FaerieMacabreIsDiscardedFromTheHandAndThatIsNotCycling()
    {
        // "Discard this card: exile up to two target cards from graveyards."
        var game = Started();
        var onBattlefield = Put(game, Cards.Named("Faerie Macabre"), 0);
        var macabre = Put(game, Cards.Named("Faerie Macabre"), 0, Zone.Hand);
        Put(game, Cards.Basic("Plains"), 1, Zone.Graveyard);
        // Stabilizer: "players can't cycle cards."
        Put(game, Cards.Named("Stabilizer"), 1);
        Assert.False(Offers(game, P0, onBattlefield));
        Activate(game, P0, macabre);
        Assert.Equal(Zone.Graveyard, game.State.Object(macabre).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(onBattlefield).Zone);
    }

    [Fact]
    public void EternalDragonReturnsOnlyDuringItsOwnersUpkeep()
    {
        // "{3}{w}{w}: return this card from your graveyard to your hand. activate only during your upkeep."
        var game = Started(land: "Plains", lands: 5);
        var dragon = Put(game, Cards.Named("Eternal Dragon"), 0, Zone.Graveyard);
        Assert.False(Offers(game, P0, dragon));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Activate(game, P0, dragon);
        Assert.Equal(Zone.Hand, game.State.Object(dragon).Zone);
    }

    [Fact]
    public void PrideOfTheCloudsForecastsOnceEachUpkeepFromTheHand()
    {
        // "Forecast — {2}{w}{u}, reveal this creature from your hand: create a 1/1 white and blue bird creature token with flying. (activate only during your upkeep and only once each turn.)"
        var game = Started(land: "Plains", lands: 4);
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Island"), 0);
        var pride = Put(game, Cards.Named("Pride of the Clouds"), 0, Zone.Hand);
        Assert.False(Offers(game, P0, pride));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Activate(game, P0, pride);
        Assert.Equal(Zone.Hand, game.State.Object(pride).Zone);
        Assert.Contains(game.BattlefieldOf(0), x => x.IsToken && x.Card.Subtypes.Contains("Bird"));
        Assert.False(Offers(game, P0, pride));
    }

    [Fact]
    public void BloodsoakedChampionReturnsOnlyIfItsOwnerAttacked()
    {
        // "Raid — {1}{b}: return this card from your graveyard to the battlefield. activate only if you attacked this turn."
        var game = Started(lands: 2);
        var champion = Put(game, Cards.Named("Bloodsoaked Champion"), 0, Zone.Graveyard);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        Assert.False(Offers(game, P0, champion));
        game.Emit(new AttackersDeclared(P0, [bear]));
        Activate(game, P0, champion);
        Assert.Equal(Zone.Battlefield, game.State.Object(champion).Zone);
    }

    [Fact]
    public void APowerUpAbilityIsActivatedOnceAndCostsLessTheTurnItsCreatureEnters()
    {
        // Brave Brawler ({1}{w}): "power-up — {4}{w}: put two +1/+1 counters on this creature. (activate each power-up ability only once. reduce the cost by its mana cost if it entered this turn.)"
        var game = Started(land: "Plains", lands: 3);
        var brawler = Put(game, Cards.Named("Brave Brawler"), 0);
        Activate(game, P0, brawler);
        Assert.Equal(2, game.State.Object(brawler).CountersOf("+1/+1"));
        Assert.Equal(3, game.BattlefieldOf(0).Count(x => x.Tapped));
        foreach (var land in game.BattlefieldOf(0).Where(x => x.Tapped).ToList())
            game.Emit(new Untapped(land.Id));
        Assert.False(Offers(game, P0, brawler));

        // A turn later it costs all of {4}{w}.
        var later = Started(land: "Plains", lands: 4);
        var waited = Put(later, Cards.Named("Brave Brawler"), 0);
        later.Emit(new TurnBegan(later.State.Turn + 2, P0));
        later.Emit(new StepBegan(Step.Main1, P0));
        Assert.False(Offers(later, P0, waited));
        Put(later, Cards.Basic("Plains"), 0);
        Assert.True(Offers(later, P0, waited));

        // Hulk, Gamma Goliath: "power-up abilities of other creatures you control cost {3} less to activate."
        Put(later, Cards.Named("Hulk, Gamma Goliath"), 0);
        Activate(later, P0, waited);
        Assert.Equal(2, later.BattlefieldOf(0).Count(x => x.Tapped));
        var report = new InterpretReport();
        report.Add(Cards.Rules("Hulk, Gamma Goliath"));
        Assert.Empty(report.Blocked);
    }

    [Fact]
    public void GloryIsActivatedOnlyFromTheGraveyard()
    {
        // "{2}{w}: choose a color. creatures you control gain protection from the chosen color until end of turn. activate only if this card is in your graveyard."
        var game = Started(land: "Plains", lands: 3);
        var onBattlefield = Put(game, Cards.Named("Glory"), 0);
        var glory = Put(game, Cards.Named("Glory"), 0, Zone.Graveyard);
        Assert.False(Offers(game, P0, onBattlefield));
        Assert.True(Offers(game, P0, glory));
    }

    [Fact]
    public void AngerGivesHasteFromTheGraveyardWithAMountain()
    {
        // "As long as this card is in your graveyard and you control a mountain, creatures you control have haste."
        var game = Started();
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var theirs = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        Put(game, Cards.Named("Anger"), 0, Zone.Graveyard);
        Assert.False(Characteristics.Of(game.State, game.State.Object(bear)).HasKeyword("Haste"));
        Put(game, Cards.Basic("Mountain"), 0);
        Assert.True(Characteristics.Of(game.State, game.State.Object(bear)).HasKeyword("Haste"));
        Assert.False(Characteristics.Of(game.State, game.State.Object(theirs)).HasKeyword("Haste"));

        // Riftstone Portal: "as long as this card is in your graveyard, lands you control have '{t}: add {g} or {w}.'"
        var portal = Started(lands: 1);
        var swamp = portal.BattlefieldOf(0).Single().Id;
        var before = Characteristics.AbilitiesOf(portal.State, portal.State.Object(swamp)).Count;
        Put(portal, Cards.Named("Riftstone Portal"), 0, Zone.Graveyard);
        Assert.Equal(before + 1, Characteristics.AbilitiesOf(portal.State, portal.State.Object(swamp)).Count);
    }
}
