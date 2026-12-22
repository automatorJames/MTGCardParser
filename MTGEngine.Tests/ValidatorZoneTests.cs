using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Cards about libraries, graveyards, exile and searching that counted as playable and were wrong, found by comparing the overrides with the grammar.</summary>
public sealed class ValidatorZoneTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>Takes the most of everything offered, what has a name it wants first, and says yes; keeps what it was asked.</summary>
    sealed class Asked(bool yes = true, params string[] wants) : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public List<Decision> Seen { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Seen.Add(decision);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => x.IsObject && wants.Contains(state.Object(x.Object.Value).Card.Name) || x.IsPlayer && x.Player != targets.Player ? 0 : 1).Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                _ => _rest.Decide(state, decision),
            };
        }
    }

    static CardDefinition Creature(string name, int value, int power = 2, int toughness = 2, string type = "Bear") => Cards.Vanilla(name, $"{{{value}}}", power, toughness, type);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static ObjectId[] OnTop(Game game, PlayerId of, params CardDefinition[] cards)
    {
        var ids = cards.Select(x => Put(game, x, of, Zone.Library)).ToArray();
        game.Emit(new LibraryShuffled(of, game.State.Player(of).Library.RemoveRange(ids).InsertRange(0, ids)));
        return ids;
    }

    static Game Start(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), first ?? new Asked(), second ?? new Asked(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Begin(Game game, Step step, PlayerId? whose = null)
    {
        game.Emit(new StepBegan(step, whose ?? P0));
        Settle(game);
    }

    static void Mana(Game game, int each, PlayerId? of = null)
    {
        foreach (var color in new[] { Color.White, Color.Blue, Color.Black, Color.Red, Color.Green })
            game.Emit(new ManaAdded(of ?? P0, color, each));
    }

    static ObjectId Cast(Game game, CardDefinition spell)
    {
        var card = Put(game, spell, P0, Zone.Hand);
        Mana(game, 4);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
        return card;
    }

    static void Activate(Game game, ObjectId source, string says = "", int mana = 4)
    {
        if (mana > 0)
            Mana(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source && x.Text.Contains(says, StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
    }

    static void Hit(Game game, ObjectId source, int amount)
    {
        game.DealDamage(source, TargetRef.Of(P1), amount, true);
        Settle(game);
    }

    static void Attack(Game game, params ObjectId[] attackers)
    {
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(P1))));
        Settle(game);
    }

    static void Dies(Game game, ObjectId id)
    {
        game.MoveToZone(id, Zone.Graveyard);
        Settle(game);
    }

    const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;

    static bool CanBlock(Game game, ObjectId attacker, ObjectId by)
    {
        var (a, b) = (game.State.Object(attacker), game.State.Object(by));
        return (bool)typeof(Game).GetMethod("RulesAllowBlock", Hidden).Invoke(game, [Traits(game, by), b, Traits(game, attacker), a]);
    }

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static Zone In(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Life(Game game, PlayerId of) => game.State.Player(of).Life;

    static int Hand(Game game, PlayerId of) => game.State.Player(of).Hand.Count;

    static List<GameObject> Tokens(Game game) => game.State.Battlefield.Where(x => x.IsToken).ToList();

    // --- Whose search it is -------------------------------------------------------------------------------------------

    [Fact]
    public void ExtractIsYourSearchAndNotTheirs()
    {
        // "Search target player's library for a card and exile it": Ob Nixilis, "whenever an opponent searches their library, … loses 10 life", isn't about it.
        var you = new Asked(wants: "Swine");
        var game = Start(you);
        Put(game, Cards.Named("Ob Nixilis, Unshackled"), P0);
        var swine = OnTop(game, P1, Creature("Swine", 3))[0];

        Cast(game, Cards.Named("Extract"));

        Assert.Equal(Zone.Exile, In(game, swine));
        Assert.Equal(20, Life(game, P1));
    }

    [Fact]
    public void WhoeverFertilidTargetsChoosesTheirLand()
    {
        // "Target player searches their library for a basic land card …": they choose it, and it is their search.
        var (you, they) = (new Asked(), new Asked());
        var game = Start(you, they);
        Put(game, Cards.Named("Ob Nixilis, Unshackled"), P0);
        Put(game, Creature("Swine", 3), P1);

        Cast(game, Cards.Named("Fertilid's Favor"));

        Assert.DoesNotContain(you.Seen, x => x is ChooseTargets { Prompt: "Search: choose cards" });
        Assert.Contains(they.Seen, x => x is ChooseTargets { Prompt: "Search: choose cards" });
        Assert.Contains(game.State.Battlefield, x => x.Card.Name == "Plains" && x.Controller == P1 && x.Tapped);
        Assert.Equal(10, Life(game, P1));
    }

    [Fact]
    public void VarragothPutsTheCardOnTop()
    {
        // The opponent is the target here, and it's they who search and choose.
        var game = Start(second: new Asked(wants: "Swine"));
        var varragoth = Put(game, Cards.Named("Varragoth, Bloodsky Sire"), P0);
        var swine = Put(game, Creature("Swine", 3), P1, Zone.Library);
        Attack(game, varragoth);

        Activate(game, varragoth, "search");

        Assert.Equal(swine, game.State.Player(P1).Library[0]);
        Assert.DoesNotContain(swine, game.State.Player(P1).Hand);
    }

    // --- "From among them" --------------------------------------------------------------------------------------------

    static CardDefinition Artifact(string name, int value, string subtype = null) =>
        Cards.Vanilla(name, $"{{{value}}}", 0, 0, subtype ?? "Bear") with { Types = ["Artifact"], Subtypes = subtype is null ? [] : [subtype] };

    [Fact]
    public void NessianGameWardenTakesACreatureItLookedAt()
    {
        var game = Start();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Forest"), P0);
        var bear = OnTop(game, P0, Creature("Swine", 2))[0];

        Put(game, Cards.Named("Nessian Game Warden"), P0);
        Settle(game);

        Assert.Equal(Zone.Hand, In(game, bear));
    }

    [Fact]
    public void SeismicSenseTakesACardItLookedAt()
    {
        var game = Start();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Forest"), P0);
        var bear = OnTop(game, P0, Creature("Swine", 2))[0];

        Cast(game, Cards.Named("Seismic Sense"));

        Assert.Equal(Zone.Hand, In(game, bear));
        Assert.Equal(3, game.State.Battlefield.Count(x => x.Card.Name == "Forest"));
    }

    [Fact]
    public void MuzzioPutsTheArtifactOntoTheBattlefield()
    {
        var game = Start();
        Put(game, Artifact("Rock", 4), P0);
        var gem = OnTop(game, P0, Artifact("Gem", 2))[0];

        Activate(game, Put(game, Cards.Named("Muzzio, Visionary Architect"), P0));

        Assert.Equal(Zone.Battlefield, In(game, gem));
    }

    [Fact]
    public void LonisTakesTheOpponentsCardAndNotTheClues()
    {
        var game = Start();
        var bear = OnTop(game, P1, Creature("Swine", 2))[0];
        var clues = Enumerable.Range(0, 3).Select(_ => Put(game, Artifact("Clue", 0, "Clue"), P0)).ToArray();

        Activate(game, Put(game, Cards.Named("Lonis, Cryptozoologist"), P0));

        Assert.Equal(Zone.Battlefield, In(game, bear));
        Assert.Equal(P0, game.State.Object(bear).Controller);
        Assert.All(clues, x => Assert.Equal(Zone.Graveyard, In(game, x)));
    }

    [Fact]
    public void ArthurBringsACreatureIntoTheAttackAndBackToHand()
    {
        var game = Start();
        var arthur = Put(game, Cards.Named("Arthur, Marigold Knight"), P0);
        var other = Put(game, Creature("Other", 2), P0);
        var bear = OnTop(game, P0, Creature("Swine", 2))[0];

        Attack(game, arthur, other);

        Assert.Equal(Zone.Battlefield, In(game, bear));
        Assert.True(game.State.Object(bear).Tapped);
        Begin(game, Step.EndCombat);
        Assert.Equal(Zone.Hand, In(game, bear));
        Assert.Equal(Zone.Battlefield, In(game, other));
    }

    // --- What is turned up --------------------------------------------------------------------------------------------

    [Fact]
    public void LeafCrownedElderPlaysTheCardItRevealed()
    {
        var game = Start();
        Put(game, Cards.Named("Leaf-Crowned Elder"), P0);
        var treefolk = OnTop(game, P0, Creature("Sapling", 9, type: "Treefolk"))[0];

        Begin(game, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, treefolk));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.To is null && x.Objects.Contains(treefolk));
    }

    [Fact]
    public void DjinnOfWishesExilesTheCardAndNotItself()
    {
        var game = Start(new Asked(yes: false));
        var djinn = Put(game, Cards.Named("Djinn of Wishes"), P0);
        game.Emit(new CountersChanged(djinn, "wish", 3));
        var card = OnTop(game, P0, Creature("Swine", 2))[0];

        Activate(game, djinn);

        Assert.Equal(Zone.Exile, In(game, card));
        Assert.Equal(Zone.Battlefield, In(game, djinn));
    }

    [Fact]
    public void RootwiseSurvivorGivesTheLandHaste()
    {
        var game = Start();
        var survivor = Put(game, Cards.Named("Rootwise Survivor"), P0);
        game.Emit(new Tapped(survivor));
        var forest = Put(game, Cards.Basic("Forest"), P0);

        Begin(game, Step.Main2);

        Assert.Equal(3, Traits(game, forest).Power);
        Assert.Contains("Haste", Traits(game, forest).Keywords);
    }

    [Fact]
    public void LightningCoilsExilesItsTokensAndStays()
    {
        var game = Start();
        var coils = Put(game, Cards.Named("Lightning Coils"), P0);
        game.Emit(new CountersChanged(coils, "charge", 5));
        Begin(game, Step.Upkeep);
        Assert.Equal(5, Tokens(game).Count);

        Begin(game, Step.End);

        Assert.Empty(Tokens(game));
        Assert.Equal(Zone.Battlefield, In(game, coils));
    }

    [Fact]
    public void RampantRejuvenatorPutsTheLandsItFound()
    {
        var game = Start();
        var rejuvenator = Put(game, Cards.Named("Rampant Rejuvenator"), P0);

        Dies(game, rejuvenator);

        Assert.Equal(2, game.State.Battlefield.Count(x => x.Card.Name == "Forest"));
        Assert.Equal(Zone.Graveyard, In(game, rejuvenator));
        Assert.Equal(0, Hand(game, P0));
    }

    [Fact]
    public void DiscoverTheImpossiblePutsTheExiledCardInHand()
    {
        var game = Start(new Asked(wants: "Swine"));
        var swine = OnTop(game, P0, Creature("Swine", 3), Creature("Goat", 3), Creature("Goat", 3), Creature("Goat", 3), Creature("Goat", 3))[0];

        Cast(game, Cards.Named("Discover the Impossible"));

        Assert.Equal(Zone.Hand, In(game, swine));
        Assert.Equal(1, Hand(game, P0));
    }

    // --- Said inside the quotes ---------------------------------------------------------------------------------------

    [Fact]
    public void TimeLordRegenerationWorksWhenTheCreatureDies()
    {
        var game = Start();
        var doctor = Put(game, Creature("Doctor", 3, type: "TimeLord"), P0);
        var next = OnTop(game, P0, Creature("Swine", 3), Creature("Next Doctor", 3, type: "TimeLord"));

        Cast(game, Cards.Named("Time Lord Regeneration"));
        Assert.Equal(Zone.Library, In(game, next[1]));
        Dies(game, doctor);

        Assert.Equal(Zone.Battlefield, In(game, next[1]));
        Assert.Equal(Zone.Library, In(game, next[0]));
    }

    [Fact]
    public void DuelistsFlameLooksWhenTheCreatureHits()
    {
        var game = Start(new Asked(wants: "Swine"));
        var duelist = Put(game, Creature("Duelist", 2), P0);
        var blocker = Put(game, Creature("Wall", 2), P1);
        var cards = OnTop(game, P0, Creature("Goat", 3), Creature("Swine", 3));
        Attack(game, duelist);
        game.Emit(new BlockersDeclared(P1, [(blocker, duelist)]));

        Cast(game, Cards.Named("Duelist's Flame"));
        Assert.All(cards, x => Assert.Equal(Zone.Library, In(game, x)));
        Hit(game, duelist, 2);

        Assert.Equal(Zone.Battlefield, In(game, cards[1]));
        Assert.Equal(Zone.Library, In(game, cards[0]));
    }

    [Fact]
    public void UnnaturalMoonriseDrawsForYou()
    {
        var game = Start();
        var wolf = Put(game, Creature("Wolf", 2), P0);
        Cast(game, Cards.Named("Unnatural Moonrise"));
        Assert.Equal(0, Hand(game, P0));

        Hit(game, wolf, 3);

        Assert.Equal(1, Hand(game, P0));
        Assert.Equal(0, Hand(game, P1));
    }

    [Fact]
    public void EstridsInvocationReturnsWhenItsCopiedAbilitySays()
    {
        var game = Start();
        Put(game, Cards.Named("Intangible Virtue"), P0);
        var estrid = Cast(game, Cards.Named("Estrid's Invocation"));
        Assert.Equal("Intangible Virtue", game.State.Object(estrid).Card.Name);
        var before = game.State.Object(estrid).ZoneChangeCount;

        Begin(game, Step.Upkeep);

        Assert.Equal(Zone.Battlefield, In(game, estrid));
        Assert.True(game.State.Object(estrid).ZoneChangeCount > before);
    }

    [Fact]
    public void WayOfTheHealersPlaneswalkersSurveil()
    {
        var you = new Asked();
        var game = Start(you);
        Put(game, Cards.Named("Way of the Healer"), P0);
        var vivien = Put(game, Cards.Named("Vivien, Monsters' Advocate"), P0);
        game.Emit(new CountersChanged(vivien, "loyalty", 9));

        Activate(game, vivien, "Sequence");

        Assert.Contains(Tokens(game), x => x.Card.Name == "Cadet");
        Assert.Single(game.State.Player(P0).Graveyard);
    }

    // --- Lesser, greater and that much --------------------------------------------------------------------------------

    [Fact]
    public void RushedRebirthFindsACreatureWithLesserManaValue()
    {
        var game = Start(new Asked(wants: "Big"));
        var victim = Put(game, Creature("Victim", 3), P0);
        var big = Put(game, Creature("Big", 3), P0, Zone.Library);
        var small = Put(game, Creature("Small", 2), P0, Zone.Library);
        Cast(game, Cards.Named("Rushed Rebirth"));

        Dies(game, victim);

        Assert.Equal(Zone.Library, In(game, big));
        Assert.Equal(Zone.Battlefield, In(game, small));
    }

    [Fact]
    public void VivienFindsACreatureLesserThanTheOneCast()
    {
        var game = Start(new Asked(wants: "Big"));
        var vivien = Put(game, Cards.Named("Vivien, Monsters' Advocate"), P0);
        game.Emit(new CountersChanged(vivien, "loyalty", 9));
        var big = Put(game, Creature("Big", 4), P0, Zone.Library);
        var small = Put(game, Creature("Small", 2), P0, Zone.Library);
        Activate(game, vivien, "when you next cast");

        Cast(game, Creature("Cast", 3));

        Assert.Equal(Zone.Library, In(game, big));
        Assert.Equal(Zone.Battlefield, In(game, small));
    }

    [Fact]
    public void RiveteersAscendancyReturnsACreatureLesserThanTheOneSacrificed()
    {
        var game = Start(new Asked(wants: "Big"));
        Put(game, Cards.Named("Riveteers Ascendancy"), P0);
        var big = Put(game, Creature("Big", 5), P0, Zone.Graveyard);
        var small = Put(game, Creature("Small", 2), P0, Zone.Graveyard);
        var victim = Put(game, Creature("Victim", 3), P0);

        game.Sacrifice(P0, victim);
        Settle(game);

        Assert.Equal(Zone.Graveyard, In(game, big));
        Assert.Equal(Zone.Battlefield, In(game, small));
    }

    [Fact]
    public void KamizChoosesACreatureLesserThanTheOneThatConnived()
    {
        var game = Start(new Asked(wants: "Target"));
        var kamiz = Put(game, Cards.Named("Kamiz, Obscura Oculus"), P0);
        var target = Put(game, Creature("Target", 5, power: 5), P0);
        var other = Put(game, Creature("Other", 4, power: 4), P0);

        Attack(game, target, other);

        Assert.Contains("DoubleStrike", Traits(game, other).Keywords);
        Assert.DoesNotContain("DoubleStrike", Traits(game, target).Keywords);
        Assert.True(Traits(game, kamiz).Power < 4);
    }

    [Fact]
    public void TadeasComparesBlockersWithTheAttacker()
    {
        var game = Start();
        Put(game, Cards.Named("Tadeas, Juniper Ascendant"), P0);
        var spider = Put(game, Cards.Named("Giant Spider"), P0);
        game.Emit(new CountersChanged(spider, "+1/+1", 3));
        var (even, bigger) = (Put(game, Creature("Even", 5, power: 5), P1), Put(game, Creature("Bigger", 6, power: 6), P1));

        Attack(game, spider);

        Assert.True(CanBlock(game, spider, even));
        Assert.False(CanBlock(game, spider, bigger));
    }

    [Fact]
    public void SheoldredsRestorationCostsTheCardsManaValueUnkicked()
    {
        var game = Start(new Asked(yes: false));
        var swine = Put(game, Creature("Swine", 3), P0, Zone.Graveyard);

        Cast(game, Cards.Named("Sheoldred's Restoration"));

        Assert.Equal(Zone.Battlefield, In(game, swine));
        Assert.Equal(17, Life(game, P0));
    }

    // --- Any player pays ----------------------------------------------------------------------------------------------

    [Fact]
    public void AnyPlayerMayPayForRhysticTutor()
    {
        var game = Start(new Asked(yes: false, "Swine"));
        var swine = Put(game, Creature("Swine", 3), P0, Zone.Library);
        Mana(game, 1, P1);

        Cast(game, Cards.Named("Rhystic Tutor"));

        Assert.Equal(Zone.Library, In(game, swine));
    }

    [Fact]
    public void AnOpponentMayPayForIcyPrisonToo()
    {
        var game = Start(new Asked(yes: false));
        var bear = Put(game, Creature("Bear", 2), P1);
        var prison = Cast(game, Cards.Named("Icy Prison"));
        Assert.Equal(Zone.Exile, In(game, bear));
        Mana(game, 1, P1);

        Begin(game, Step.Upkeep);

        Assert.Equal(Zone.Battlefield, In(game, prison));
    }

    [Fact]
    public void YouMayPayForIcyPrison()
    {
        var game = Start(second: new Asked(yes: false));
        Put(game, Creature("Bear", 2), P1);
        var prison = Cast(game, Cards.Named("Icy Prison"));
        Mana(game, 1);

        Begin(game, Step.Upkeep);

        Assert.Equal(Zone.Battlefield, In(game, prison));
    }
}
