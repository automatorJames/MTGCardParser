using MTGEngine.Agents;
using IR = MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and forty-four: override batch 139 — correctness fixes in cards already counted executable:
/// "that card" after a reveal-until is the card it stopped at, "whenever … this turn" fires each time, a regeneration
/// rider keeps what its ability bound, and the beginning-of-turn history qualifier is accepted only where it's read.
/// </summary>
public sealed class EngineRoundTwoHundredFortyFourTests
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

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    static void Cast(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        Flush(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
    }

    /// <summary>Activates a permanent's ability, the nth (by index) where it has several.</summary>
    static void Activate(Game game, ObjectId source, int nth = 0)
    {
        Flush(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == source).OrderBy(x => x.Index).ElementAt(nth), P0);
        Settle(game);
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    /// <summary>Whether the object was ever moved to the zone.</summary>
    static bool WentTo(Game game, ObjectId id, Zone zone) => game.Log.OfType<ZoneMoved>().Any(x => x.Object == id && x.To == zone);

    // --- Reveal until: "that card" is the card it stopped at ------------------------------------------------------------

    [Fact]
    public void PolymorphPutsOnlyTheCreatureCardOntoTheBattlefield()
    {
        // "Its controller reveals cards from the top of their library until they reveal a creature card. The player puts
        // that card onto the battlefield, then shuffles all other cards revealed this way into their library." The land
        // revealed above the creature card was put onto the battlefield too, and stayed.
        var game = Started();
        var victim = Put(game, Bear("Victim"), 1);
        var found = Put(game, Bear("Found"), 1, Zone.Library);
        var land = Put(game, Cards.Basic("Plains"), 1, Zone.Library);

        Cast(game, Cards.Named("Polymorph"));

        Assert.Equal(Zone.Graveyard, Where(game, victim));
        Assert.Equal(Zone.Battlefield, Where(game, found));
        Assert.Equal(Zone.Library, Where(game, land));
        Assert.False(WentTo(game, land, Zone.Battlefield));
    }

    [Fact]
    public void TransmogrifyNeverPutsTheOtherRevealedCardsOntoTheBattlefield()
    {
        // "That player puts that card onto the battlefield, then shuffles the rest into their library": the land ended in
        // the library, but only after entering the battlefield (and setting off whatever watches for that).
        var game = Started();
        Put(game, Bear("Victim"), 1);
        var found = Put(game, Bear("Found"), 1, Zone.Library);
        var land = Put(game, Cards.Basic("Plains"), 1, Zone.Library);

        Cast(game, Cards.Named("Transmogrify"));

        Assert.Equal(Zone.Battlefield, Where(game, found));
        Assert.Equal(Zone.Library, Where(game, land));
        Assert.False(WentTo(game, land, Zone.Battlefield));
    }

    [Fact]
    public void AvengingDruidPutsTheLandOntoTheBattlefieldAndTheOthersIntoTheGraveyard()
    {
        // "Put that card onto the battlefield and put all other cards revealed this way into your graveyard": the creature
        // cards revealed above the land came onto the battlefield with it and stayed.
        var game = Started();
        var druid = Put(game, Cards.Named("Avenging Druid"), 0);
        var island = Put(game, Cards.Basic("Island"), 0, Zone.Library);
        var first = Put(game, Bear("First"), 0, Zone.Library);
        var second = Put(game, Bear("Second"), 0, Zone.Library);

        game.Emit(new DamageDealt(druid, TargetRef.Of(P1), 1, true));
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, island));
        Assert.Equal(Zone.Graveyard, Where(game, first));
        Assert.Equal(Zone.Graveyard, Where(game, second));
        Assert.False(WentTo(game, first, Zone.Battlefield));
    }

    [Fact]
    public void AjaniValiantProtectorPutsOnlyTheCreatureCardIntoYourHand()
    {
        // "[+1]: Reveal cards … until you reveal a creature card. Put that card into your hand and the rest on the bottom of
        // your library in a random order": the sorcery above it passed through the hand on its way to the bottom.
        var game = Started();
        var ajani = Put(game, Cards.Named("Ajani, Valiant Protector"), 0);
        var found = Put(game, Bear("Found"), 0, Zone.Library);
        var sorcery = Put(game, Cards.Named("Polymorph"), 0, Zone.Library);

        Activate(game, ajani, 1);

        Assert.Equal(Zone.Hand, Where(game, found));
        Assert.Equal(sorcery, game.State.Player(P0).Library[^1]);
        Assert.False(WentTo(game, sorcery, Zone.Hand));
    }

    [Fact]
    public void SacredGuideKeepsTheWhiteCardAndExilesTheRest()
    {
        // "Put that card into your hand and exile all other cards revealed this way": every revealed card went to the hand,
        // and then all of them, the white card too, were exiled.
        var game = Started();
        var guide = Put(game, Cards.Named("Sacred Guide"), 0);
        var white = Put(game, Cards.Named("Paladin of Prahv"), 0, Zone.Library);
        var other = Put(game, Bear("Other"), 0, Zone.Library);

        Activate(game, guide);

        Assert.Equal(Zone.Hand, Where(game, white));
        Assert.Equal(Zone.Exile, Where(game, other));
        Assert.False(WentTo(game, other, Zone.Hand));
    }

    [Fact]
    public void StolenGoodsLetsYouCastOnlyTheNonlandCard()
    {
        // "Target opponent exiles cards from the top of their library until they exile a nonland card. Until end of turn,
        // you may cast that card without paying its mana cost."
        var game = Started();
        var loot = Put(game, Bear("Loot"), 1, Zone.Library);
        var plains = Put(game, Cards.Basic("Plains"), 1, Zone.Library);

        Cast(game, Cards.Named("Stolen Goods"));

        Assert.Equal(Zone.Exile, Where(game, loot));
        Assert.Equal(Zone.Exile, Where(game, plains));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == loot);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<PlayLand>(), x => x.Card == plains);
    }

    [Fact]
    public void BreachingDragonstormCastsTheExiledCard()
    {
        // "Exile cards from the top of your library until you exile a nonland card. You may cast it without paying its mana
        // cost if that spell's mana value is 8 or less. If you don't, put that card into your hand." "It" was this
        // enchantment, and "that spell's mana value" its own, so the card was never cast and every exiled card went to the hand.
        var game = Started();
        var loot = Put(game, Bear("Loot"), 0, Zone.Library);
        var land = Put(game, Cards.Basic("Mountain"), 0, Zone.Library);
        var storm = Put(game, Cards.Named("Breaching Dragonstorm"), 0, Zone.Hand);

        game.MoveToZone(storm, Zone.Battlefield, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, loot));
        Assert.Equal(Zone.Exile, Where(game, land));
    }

    [Fact]
    public void BreachingDragonstormPutsTheCardIntoYourHandIfYouDontCastIt()
    {
        var game = Started(new EagerAgent(false));
        var loot = Put(game, Bear("Loot"), 0, Zone.Library);
        var land = Put(game, Cards.Basic("Mountain"), 0, Zone.Library);
        var storm = Put(game, Cards.Named("Breaching Dragonstorm"), 0, Zone.Hand);

        game.MoveToZone(storm, Zone.Battlefield, P0);
        Settle(game);

        Assert.Equal(Zone.Hand, Where(game, loot));
        Assert.Equal(Zone.Exile, Where(game, land));
    }

    [Fact]
    public void LukkaComparesWithTheExiledCreaturesManaValue()
    {
        // "[−2]: Exile target creature you control, then reveal cards from the top of your library until you reveal a
        // creature card with greater mana value": greater than the exiled creature's, where it compared with Lukka's own.
        var game = Started();
        var lukka = Put(game, Cards.Named("Lukka, Coppercoat Outcast"), 0);
        var tiny = Put(game, Cards.Vanilla("Tiny", "{G}", 1, 1), 0);
        var mid = Put(game, Cards.Vanilla("Mid", "{1}{G}", 2, 2), 0, Zone.Library);
        var small = Put(game, Cards.Vanilla("Small", "{G}", 1, 1), 0, Zone.Library);

        Activate(game, lukka, 1);

        Assert.Equal(Zone.Exile, Where(game, tiny));
        Assert.Equal(Zone.Battlefield, Where(game, mid));
        Assert.Equal(small, game.State.Player(P0).Library[^1]);
    }

    [Fact]
    public void KethekPutsTheRevealedCardOntoTheBattlefieldNotTheSacrificedOne()
    {
        // "You may sacrifice another creature. If you do, reveal cards … until you reveal a nonlegendary creature card with
        // lesser mana value, put it onto the battlefield, then put the rest on the bottom": "it" was the sacrificed
        // creature, back from the graveyard, and "lesser" was less than Kethek's mana value.
        var game = Started();
        Put(game, Cards.Named("Kethek, Crucible Goliath"), 0);
        var fodder = Put(game, Cards.Vanilla("Fodder", "{2}{G}", 3, 3), 0);
        var small = Put(game, Cards.Vanilla("Small", "{G}", 1, 1), 0, Zone.Library);
        var same = Put(game, Cards.Vanilla("Same", "{2}{G}", 3, 3), 0, Zone.Library);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, fodder));
        Assert.Equal(Zone.Battlefield, Where(game, small));
        Assert.Equal(Zone.Library, Where(game, same));
    }

    // --- "Whenever … this turn" fires each time -------------------------------------------------------------------------

    [Fact]
    public void PaladinOfPrahvsForecastGainsLifeEachTimeTheCreatureDealsDamage()
    {
        // "Forecast — {1}{w}, reveal this card from your hand: whenever target creature deals damage this turn, you gain
        // that much life." The delayed trigger fired once and was gone.
        var game = Started();
        var paladin = Put(game, Cards.Named("Paladin of Prahv"), 0, Zone.Hand);
        var bear = Put(game, Bear(), 0);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Activate(game, paladin);
        var other = Put(game, Bear("Other"), 1);
        var life = Life(game, P0);

        game.Emit(new DamageDealt(bear, TargetRef.Of(P1), 2, true));
        Settle(game);
        Assert.Equal(life + 2, Life(game, P0));

        game.Emit(new DamageDealt(bear, TargetRef.Of(P1), 3, true));
        Settle(game);
        Assert.Equal(life + 5, Life(game, P0));

        // Another creature's damage isn't the target's (the event alone changes no life total).
        game.Emit(new DamageDealt(other, TargetRef.Of(P1), 1, true));
        Settle(game);
        Assert.Equal(life + 5, Life(game, P0));
    }

    [Fact]
    public void BasriDevotedPaladinCountersEveryAttackingCreature()
    {
        // "[−1]: Whenever a creature attacks this turn, put a +1/+1 counter on it." A bare delayed trigger fired once, and a
        // lasting one once for the whole declaration: one of the two attackers got a counter.
        var game = Started();
        var basri = Put(game, Cards.Named("Basri, Devoted Paladin"), 0);
        var first = Put(game, Bear("First"), 0);
        var second = Put(game, Bear("Second"), 0);
        var home = Put(game, Bear("Home"), 0);

        Activate(game, basri, 1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [first, second]));
        Settle(game);

        Assert.Equal(1, game.State.Object(first).CountersOf("+1/+1"));
        Assert.Equal(1, game.State.Object(second).CountersOf("+1/+1"));
        Assert.Equal(0, game.State.Object(home).CountersOf("+1/+1"));
    }

    // --- A regeneration rider keeps what its ability bound --------------------------------------------------------------

    [Fact]
    public void SoldeviSentrysOpponentMayDrawWhenItRegenerates()
    {
        // "{1}: Choose target opponent. Regenerate this creature. When it regenerates this way, that player may draw a card."
        // The rider named a bound player, so it wasn't set up at all.
        var game = Started(second: new EagerAgent(true));
        var sentry = Put(game, Cards.Named("Soldevi Sentry"), 0);
        Activate(game, sentry);
        var (mine, theirs) = (Hand(game, P0), Hand(game, P1));

        game.Destroy(sentry);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, sentry));
        Assert.Equal(theirs + 1, Hand(game, P1));
        Assert.Equal(mine, Hand(game, P0));
    }

    [Fact]
    public void SoldeviSentrysOpponentDrawsNothingWithoutARegeneration()
    {
        var game = Started(second: new EagerAgent(true));
        var sentry = Put(game, Cards.Named("Soldevi Sentry"), 0);
        Activate(game, sentry);
        var theirs = Hand(game, P1);

        Settle(game);

        Assert.Equal(theirs, Hand(game, P1));
    }

    [Fact]
    public void SoldeviSentrysOpponentMayDecline()
    {
        var game = Started();
        var sentry = Put(game, Cards.Named("Soldevi Sentry"), 0);
        Activate(game, sentry);
        var theirs = Hand(game, P1);

        game.Destroy(sentry);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, sentry));
        Assert.Equal(theirs, Hand(game, P1));
    }

    // --- The report ----------------------------------------------------------------------------------------------------

    [Fact]
    public void TheBeginningOfTurnQualifierIsAcceptedOnlyWhereItIsCounted()
    {
        // "The number of untapped lands they controlled at the beginning of this turn" is read (Quantities CountOf);
        // "destroy all lands they controlled at the beginning of this turn" would destroy every land.
        var counted = new InterpretReport();
        counted.Add(Cards.Rules("Power Surge"));
        Assert.Empty(counted.Blocked);

        var loose = new InterpretReport();
        var filter = new IR.ObjectFilter(Kinds: [new IR.Term("Land", "CardType")], Qualifiers: [new IR.Qualifier("AtBeginningOfTurn", Vocabulary: "History")]);
        var line = new IR.LineRules(0, "destroy all lands they controlled at the beginning of this turn.", [new IR.SpellAbility(new IR.Destroy(new IR.ObjectSelector(IR.Quantifier.All, filter)))], []);
        loose.Add(new IR.CardRules("Test Ruin", "Sorcery", [line]));
        var blocked = Assert.Single(loose.Blocked);
        Assert.Contains("Qualifier[History.AtBeginningOfTurn]", blocked.Blockers);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in Fixed)
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }

    /// <summary>The cards this round's overrides correct.</summary>
    static readonly string[] Fixed =
    [
        "Ajani, Valiant Protector", "Avenging Druid", "Blessed Reincarnation", "Demonic Consultation", "Divining Witch", "Erratic Explosion",
        "Erratic Mutation", "Evolutionary Leap", "Foster", "Gamekeeper", "Goblin Machinist", "Hermit Druid", "Jalira, Master Polymorphist",
        "Madcap Experiment", "Nicol Bolas, God-Pharaoh", "Oath of Druids", "Polymorph", "Proteus Staff", "Recross the Paths", "Riptide Shapeshifter",
        "Sacred Guide", "Shape Anew", "Spellshift", "Stolen Goods", "Tezzeret, Master of Metal", "Thicket Elemental", "Undying Flames", "Identity Echo",
        "The Regalia", "Esika, God of the Tree // The Prismatic Bridge", "Jodah, the Unifier", "Bre of Clan Stoutarm", "Territorial Bruntar", "Lukka, Coppercoat Outcast",
        "Vivien, Nature's Avenger", "Nissa, Resurgent Animist", "Clifftop Lookout", "Dreamshaper Shaman", "Page, Loose Leaf", "Breaching Dragonstorm",
        "Transmogrify", "Raph & Mikey, Troublemakers", "Spinner of Souls", "House Cartographer",
        "Paladin of Prahv", "The Raven's Warning", "Warhost's Frenzy", "The Bloodsky Massacre", "Ruinous Waterbending", "Harald Unites the Elves",
        "The Last Ronin", "Flitterwing Nuisance", "Basri Ket", "Basri, Devoted Paladin", "Jace, Cunning Castaway", "Thunder of Unity",
        "Kethek, Crucible Goliath", "Soldevi Sentry", "Power Surge",
    ];
}
