using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 068: "you may" in triggers: attach, become a copy, return, put onto the battlefield, create a token, have it deal damage.</summary>
public sealed class Parcel068Tests : CardPlay
{
    const int FaceDown = -3, Sneak = -18, Mutate = -30, Emerge = -31;

    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "", string types = "Creature") =>
        Creature(name, power, toughness, type, cost) with { Types = [.. types.Split(' ')], Subtypes = [.. type.Split(' ', StringSplitOptions.RemoveEmptyEntries)], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static CardDefinition Legend(CardDefinition card) => card with { Supertypes = ["Legendary"] };

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    static ObjectId Token(Game game, PlayerId of, string type = "Bear", string name = "Token") => Put(game, Body(name, 1, 1, type) with { IsToken = true }, of);

    static ObjectId Stone(Game game, PlayerId? owner = null, string name = "Stone", string cost = "{2}") => Put(game, Thing(name, cost, "Artifact"), owner ?? P0);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Hand);

    static ObjectId Dead(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Graveyard);

    static ObjectId Dead(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Graveyard);

    static ObjectId Arrives(Game game, CardDefinition card, PlayerId? owner = null)
    {
        var id = Put(game, card, owner ?? P0);
        Settle(game);
        return id;
    }

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Damages(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => Damage(game, x)));

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Name(Game game, ObjectId id) => game.State.Object(id).Card.Name;

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static string Tell(Game game, ObjectId id) => string.Join(" ", new[] { Looks(game, id) }.Concat(Now(game, id).Keywords.Order()));

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Tell(game, x.Id)).Order());

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static ObjectId? On(Game game, ObjectId id) => game.State.Object(id).AttachedTo;

    /// <summary>The top card of a library.</summary>
    static ObjectId Topmost(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Library[0];

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static void Equip(Game game, ObjectId equipment, string mana, ObjectId to)
    {
        Pay(game, equipment, mana, "equip");
        Assert.Equal(to, On(game, equipment));
    }

    static ObjectId Cycle(Game game, string name, string mana, PlayerId? by = null)
    {
        var card = Put(game, name, by ?? P0, Zone.Hand);
        Pay(game, card, mana, by: by);
        Assert.Equal(Zone.Graveyard, In(game, card));
        return card;
    }

    static bool For(Game game, ObjectId card, string mana, int way = -1, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card && x.Alternative == way);
    }

    /// <summary>Casts the card from where it is for just this mana, in this way.</summary>
    static ObjectId As(Game game, ObjectId card, string mana, int way = -1, PlayerId? by = null, bool settle = true)
    {
        Assert.True(For(game, card, mana, way, by), "not offered");
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == way), by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
        else game.CheckStateAndTriggers();
        return card;
    }

    static ObjectId As(Game game, string card, string mana, int way = -1, PlayerId? by = null, bool settle = true) => As(game, Put(game, card, by, Zone.Hand), mana, way, by, settle);

    static bool CanTurnUp(Game game, ObjectId card, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == card);
    }

    /// <summary>Casts a card face down for {3} and turns it up for its morph cost.</summary>
    static ObjectId Morph(Game game, string name, string mana)
    {
        var card = As(game, name, "{3}", FaceDown);
        Assert.Equal("2/2 Colorless Creature", Looks(game, card));
        foreach (var less in TooLittle(mana)) Assert.False(CanTurnUp(game, card, less), $"turned up for {less}");
        Assert.True(CanTurnUp(game, card, mana));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().First(x => x.Permanent == card), P0);
        Settle(game);
        Assert.False(game.State.Object(card).FaceDown);
        return card;
    }

    static void Go(Game game, Step step) => Combat(game, step, []);

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps) Combat(game, step, []);
        if (steps.Length == 0) game.Emit(new StepBegan(Step.Main1, player));
    }

    /// <summary>These attack, and what triggers has resolved.</summary>
    static void Declare(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        Assert.All(attackers, x => Assert.True(game.State.Object(x).Attacking));
    }

    static void Finish(Game game, ObjectId[] attackers, params (ObjectId, ObjectId)[] blocks)
    {
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat }) Combat(game, step, attackers, blocks);
        game.Emit(new CombatEnded());
    }

    /// <summary>The two combat damage steps where there is first strike, with what triggers in the first resolved before the second.</summary>
    static void FirstStrikeThenRest(Game game)
    {
        game.Emit(new StepBegan(Step.CombatDamage, game.State.ActivePlayer));
        var deal = typeof(Game).GetMethod("DealCombatDamage", Hidden);
        foreach (var first in new[] { true, false })
        {
            deal.Invoke(game, [first]);
            Settle(game);
        }
    }

    static void Draws(Game game, PlayerId player, int count = 1)
    {
        for (var i = 0; i < count; i++) game.Draw(player, 1);
        Settle(game);
    }

    // ---- attach ----

    [Theory]
    [InlineData("Foe|Bonesplitter|Rancor", true, true)]
    [InlineData("Foe|Rancor", false, true)]
    [InlineData("P1|Bonesplitter|Rancor", false, false)]
    public void Ardenn_moves_any_number_of_auras_and_equipment(string wants, bool equipment, bool aura)
    {
        var game = Start(new Do(wants, few: true));
        var (mine, foe) = (Mine(game), Foe(game));
        var (splitter, rancor, theirs) = (Wear(game, "Bonesplitter", mine), Wear(game, "Rancor", mine), Wear(game, "Loxodon Warhammer", mine, P1));
        var it = Play(game, "Ardenn, Intrepid Archaeologist", "{2}{W}");
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal((mine, mine), (On(game, splitter), On(game, rancor)));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal((equipment ? foe : mine, aura ? foe : mine, mine, "2/2"), (On(game, splitter), On(game, rancor), On(game, theirs), PT(game, it)));
    }

    [Fact]
    public void Heavenly_Blademaster_may_take_the_aura_alone()
    {
        var game = Start(new Do("Rancor", few: true));
        var (mine, splitter) = (Mine(game), Put(game, "Bonesplitter"));
        var rancor = Wear(game, "Rancor", mine);
        var it = Play(game, "Heavenly Blademaster", "{5}{W}");
        Assert.Equal((null, it, "5/6 3/3"), (On(game, splitter), On(game, rancor), PTs(game, it, mine)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Heavenly_Blademaster_takes_the_gear_and_leads_by_it(bool yes)
    {
        var game = Start(new Do("Bonesplitter|Rancor", yes: yes, few: true));
        var (mine, foe) = (Mine(game), Foe(game));
        var (splitter, rancor) = (Wear(game, "Bonesplitter", foe), Wear(game, "Rancor", foe));
        var it = Play(game, "Heavenly Blademaster", "{5}{W}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "DoubleStrike"));
        if (yes)
        {
            Assert.Equal((it, it, "7/6", "4/4", "2/2"), (On(game, splitter), On(game, rancor), PT(game, it), PT(game, mine), PT(game, foe)));
            Wear(game, "Loxodon Warhammer", it, P1);
            Assert.Equal("5/5", PT(game, mine));
            game.Emit(new Attached(splitter, null));
            Assert.Equal("4/4", PT(game, mine));
        }
        else Assert.Equal((foe, foe, "3/6", "2/2"), (On(game, splitter), On(game, rancor), PT(game, it), PT(game, mine)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Kor_Outfitter_hands_over_your_equipment(bool yes)
    {
        var game = Start(new Do("Foe|Loxodon Warhammer|Bonesplitter|Mine", yes: yes));
        var (mine, foe) = (Mine(game), Foe(game));
        var (hammer, splitter) = (Put(game, "Loxodon Warhammer", P1), Put(game, "Bonesplitter"));
        Play(game, "Kor Outfitter", "{W}{W}");
        Assert.Equal((yes ? mine : null, null, yes ? "4/2" : "2/2", "2/2"), (On(game, splitter), On(game, hammer), PT(game, mine), PT(game, foe)));
    }

    [Theory]
    [InlineData("Bonesplitter", false, "2/2")]
    [InlineData("Vulshok Morningstar", true, "4/4")]
    [InlineData("Loxodon Warhammer", true, "5/2")]
    [InlineData("Argentum Armor", false, "2/2")]
    public void Frodo_takes_up_equipment_of_two_or_three(string equipment, bool taken, string pt)
    {
        var game = Start(new Do(equipment));
        var gear = Put(game, equipment);
        var it = Play(game, "Frodo, Determined Hero", "{1}{W}");
        Assert.Equal((taken ? it : null, pt), (On(game, gear), PT(game, it)));
        game.Emit(new Attached(gear, null));
        Declare(game, it);
        Assert.Equal((taken ? it : null, pt), (On(game, gear), PT(game, it)));
    }

    [Fact]
    public void Frodo_may_leave_it_and_is_safe_in_your_turn_only()
    {
        var game = Start(new Do(yes: false));
        var (gear, foe, mine) = (Put(game, "Vulshok Morningstar"), Foe(game), Mine(game, 2, 9));
        var it = Play(game, "Frodo, Determined Hero", "{1}{W}");
        Assert.Null(On(game, gear));
        Hit(game, foe, it, 5);
        Hit(game, foe, mine, 5);
        Hit(game, foe, P0, 5);
        Assert.Equal((0, 5, 15), (Damage(game, it), Damage(game, mine), Life(game)));
        Turn(game, P1);
        Hit(game, foe, it, 1);
        Assert.Equal(1, Damage(game, it));
    }

    [Theory]
    [InlineData("mine", true, true)]
    [InlineData("mine", false, false)]
    [InlineData("theirs", true, false)]
    [InlineData("hand", true, false)]
    [InlineData("lent", true, true)]
    public void Dredging_Claw_grips_a_creature_from_your_graveyard(string from, bool yes, bool gripped)
    {
        var game = Start(new Do(yes: yes));
        var mine = Mine(game);
        var claw = Play(game, "Dredging Claw", "{2}");
        Equip(game, claw, "{1}{B}", mine);
        Assert.Equal(("3/2", true), (PT(game, mine), Has(game, mine, "Menace")));
        var risen = from == "hand" ? Held(game, Body("Risen")) : Dead(game, Body("Risen"), from == "theirs" ? P1 : P0);
        game.MoveToZone(risen, Zone.Battlefield, from == "lent" ? P1 : P0);
        Settle(game);
        Assert.Equal((gripped ? risen : mine, gripped ? "3/2" : "2/2", gripped), (On(game, claw), PT(game, risen), Has(game, risen, "Menace")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Prison_Term_moves_on_to_a_new_prisoner(bool yes)
    {
        var game = Start(new Do("Prodigal Pyromancer", yes: yes));
        var (mine, pinger) = (Mine(game), Put(game, "Prodigal Pyromancer", P1));
        Assert.Single(Abilities(game, pinger, P1));
        var term = Play(game, "Prison Term", "{1}{W}{W}");
        Assert.Equal(pinger, On(game, term));
        Assert.Empty(Abilities(game, pinger, P1));
        Fight(game, [mine], (pinger, mine));
        Assert.Equal(18, Life(game, P1));
        Arrives(game, Body("Friend"));
        Assert.Equal(pinger, On(game, term));
        var newcomer = Arrives(game, Body("Newcomer"), P1);
        Assert.Equal((yes ? newcomer : pinger, yes ? 1 : 0), (On(game, term), Abilities(game, pinger, P1).Count));
        Turn(game, P1);
        Fight(game, [newcomer, pinger]);
        Assert.Equal(yes ? 19 : 18, Life(game));
    }

    [Theory]
    [InlineData("{4}{G}", true, true, true)]
    [InlineData("{4}{G}", true, false, false)]
    [InlineData("{3}{G}", true, true, false)]
    [InlineData("{4}{G}", false, true, false)]
    public void Doc_Ocks_Tentacles_seize_a_big_body(string cost, bool mine, bool yes, bool seized)
    {
        var game = Start(new Do("Mine", yes: yes));
        var first = Mine(game);
        var it = Play(game, "Doc Ock's Tentacles", "{1}");
        Equip(game, it, "{5}", first);
        Assert.Equal("6/6", PT(game, first));
        var big = Arrives(game, Body("Big", 1, 1, cost: cost), mine ? P0 : P1);
        Assert.Equal((seized ? big : first, seized ? "5/5 2/2" : "1/1 6/6"), (On(game, it), PTs(game, big, first)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shielded_by_Faith_follows_any_creature_that_enters(bool yes)
    {
        var game = Start(new Do("Mine", yes: yes));
        var mine = Mine(game);
        var it = Play(game, "Shielded by Faith", "{1}{W}{W}");
        Assert.True(Has(game, mine, "Indestructible"));
        Arrives(game, Thing("Stone", "{2}", "Artifact"));
        Assert.Equal(mine, On(game, it));
        var foe = Arrives(game, Body("Foe"), P1);
        Assert.Equal((yes, !yes, yes ? foe : mine), (Has(game, foe, "Indestructible"), Has(game, mine, "Indestructible"), On(game, it)));
    }

    // ---- become a copy, a color ----

    [Fact]
    public void Crystalline_Resonance_takes_a_shape_as_you_cycle_until_your_next_turn()
    {
        var game = Start(new Do("Foe|Second"));
        var foe = Foe(game, 3, 3, "Foe");
        Put(game, Thing("Second", "{5}", "Artifact"), P1);
        var it = Play(game, "Crystalline Resonance", "{2}{U}");
        Cycle(game, "Drifting Meadow", "{2}", P1);
        Assert.Equal("Blue Enchantment", Looks(game, it));
        Cycle(game, "Drifting Meadow", "{2}");
        Assert.Equal(("3/3 Green Creature Bear", "Foe"), (Looks(game, it), Name(game, it)));
        Dies(game, foe);
        Cycle(game, "Drifting Meadow", "{2}");
        Assert.Equal("Colorless Artifact", Looks(game, it));
        Next(game, P1);
        Assert.Equal("Colorless Artifact", Looks(game, it));
        Next(game, P0);
        Assert.Equal(("Blue Enchantment", "Crystalline Resonance"), (Looks(game, it), Name(game, it)));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Crystalline_Resonance_stays_what_it_is(bool yes, bool other)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Crystalline Resonance", "{2}{U}");
        if (other) Foe(game);
        Cycle(game, "Drifting Meadow", "{2}");
        Assert.Equal(("Blue Enchantment", 1), (Looks(game, it), Hand(game)));
    }

    [Theory]
    [InlineData("Big", true, "7/7 Green Creature Bear")]
    [InlineData("Big", false, "2/3 Blue Black Creature Detective Shapeshifter")]
    [InlineData("Stone", true, "2/3 Blue Black Creature Detective Shapeshifter")]
    public void Lazav_exiles_a_card_and_wears_its_face_for_a_clue(string exiled, bool yes, string looks)
    {
        var game = Start(new Do(exiled, yes: yes));
        var (big, stone) = (Dead(game, Body("Big", 7, 7), P1), Dead(game, Thing("Stone", "{2}", "Artifact")));
        game.Emit(new ObjectCreated(new GameObject(new ObjectId(game.State.NextObjectId), Body("Elsewhere", 9, 9), P0, P0, Zone.Exile)));
        var it = Play(game, "Lazav, Wearer of Faces", "{U}{B}");
        Declare(game, it);
        Assert.Equal((Zone.Exile, 1), (In(game, exiled == "Big" ? big : stone), Tokens(game).Count));
        var clue = Tokens(game).Single();
        Assert.Contains("Clue", Now(game, clue.Id).Subtypes);
        Pay(game, clue.Id, "{2}");
        Assert.Equal((looks, 1), (Looks(game, it), Hand(game)));
        Finish(game, [it]);
        Assert.Equal(looks.StartsWith("7") ? 13 : 18, Life(game, P1));
        Turn(game, P1);
        Assert.Equal("2/3 Blue Black Creature Detective Shapeshifter", Looks(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Lazav_investigates_only_if_the_card_is_still_there(bool there)
    {
        var game = Start();
        var big = Dead(game, Body("Big"), P1);
        var it = Put(game, "Lazav, Wearer of Faces");
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [it], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(it, TargetRef.Of(P1))));
        game.CheckStateAndTriggers();
        if (!there) game.MoveToZone(big, Zone.Hand);
        Settle(game);
        Assert.Equal((there ? 1 : 0, there ? Zone.Exile : Zone.Hand), (Tokens(game).Count, In(game, big)));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Renegade_Doppelganger_is_the_newcomer_for_the_turn(bool yes, bool gone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Renegade Doppelganger", "{1}{U}");
        Arrives(game, Body("Foe", 9, 9), P1);
        Assert.Equal("0/1", PT(game, it));
        var first = Put(game, Body("First", 5, 4), P0);
        game.CheckStateAndTriggers();
        if (gone) game.MoveToZone(first, Zone.Hand);
        Settle(game);
        Assert.Equal((yes ? "5/4 Green Creature Bear" : "0/1 Blue Creature Shapeshifter", yes ? "First" : "Renegade Doppelganger"), (Looks(game, it), Name(game, it)));
        if (!yes) return;
        Arrives(game, Body("Second", 7, 7));
        Assert.Equal("5/4", PT(game, it));
        Turn(game, P1);
        Assert.Equal("0/1 Blue Creature Shapeshifter", Looks(game, it));
        Arrives(game, Body("Third", 6, 6));
        Assert.Equal("6/6", PT(game, it));
    }

    [Fact]
    public void Sunfrill_Imitator_copies_another_dinosaur_and_keeps_its_name()
    {
        var game = Start(new Do("Mine|Foe|Rex|Trike"));
        Mine(game);
        Foe(game, 8, 8, type: "Dinosaur");
        var rex = Put(game, Legend(Body("Rex", 7, 6, "Dinosaur", keywords: "Trample")), P0);
        var trike = Mine(game, 4, 5, "Trike", "Dinosaur");
        var it = Play(game, "Sunfrill Imitator", "{2}{G}");
        Declare(game, it);
        Assert.Equal(("7/6", "Sunfrill Imitator", true, Zone.Battlefield), (PT(game, it), Name(game, it), Has(game, it, "Trample"), In(game, rex)));
        Finish(game, [it]);
        Dies(game, rex);
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Assert.Equal("7/6", PT(game, it));
        Declare(game, it);
        Assert.Equal(("4/5", "Sunfrill Imitator", false, "4/5"), (PT(game, it), Name(game, it), Has(game, it, "Trample"), PT(game, trike)));
    }

    [Fact]
    public void Sunfrill_Imitator_may_stay_itself()
    {
        var game = Start(new Do(yes: false));
        Mine(game, 4, 5, type: "Dinosaur");
        var it = Play(game, "Sunfrill Imitator", "{2}{G}");
        Declare(game, it);
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Cryptoplasm_flows_from_shape_to_shape()
    {
        var game = Start(new Do("Cryptoplasm|Stone|Foe|Second"));
        var (foe, second) = (Foe(game, 5, 4), Foe(game, 3, 6, "Second"));
        Stone(game);
        var it = Play(game, "Cryptoplasm", "{1}{U}{U}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("2/2 Blue Creature Shapeshifter", Looks(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("5/4 Green Creature Bear", "Foe"), (Looks(game, it), Name(game, it)));
        Dies(game, foe);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("5/4", PT(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("3/6", "Second", "3/6"), (PT(game, it), Name(game, it), PT(game, second)));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Cryptoplasm_stays_what_it_is(bool yes, bool gone)
    {
        var game = Start(new Do("Foe", yes: yes));
        var foe = Foe(game, 5, 4);
        var it = Put(game, "Cryptoplasm");
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        if (gone) game.MoveToZone(foe, Zone.Graveyard);
        Settle(game);
        Assert.Equal("2/2 Blue Creature Shapeshifter", Looks(game, it));
    }

    [Theory]
    [InlineData(true, "Red", "Red")]
    [InlineData(true, "Black", "Black")]
    [InlineData(false, "Red", "Blue")]
    public void Shyft_takes_the_color_you_choose_for_good(bool yes, string says, string color)
    {
        var game = Start(new Do(yes: yes, says: says, number: 1));
        var it = Play(game, "Shyft", "{4}{U}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("4/2 Blue Creature Shapeshifter", Looks(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal($"4/2 {color} Creature Shapeshifter", Looks(game, it));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal($"4/2 {color} Creature Shapeshifter", Looks(game, it));
    }

    /// <summary>Chooses these options one after the other.</summary>
    sealed class Says(params string[] options) : IDecisionMaker
    {
        readonly Queue<string> _options = new(options);
        readonly Do _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            (decision is ChooseOne && _options.Count > 0 ? new Do(says: _options.Dequeue()) : _rest).Decide(state, decision);
    }

    [Fact]
    public void Shyft_may_take_several_colors()
    {
        var game = Start(new Says("Red", "Green", "White"));
        var it = Put(game, "Shyft");
        Go(game, Step.Upkeep);
        Assert.Equal("4/2 White Red Green Creature Shapeshifter", Looks(game, it));
    }

    // ---- change a target ----

    [Theory]
    [InlineData("Shock", true, "0 2")]
    [InlineData("Shock", false, "2 0")]
    [InlineData("Dual Shot", true, "0 1")]
    [InlineData("Prodigal Pyromancer", true, "0 1")]
    public void Mizzium_Meddler_draws_a_spell_or_ability_to_itself(string source, bool yes, string damage)
    {
        var game = Start(new Do("Shock|Dual Shot|Prodigal Pyromancer|Mine", yes: yes), new Do("Mine|Other"));
        var (mine, other) = (Mine(game, 2, 9), Mine(game, 2, 9, "Other"));
        if (source == "Prodigal Pyromancer")
        {
            var pinger = Put(game, source, P1);
            game.Take(Abilities(game, pinger, P1).Single(), P1);
        }
        else Cast(game, source, P1, settle: false);
        var it = Put(game, "Mizzium Meddler", zone: Zone.Hand);
        As(game, it, "{2}{U}");
        Assert.Equal((damage, source == "Dual Shot" ? 1 : 0, "1/4"), (Damages(game, mine, it), Damage(game, other), PT(game, it)));
    }

    [Fact]
    public void Mizzium_Meddler_cannot_take_what_may_not_target_it()
    {
        var game = Start(new Do("Shatter"), new Do("Stone"));
        var stone = Stone(game);
        Cast(game, "Shatter", P1, settle: false);
        var it = As(game, "Mizzium Meddler", "{2}{U}");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, stone), In(game, it)));
    }

    [Theory]
    [InlineData("Shock", true, "0 2")]
    [InlineData("Shock", false, "2 0")]
    [InlineData("Dual Shot", true, "1 0")]
    [InlineData("Prodigal Pyromancer", true, "1 0")]
    public void Hydroelectric_Specimen_draws_a_spell_with_one_target(string source, bool yes, string damage)
    {
        var game = Start(new Do("Shock|Dual Shot|Prodigal Pyromancer", yes: yes), new Do("Mine|Other"));
        var (mine, _) = (Mine(game, 2, 9), Mine(game, 2, 9, "Other"));
        if (source == "Prodigal Pyromancer")
        {
            var pinger = Put(game, source, P1);
            game.Take(Abilities(game, pinger, P1).Single(), P1);
        }
        else Cast(game, source, P1, settle: false);
        var it = As(game, "Hydroelectric Specimen // Hydroelectric Laboratory", "{2}{U}");
        Assert.Equal((damage, "1/4"), (Damages(game, mine, it), PT(game, it)));
    }

    [Theory]
    [InlineData(true, 17)]
    [InlineData(false, 20)]
    public void Hydroelectric_Laboratory_enters_untapped_for_three_life(bool yes, int life)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "Hydroelectric Specimen // Hydroelectric Laboratory", zone: Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == it && x.Back), P0);
        Settle(game);
        Assert.Equal((life, !yes, "Hydroelectric Laboratory"), (Life(game), Tapped(game, it), Name(game, it)));
        Assert.Equal("U", TapsFor(game, it));
    }

    // ---- return to a hand ----

    [Theory]
    [InlineData("Foe|Mine", true, "Hand,Battlefield,Hand")]
    [InlineData("Foe", true, "Hand,Battlefield,Battlefield")]
    [InlineData("Foe", false, "Battlefield,Battlefield,Battlefield")]
    public void Hoverguard_Sweepers_return_up_to_two(string wants, bool yes, string zones)
    {
        var game = Start(new Do(wants, yes: yes, few: true));
        var (foe, other, mine) = (Foe(game), Foe(game, name: "Other"), Mine(game));
        var it = Play(game, "Hoverguard Sweepers", "{6}{U}{U}");
        Assert.Equal((zones, true), (Zones(game, foe, other, mine), Has(game, it, "Flying")));
        Assert.Equal(zones.StartsWith("Hand") ? 1 : 0, Hand(game, P1));
    }

    [Theory]
    [InlineData(true, "Hand,Hand,Graveyard,Graveyard,Graveyard")]
    [InlineData(false, "Graveyard,Graveyard,Graveyard,Graveyard,Graveyard")]
    public void Tilling_Treefolk_returns_up_to_two_lands(bool yes, string zones)
    {
        var game = Start(new Do("Mine|Plains|Forest|Island|Swamp", yes: yes));
        ObjectId[] ids = [Dead(game, "Forest"), Dead(game, "Island"), Dead(game, "Swamp"), Dead(game, Body("Mine")), Dead(game, "Plains", P1)];
        Play(game, "Tilling Treefolk", "{2}{G}");
        Assert.Equal(zones, Zones(game, ids));
    }

    [Theory]
    [InlineData(true, true, Zone.Hand)]
    [InlineData(true, false, Zone.Graveyard)]
    [InlineData(false, true, Zone.Graveyard)]
    public void Ovalchase_Daredevil_comes_back_for_an_artifact(bool yes, bool mine, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Ovalchase Daredevil", "{3}{B}");
        Arrives(game, Thing("Stone", "{2}", "Artifact"));
        Assert.Equal((Zone.Battlefield, "4/2"), (In(game, it), PT(game, it)));
        Dies(game, it);
        Arrives(game, Body("Bear"));
        Assert.Equal(Zone.Graveyard, In(game, it));
        Arrives(game, Thing("Stone", "{2}", "Artifact"), mine ? P0 : P1);
        Assert.Equal(zone, In(game, it));
    }

    [Theory]
    [InlineData(true, true, Zone.Hand)]
    [InlineData(true, false, Zone.Graveyard)]
    [InlineData(false, true, Zone.Graveyard)]
    public void Sosukes_Summons_comes_back_for_a_real_snake(bool yes, bool mine, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Sosuke's Summons", "{2}{G}");
        Assert.Equal(("1/1 Green Creature Snake, 1/1 Green Creature Snake", Zone.Graveyard), (Made(game), In(game, it)));
        Cast(game, "Sosuke's Summons");
        Assert.Equal(Zone.Graveyard, In(game, it));
        Arrives(game, Body("Bear"));
        Assert.Equal(Zone.Graveyard, In(game, it));
        Arrives(game, Body("Adder", type: "Snake"), mine ? P0 : P1);
        Assert.Equal(zone, In(game, it));
    }

    [Theory]
    [InlineData(true, true, Zone.Hand)]
    [InlineData(true, false, Zone.Graveyard)]
    [InlineData(false, true, Zone.Graveyard)]
    public void Dungeon_Crawler_comes_back_from_a_completed_dungeon(bool yes, bool mine, Zone zone)
    {
        var game = Start(new Do(yes: yes), new Do());
        var it = Play(game, "Dungeon Crawler", "{B}");
        Assert.True(Tapped(game, it));
        Dies(game, it);
        game.Emit(new Ventured(mine ? P0 : P1, 5, Game.LostMineOfPhandelver));
        Enter(game, "Veteran Dungeoneer", mine ? P0 : P1);
        Assert.Equal((1, zone), ((mine ? game.P0() : game.P1()).DungeonsCompleted, In(game, it)));
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Graveyard)]
    public void Dogged_Detective_hears_of_their_second_card(bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Dogged Detective", "{1}{B}");
        Assert.Equal(2, game.Log.OfType<Scryed>().Where(x => x.Surveil && x.Player == P0).Sum(x => x.Top.Count + x.Bottom.Count));
        Dies(game, it);
        Draws(game, P0, 2);
        Draws(game, P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Turn(game, P1);
        Draws(game, P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Draws(game, P1);
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Aurora_Eidolon_shields_whom_you_choose_from_the_next_three()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game, 2, 9), Foe(game));
        var it = Play(game, "Aurora Eidolon", "{3}{W}");
        Pay(game, it, "{W}");
        Assert.Equal(Zone.Graveyard, In(game, it));
        Hit(game, foe, mine, 2);
        Hit(game, foe, P0, 1);
        Assert.Equal((0, 19), (Damage(game, mine), Life(game)));
        Hit(game, foe, mine, 2);
        Assert.Equal(1, Damage(game, mine));
    }

    [Theory]
    [InlineData("{G}{W}", true, true, Zone.Hand)]
    [InlineData("{G}{W}", true, false, Zone.Graveyard)]
    [InlineData("{G}{W}", false, true, Zone.Graveyard)]
    [InlineData("{1}{G}", true, true, Zone.Graveyard)]
    public void Aurora_Eidolon_comes_back_for_a_multicolored_spell(string cost, bool mine, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Dead(game, "Aurora Eidolon");
        if (!mine) Turn(game, P1);
        Cast(game, Body("Spell", cost: cost), mine ? P0 : P1);
        Assert.Equal(zone, In(game, it));
    }

    [Theory]
    [InlineData("Dragon", true, Zone.Battlefield)]
    [InlineData("Dragon", false, Zone.Graveyard)]
    [InlineData("Bear", true, Zone.Graveyard)]
    public void Bladewings_Thrall_rises_for_any_dragon_and_flies_with_yours(string type, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Bladewing's Thrall", "{2}{B}{B}");
        Assert.False(Has(game, it, "Flying"));
        Dies(game, it);
        Arrives(game, Body("Theirs", type: type), P1);
        Assert.Equal(zone, In(game, it));
        if (zone != Zone.Battlefield) return;
        Assert.False(Has(game, it, "Flying"));
        Mine(game, type: "Dragon");
        Assert.True(Has(game, it, "Flying"));
    }

    [Theory]
    [InlineData("Bear", true, true)]
    [InlineData("Elf", true, false)]
    [InlineData("Bear", false, false)]
    public void Reins_of_the_Vinesteed_pass_to_a_creature_of_the_same_kind(string type, bool yes, bool back)
    {
        var game = Start(new Do("Mine|Elf|Kin", yes: yes));
        var mine = Mine(game, type: "Bear Druid");
        var it = Play(game, "Reins of the Vinesteed", "{3}{G}");
        Assert.Equal(("4/4", mine), (PT(game, mine), On(game, it)));
        Mine(game, name: "Elf", type: "Elf");
        var kin = Foe(game, name: "Kin", type: type);
        Dies(game, mine);
        Assert.Equal((back ? Zone.Battlefield : Zone.Graveyard, back ? "4/4" : "2/2"), (In(game, it), PT(game, kin)));
        if (back) Assert.Equal((kin, P0), (On(game, it), Whose(game, it)));
    }

    [Theory]
    [InlineData("Ninja", true, true, true)]
    [InlineData("Ninja", true, false, false)]
    [InlineData("Ninja", false, true, false)]
    [InlineData("Bear", true, true, false)]
    public void Smoke_Shroud_comes_back_on_a_ninja(string type, bool mine, bool yes, bool back)
    {
        var game = Start(new Do("Mine", yes: yes));
        var first = Mine(game);
        var it = Play(game, "Smoke Shroud", "{1}{U}");
        Assert.Equal(("3/3", true), (PT(game, first), Has(game, first, "Flying")));
        Dies(game, first);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Mine(game);
        Settle(game);
        var ninja = Arrives(game, Body("Newcomer", type: type), mine ? P0 : P1);
        Assert.Equal((back ? Zone.Battlefield : Zone.Graveyard, back ? "3/3" : "2/2", back), (In(game, it), PT(game, ninja), Has(game, ninja, "Flying")));
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Battlefield)]
    public void Riddlemaster_Sphinx_returns_an_opponents_creature(bool yes, Zone zone)
    {
        var game = Start(new Do("Mine|Foe", yes: yes));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Riddlemaster Sphinx", "{4}{U}{U}");
        Assert.Equal((Zone.Battlefield, zone, true), (In(game, mine), In(game, foe), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(true, true, Zone.Hand)]
    [InlineData(true, false, Zone.Battlefield)]
    [InlineData(false, true, Zone.Battlefield)]
    public void Pouncing_Shoreshark_returns_a_creature_as_it_mutates(bool mutates, bool yes, Zone zone)
    {
        var game = Start(new Do("Human|Mine|Foe", no: yes ? null : "return"));
        var (human, mine, foe) = (Mine(game, name: "Human", type: "Human"), Mine(game), Foe(game));
        if (mutates) As(game, "Pouncing Shoreshark", "{3}{U}", Mutate);
        else Assert.Equal("4/3", PT(game, Play(game, "Pouncing Shoreshark", "{4}{U}")));
        Assert.Equal((zone, mutates ? "4/3" : "2/2", "2/2"), (In(game, foe), PT(game, mine), PT(game, human)));
        if (mutates) Assert.True(Has(game, mine, "Flash"));
    }

    [Theory]
    [InlineData(5, 2, true, Zone.Hand)]
    [InlineData(5, 2, false, Zone.Battlefield)]
    [InlineData(1, 3, true, Zone.Battlefield)]
    public void Skymark_Roc_lifts_a_frail_creature(int power, int toughness, bool yes, Zone zone)
    {
        var game = Start(new Do("Mine|Foe", yes: yes));
        var (mine, foe) = (Mine(game, 1, 1), Foe(game, power, toughness));
        var it = Play(game, "Skymark Roc", "{2}{W}{U}");
        Declare(game, it);
        Assert.Equal((zone, Zone.Battlefield, true), (In(game, foe), In(game, mine), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ambrosia_Whiteheart_returns_another_permanent_and_grows_with_lands(bool yes)
    {
        var game = Start(new Do("Ambrosia Whiteheart|Foe|Forest", yes: yes));
        var (foe, land) = (Foe(game), Put(game, "Forest"));
        game.Emit(new Tapped(land));
        var it = Play(game, "Ambrosia Whiteheart", "{1}{W}");
        Assert.Equal((yes ? Zone.Hand : Zone.Battlefield, Zone.Battlefield, Zone.Battlefield), (In(game, land), In(game, foe), In(game, it)));
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Flash")));
        PlayLand(game, "Forest");
        Assert.Equal("3/2", PT(game, it));
        Turn(game, P1);
        Enter(game, "Forest", P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Ambrosia_Whiteheart_alone_stays()
    {
        var game = Start();
        Foe(game);
        var it = Play(game, "Ambrosia Whiteheart", "{1}{W}");
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Deputy_of_Acquittals_returns_another_creature_of_yours(bool yes)
    {
        var game = Start(new Do("Deputy of Acquittals|Foe|Stone|Mine", yes: yes));
        ObjectId[] ids = [Foe(game), Stone(game), Mine(game)];
        Turn(game, P1);
        var it = Play(game, "Deputy of Acquittals", "{W}{U}");
        Assert.Equal(("Battlefield,Battlefield," + (yes ? "Hand" : "Battlefield"), Zone.Battlefield), (Zones(game, ids), In(game, it)));
    }

    [Theory]
    [InlineData("Foe|Mine", true, "Battlefield,Hand,Battlefield")]
    [InlineData("Foe|Glen Elendra Pranksters", true, "Battlefield,Battlefield,Hand")]
    [InlineData("Foe|Mine", false, "Battlefield,Battlefield,Battlefield")]
    public void Glen_Elendra_Pranksters_hide_a_creature_in_their_turn(string wants, bool yes, string zones)
    {
        var game = Start(new Do("P1|" + wants, yes: yes));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Glen Elendra Pranksters", "{3}{U}");
        Cast(game, "Lava Spike");
        Assert.Equal(("Battlefield,Battlefield,Battlefield", true), (Zones(game, foe, mine, it), Has(game, it, "Flying")));
        Turn(game, P1);
        Cast(game, "Opt", P1);
        Assert.Equal("Battlefield,Battlefield,Battlefield", Zones(game, foe, mine, it));
        Cast(game, "Opt");
        Assert.Equal(zones, Zones(game, foe, mine, it));
    }

    [Theory]
    [InlineData("Stone", true, true)]
    [InlineData("Stone", false, false)]
    [InlineData("Legend", true, true)]
    [InlineData("Saga", true, true)]
    [InlineData("Mine", true, false)]
    [InlineData("Guardians of Koilos", true, false)]
    public void Guardians_of_Koilos_return_another_historic_permanent(string wants, bool yes, bool returned)
    {
        var game = Start(new Do(wants, yes: yes, few: true));
        CardDefinition thing = wants switch
        {
            "Legend" => Legend(Body("Legend")),
            "Saga" => Body("Saga", type: "Saga", types: "Enchantment"),
            "Mine" => Body("Mine"),
            _ => Thing("Stone", "{2}", "Artifact"),
        };
        var id = Put(game, thing, P0);
        if (wants is "Mine" or "Guardians of Koilos") game.MoveToZone(id, wants == "Mine" ? Zone.Battlefield : Zone.Exile);
        if (wants == "Saga") game.Emit(new CountersChanged(id, "lore", 1));
        var theirs = Stone(game, P1, "Theirs");
        var it = Play(game, "Guardians of Koilos", "{5}");
        Assert.Equal((returned, Zone.Battlefield, Zone.Battlefield, "4/4"), (In(game, id) == Zone.Hand, In(game, it), In(game, theirs), PT(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mistblade_Shinobi_slips_in_and_returns_a_creature(bool yes)
    {
        var game = Start(new Do("Mine|Foe", no: yes ? null : "return"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        var it = Put(game, "Mistblade Shinobi", zone: Zone.Hand);
        Assert.Empty(Abilities(game, it));
        Declare(game, mine);
        Combat(game, Step.DeclareBlockers, [mine]);
        Pay(game, it, "{U}");
        Assert.Equal((Zone.Hand, Zone.Battlefield, true, true), (In(game, mine), In(game, it), Tapped(game, it), game.State.Object(it).Attacking));
        Combat(game, Step.CombatDamage, [mine]);
        Assert.Equal((19, yes ? Zone.Hand : Zone.Battlefield, Zone.Battlefield), (Life(game, P1), In(game, foe), In(game, other)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Icefeather_Aven_returns_a_creature_as_it_is_turned_up(bool yes)
    {
        var game = Start(new Do("Icefeather Aven|Mine", yes: yes));
        var mine = Mine(game);
        game.MoveToZone(Play(game, "Icefeather Aven", "{G}{U}"), Zone.Exile);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        var it = Morph(game, "Icefeather Aven", "{1}{G}{U}");
        Assert.Equal((yes ? Zone.Hand : Zone.Battlefield, Zone.Battlefield, true), (In(game, mine), In(game, it), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Lashweed_Lurker_puts_a_permanent_on_its_owners_library_as_it_is_cast(bool yes, bool emerges)
    {
        var game = Start(new Do("Fodder|Island|Foe", yes: yes));
        var (foe, land, fodder) = (Foe(game), Put(game, "Island", P1), Mine(game, 1, 1, "Fodder", cost: "{2}{G}"));
        game.Emit(new ControlChanged(foe, P0));
        var it = Put(game, "Lashweed Lurker", zone: Zone.Hand);
        if (emerges)
        {
            Assert.False(For(game, it, "{1}{G}{U}", Emerge));
            As(game, it, "{2}{G}{U}", Emerge, settle: false);
            Assert.Equal(Zone.Graveyard, In(game, fodder));
        }
        else
        {
            game.MoveToZone(fodder, Zone.Exile);
            Assert.False(For(game, it, "{7}"));
            As(game, it, "{8}", settle: false);
        }
        ResolveTop(game);
        Assert.Equal((Zone.Stack, yes ? Zone.Library : Zone.Battlefield, Zone.Battlefield), (In(game, it), In(game, foe), In(game, land)));
        if (yes) Assert.Equal(foe, Topmost(game, P1));
        Settle(game);
        Assert.Equal("5/4", PT(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Brinelin_washes_a_permanent_away_for_itself_and_each_great_spell(bool yes)
    {
        var game = Start(new Do("Island|Stone|Foe|Mine", yes: yes));
        ObjectId[] ids = [Put(game, "Island", P1), Stone(game, P1), Foe(game), Mine(game)];
        var it = Play(game, "Brinelin, the Moon Kraken", "{6}{U}{U}");
        Assert.Equal(yes ? "Battlefield,Hand,Battlefield,Battlefield" : "Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, ids));
        Cast(game, Body("Five", cost: "{4}{G}"));
        Assert.Equal(Zone.Battlefield, In(game, ids[2]));
        Cast(game, Body("Six", cost: "{5}{G}"));
        Assert.Equal((yes ? "Battlefield,Hand,Hand,Battlefield" : "Battlefield,Battlefield,Battlefield,Battlefield", "6/8"), (Zones(game, ids), PT(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Spellweaver_Duo_returns_a_tapped_creature(bool yes)
    {
        var game = Start(new Do("Awake|Foe", yes: yes));
        var (awake, foe) = (Foe(game, name: "Awake"), Foe(game));
        game.Emit(new Tapped(foe));
        var it = Play(game, "Spellweaver Duo", "{6}{U}");
        Assert.Equal((Zone.Battlefield, yes ? Zone.Hand : Zone.Battlefield, true), (In(game, awake), In(game, foe), Has(game, it, "Assist")));
    }

    // ---- put or return onto the battlefield ----

    [Theory]
    [InlineData(true, "Hand,Battlefield,Hand")]
    [InlineData(false, "Hand,Hand,Hand")]
    public void Broodcaller_Scourge_puts_down_what_the_dragons_damage_allows(bool yes, string zones)
    {
        var game = Start(new Do("Eight|Opt|Seven", yes: yes));
        ObjectId[] held = [Held(game, Body("Eight", cost: "{7}{G}")), Held(game, Thing("Seven", "{7}", "Artifact")), Held(game, Named("Opt"))];
        var (dragon, bear) = (Mine(game, 2, 2, type: "Dragon"), Mine(game, 9, 9));
        var it = Play(game, "Broodcaller Scourge", "{5}{G}{G}");
        Fight(game, [bear]);
        Assert.Equal("Hand,Hand,Hand", Zones(game, held));
        Fight(game, [it, dragon]);
        Assert.Equal((zones, true, 4), (Zones(game, held), Has(game, it, "Flying"), Life(game, P1)));
    }

    [Fact]
    public void Sun_Titan_returns_a_small_permanent_entering_and_attacking()
    {
        var game = Start(new Do("Four|Opt|Theirs|Three|Forest"));
        ObjectId[] ids = [Dead(game, Body("Four", cost: "{3}{G}")), Dead(game, "Opt"), Dead(game, Body("Theirs"), P1), Dead(game, Thing("Three", "{3}", "Enchantment")), Dead(game, "Forest")];
        var it = Play(game, "Sun Titan", "{4}{W}{W}");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Battlefield,Graveyard", Zones(game, ids));
        Declare(game, it);
        Assert.Equal(("Graveyard,Graveyard,Graveyard,Battlefield,Battlefield", false), (Zones(game, ids), Tapped(game, it)));
    }

    [Theory]
    [InlineData("Sun Titan", "{4}{W}{W}")]
    [InlineData("Bishop of Rebirth", "{3}{W}{W}")]
    public void Sun_Titan_and_Bishop_of_Rebirth_may_leave_it(string name, string cost)
    {
        var game = Start(new Do(yes: false));
        var dead = Dead(game, Body("Three", cost: "{2}{G}"));
        var it = Play(game, name, cost);
        Declare(game, it);
        Assert.Equal(Zone.Graveyard, In(game, dead));
    }

    [Fact]
    public void Bishop_of_Rebirth_returns_a_small_creature_as_it_attacks()
    {
        var game = Start(new Do("Four|Stone|Theirs|Three"));
        ObjectId[] ids = [Dead(game, Body("Four", cost: "{3}{G}")), Dead(game, Thing("Stone", "{1}", "Artifact")), Dead(game, Body("Theirs"), P1), Dead(game, Body("Three", cost: "{2}{G}"))];
        var it = Play(game, "Bishop of Rebirth", "{3}{W}{W}");
        Assert.Equal(Zone.Graveyard, In(game, ids[3]));
        Declare(game, it);
        Assert.Equal(("Graveyard,Graveyard,Graveyard,Battlefield", false, false), (Zones(game, ids), Tapped(game, it), game.State.Object(ids[3]).Attacking));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Minn_dreams_up_illusions_and_what_they_leave(bool yes)
    {
        var game = Start(new Do("Three|Opt|Two", yes: yes));
        ObjectId[] held = [Held(game, Body("Three", cost: "{2}{G}")), Held(game, Named("Opt")), Held(game, Thing("Two", "{2}", "Artifact"))];
        Play(game, "Minn, Wily Illusionist", "{1}{U}{U}");
        Draws(game, P0);
        Assert.Equal("", Made(game));
        Draws(game, P0, 2);
        Assert.Equal("1/1 Blue Creature Illusion", Made(game));
        Draws(game, P1, 2);
        Turn(game, P1);
        Draws(game, P0, 2);
        Assert.Equal("2/1 Blue Creature Illusion, 2/1 Blue Creature Illusion", Made(game));
        Dies(game, Foe(game, 9, 9, type: "Illusion"));
        Assert.Equal("Hand,Hand,Hand", Zones(game, held));
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal((yes ? "Hand,Hand,Battlefield" : "Hand,Hand,Hand", "1/1 Blue Creature Illusion"), (Zones(game, held), Made(game)));
    }

    [Theory]
    [InlineData("Vampire", true, Zone.Battlefield)]
    [InlineData("Wizard", true, Zone.Battlefield)]
    [InlineData("Wizard", false, Zone.Graveyard)]
    [InlineData("Bear", true, Zone.Graveyard)]
    public void Bloodline_Necromancer_raises_a_vampire_or_wizard(string type, bool yes, Zone zone)
    {
        var game = Start(new Do("Theirs|Kindred|Dead", yes: yes));
        Dead(game, Body("Theirs", type: type), P1);
        var kindred = Dead(game, Body("Kindred", type: type, types: "Kindred Artifact"));
        var dead = Dead(game, Body("Dead", type: type));
        var it = Play(game, "Bloodline Necromancer", "{4}{B}");
        Assert.Equal((zone, Zone.Graveyard, true), (In(game, dead), In(game, kindred), Has(game, it, "Lifelink")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nautiloid_Ship_takes_a_graveyard_aboard_and_lets_one_out(bool yes)
    {
        var game = Start(new Do("P1|Crew|Elsewhere|Stone|Theirs", yes: yes));
        ObjectId[] theirs = [Dead(game, Body("Theirs", 3, 3), P1), Dead(game, Thing("Stone", "{2}", "Artifact"), P1)];
        var mine = Dead(game, Body("Mine"));
        var elsewhere = Put(game, Body("Elsewhere"), P1, Zone.Exile);
        var crew = Mine(game, 3, 3, "Crew");
        var it = Play(game, "Nautiloid Ship", "{4}");
        Assert.Equal(("Exile,Exile", Zone.Graveyard), (Zones(game, theirs), In(game, mine)));
        Pay(game, it, text: "crew");
        Assert.Equal((true, "5/5", true), (Tapped(game, crew), PT(game, it), Has(game, it, "Flying")));
        Fight(game, [it]);
        Assert.Equal((15, yes ? "Battlefield,Exile" : "Exile,Exile", Zone.Exile), (Life(game, P1), Zones(game, theirs), In(game, elsewhere)));
        if (yes) Assert.Equal(P0, Whose(game, theirs[0]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Chaos_Shrines_Black_Crystal_keeps_the_dead_and_returns_them_once(bool yes)
    {
        var game = Start(new Do("Elsewhere|Mine", yes: yes));
        Put(game, Body("Elsewhere"), P0, Zone.Exile);
        var (mine, foe, stolen) = (Mine(game), Foe(game), Foe(game, name: "Stolen"));
        game.Emit(new ControlChanged(stolen, P0));
        var crystal = Play(game, "Chaos Shrine's Black Crystal", "{3}{B}");
        Dies(game, Token(game, P0));
        foreach (var id in new[] { mine, foe, stolen }) Dies(game, id);
        Assert.Equal("Exile,Graveyard,Exile", Zones(game, mine, foe, stolen));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Exile, In(game, mine));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(yes ? "Battlefield,Exile" : "Exile,Exile", Zones(game, mine, stolen));
        if (!yes) return;
        Assert.Equal(1, Counters(game, mine, "finality"));
        Turn(game, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, P0, 1), (In(game, stolen), Whose(game, stolen), Counters(game, stolen, "finality")));
        game.MoveToZone(crystal, Zone.Exile);
        Dies(game, mine);
        Assert.Equal(Zone.Exile, In(game, mine));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shadowfax_brings_a_lesser_rider_into_the_attack(bool yes)
    {
        var game = Start(new Do("Four|Stone|Three", yes: yes));
        ObjectId[] held = [Held(game, Body("Four", 4, 1)), Held(game, Thing("Stone", "{2}", "Artifact")), Held(game, Body("Three", 3, 9))];
        var (horse, bear, foal) = (Mine(game, type: "Horse"), Mine(game), Foe(game, type: "Horse"));
        var it = Cast(game, "Shadowfax, Lord of Horses");
        Assert.Equal((true, true, false, false), (Has(game, it, "Haste"), Has(game, horse, "Haste"), Has(game, bear, "Haste"), Has(game, foal, "Haste")));
        Declare(game, it);
        Assert.Equal(yes ? "Hand,Hand,Battlefield" : "Hand,Hand,Hand", Zones(game, held));
        if (yes) Assert.Equal((true, true), (Tapped(game, held[2]), game.State.Object(held[2]).Attacking));
        Finish(game, [it]);
        Assert.Equal(yes ? 13 : 16, Life(game, P1));
    }

    [Fact]
    public void Shadowfax_costs_five()
    {
        var game = Start();
        Assert.Equal("4/4", PT(game, Play(game, "Shadowfax, Lord of Horses", "{3}{R}{W}")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Soul_of_Windgrace_takes_lands_from_any_graveyard(bool yes)
    {
        var game = Start(new Do("Mine|Island|Swamp", yes: yes));
        ObjectId[] ids = [Dead(game, "Island", P1), Dead(game, "Swamp"), Dead(game, Body("Mine"))];
        var it = Play(game, "Soul of Windgrace", "{1}{B}{R}{G}");
        Assert.Equal(yes ? "Battlefield,Graveyard,Graveyard" : "Graveyard,Graveyard,Graveyard", Zones(game, ids));
        Declare(game, it);
        Assert.Equal(yes ? "Battlefield,Battlefield,Graveyard" : "Graveyard,Graveyard,Graveyard", Zones(game, ids));
        if (yes) Assert.Equal((true, P0, true), (Tapped(game, ids[0]), Whose(game, ids[0]), Tapped(game, ids[1])));
    }

    [Fact]
    public void Soul_of_Windgrace_turns_lands_in_hand_to_use()
    {
        var game = Start(new Do("Mine|Island"));
        var it = Enter(game, "Soul of Windgrace");
        var bear = Held(game, Body("Mine"));
        Assert.Empty(Abilities(game, it));
        Assert.False(Offered(game, it, "{G}"));
        ObjectId[] lands = [Held(game, Named("Island")), Held(game, Named("Island")), Held(game, Named("Island"))];
        Pay(game, it, "{G}", "gain 3 life");
        Assert.Equal((23, 3), (Life(game), Hand(game)));
        Pay(game, it, "{1}{R}", "draw a card");
        Assert.Equal((23, 3), (Life(game), Hand(game)));
        Pay(game, it, "{2}{B}", "indestructible");
        Assert.Equal((true, true, Zone.Hand, "Graveyard,Graveyard,Graveyard"), (Has(game, it, "Indestructible"), Tapped(game, it), In(game, bear), Zones(game, lands)));
        Turn(game, P1);
        Assert.False(Has(game, it, "Indestructible"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Zareth_San_takes_a_rogues_place_and_loots_the_graveyard(bool yes)
    {
        var game = Start(new Do("Opt|Mine|Bear|Blocked|Theirs|Rogue", yes: yes));
        var (rogue, blocked, bear, foe) = (Mine(game, name: "Rogue", type: "Rogue"), Mine(game, name: "Blocked", type: "Rogue"), Mine(game, name: "Bear"), Foe(game));
        ObjectId[] dead = [Dead(game, "Opt", P1), Dead(game, Body("Mine")), Dead(game, Body("Theirs"), P1)];
        var it = Put(game, "Zareth San, the Trickster", zone: Zone.Hand);
        Declare(game, rogue, blocked, bear);
        Assert.False(Offered(game, it, "{2}{U}{B}"));
        Combat(game, Step.DeclareBlockers, [rogue, blocked, bear], (foe, blocked));
        Pay(game, it, "{2}{U}{B}");
        Assert.Equal(("Hand,Battlefield,Battlefield", true, true), (Zones(game, rogue, blocked, bear), Tapped(game, it), game.State.Object(it).Attacking));
        Combat(game, Step.CombatDamage, [rogue, blocked, bear]);
        Assert.Equal((14, yes ? "Graveyard,Graveyard,Battlefield" : "Graveyard,Graveyard,Graveyard"), (Life(game, P1), Zones(game, dead)));
        if (yes) Assert.Equal(P0, Whose(game, dead[2]));
    }

    [Fact]
    public void Zareth_San_is_cast_at_any_time()
    {
        var game = Start();
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, Play(game, "Zareth San, the Trickster", "{3}{U}{B}")));
    }

    [Theory]
    [InlineData("Aphetto Vulture|Dead", true, "Library,Graveyard")]
    [InlineData("Theirs|Bear|Dead", true, "Graveyard,Library")]
    [InlineData("Dead", false, "Graveyard,Graveyard")]
    public void Aphetto_Vulture_puts_a_zombie_on_the_library(string wants, bool yes, string zones)
    {
        var game = Start(new Do(wants, yes: yes));
        var dead = Dead(game, Body("Dead", type: "Zombie"));
        Dead(game, Body("Bear"));
        Dead(game, Body("Theirs", type: "Zombie"), P1);
        var it = Play(game, "Aphetto Vulture", "{4}{B}{B}");
        Assert.True(Has(game, it, "Flying"));
        Dies(game, it);
        Assert.Equal(zones, Zones(game, it, dead));
        if (yes) Assert.Equal(wants.StartsWith("A") ? it : dead, Topmost(game));
    }

    [Theory]
    [InlineData("Mortuary Mire", 0, true, true, true)]
    [InlineData("Mortuary Mire", 0, false, true, false)]
    [InlineData("Witch's Cottage", 3, true, false, true)]
    [InlineData("Witch's Cottage", 3, false, false, false)]
    [InlineData("Witch's Cottage", 2, true, true, false)]
    public void Mortuary_Mire_and_Witchs_Cottage_put_a_creature_card_on_the_library(string name, int swamps, bool yes, bool tapped, bool raised)
    {
        var game = Start(new Do("Stone|Theirs|Dead", yes: yes));
        for (var i = 0; i < swamps; i++) Put(game, "Swamp");
        Put(game, "Swamp", P1);
        ObjectId[] ids = [Dead(game, Thing("Stone", "{2}", "Artifact")), Dead(game, Body("Theirs"), P1), Dead(game, Body("Dead"))];
        var it = PlayLand(game, name);
        Assert.Equal((tapped, raised ? "Graveyard,Graveyard,Library" : "Graveyard,Graveyard,Graveyard"), (Tapped(game, it), Zones(game, ids)));
        if (raised) Assert.Equal(ids[2], Topmost(game));
        Assert.Equal("B", TapsFor(game, it));
    }

    [Theory]
    [InlineData(true, true, Zone.Hand)]
    [InlineData(true, false, Zone.Graveyard)]
    [InlineData(false, true, Zone.Graveyard)]
    public void Groffskithur_calls_another_when_blocked(bool blocked, bool yes, Zone zone)
    {
        var game = Start(new Do("Dead|Groffskithur", yes: yes));
        var (foe, dead, twin) = (Foe(game), Dead(game, Body("Dead")), Dead(game, "Groffskithur"));
        var it = Play(game, "Groffskithur", "{5}{G}");
        Fight(game, [it], blocked ? [(foe, it)] : []);
        Assert.Equal((zone, Zone.Graveyard, blocked ? 20 : 17), (In(game, twin), In(game, dead), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, true, Zone.Hand)]
    [InlineData(true, false, Zone.Graveyard)]
    [InlineData(false, true, Zone.Graveyard)]
    public void Necromantic_Thirst_raises_a_creature_for_combat_damage(bool combat, bool yes, Zone zone)
    {
        var game = Start(new Do("Stone|Theirs|Mine|Dead", yes: yes));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        ObjectId[] ids = [Dead(game, Thing("Stone", "{2}", "Artifact")), Dead(game, Body("Theirs"), P1), Dead(game, Body("Dead"))];
        var it = Play(game, "Necromantic Thirst", "{2}{B}{B}");
        Assert.Equal(mine, On(game, it));
        Fight(game, [other]);
        Assert.Equal(Zone.Graveyard, In(game, ids[2]));
        if (combat) Fight(game, [mine]);
        else Hit(game, mine, P1, 2, combat: false);
        Assert.Equal((16, Zone.Graveyard, Zone.Graveyard, zone), (Life(game, P1), In(game, ids[0]), In(game, ids[1]), In(game, ids[2])));
    }

    [Theory]
    [InlineData(5, true, true, true)]
    [InlineData(4, true, true, false)]
    [InlineData(5, false, true, false)]
    [InlineData(5, true, false, false)]
    public void Paleoloth_digs_up_a_creature_for_each_great_one(int power, bool mine, bool yes, bool raised)
    {
        var game = Start(new Do("Stone|Dead", yes: yes));
        var (stone, dead) = (Dead(game, Thing("Stone", "{2}", "Artifact")), Dead(game, Body("Dead")));
        Play(game, "Paleoloth", "{4}{G}{G}");
        Assert.Equal(Zone.Graveyard, In(game, dead));
        Arrives(game, Body("Newcomer", power, 1), mine ? P0 : P1);
        Assert.Equal((raised ? Zone.Hand : Zone.Graveyard, Zone.Graveyard), (In(game, dead), In(game, stone)));
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Graveyard)]
    public void Ravos_leads_and_raises_the_dead_each_upkeep(bool yes, Zone zone)
    {
        var game = Start(new Do("Stone|Theirs|Dead", yes: yes));
        var (mine, foe) = (Mine(game), Foe(game));
        ObjectId[] ids = [Dead(game, Thing("Stone", "{2}", "Artifact")), Dead(game, Body("Theirs"), P1), Dead(game, Body("Dead"))];
        var it = Play(game, "Ravos, Soultender", "{3}{W}{B}");
        Assert.Equal(("3/3 2/2 2/2", true), (PTs(game, mine, foe, it), Has(game, it, "Flying")));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, ids[2]));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, zone), (In(game, ids[0]), In(game, ids[1]), In(game, ids[2])));
    }

    [Theory]
    [InlineData("Silent Sentinel", "{5}{W}{W}", true)]
    [InlineData("Silent Sentinel", "{5}{W}{W}", false)]
    [InlineData("Archon of Falling Stars", "{4}{W}{W}", true)]
    [InlineData("Archon of Falling Stars", "{4}{W}{W}", false)]
    public void Silent_Sentinel_and_Archon_of_Falling_Stars_return_an_enchantment(string name, string cost, bool yes)
    {
        var game = Start(new Do("Stone|Theirs|Rancor|Foe", yes: yes));
        var (mine, foe) = (Mine(game), Foe(game, keywords: "Hexproof"));
        ObjectId[] ids = [Dead(game, Thing("Stone", "{2}", "Artifact")), Dead(game, Thing("Theirs", "{2}", "Enchantment"), P1), Dead(game, "Rancor")];
        var it = Play(game, name, cost);
        Assert.True(Has(game, it, "Flying"));
        if (name == "Silent Sentinel") Declare(game, it);
        else Dies(game, it);
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, yes ? Zone.Battlefield : Zone.Graveyard, yes ? "4/2" : "2/2", "2/2"), (In(game, ids[0]), In(game, ids[1]), In(game, ids[2]), PT(game, foe), PT(game, mine)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Arboreal_Grazer_puts_a_land_down_tapped(bool yes)
    {
        var game = Start(new Do("Mine|Forest", yes: yes));
        var (bear, land) = (Held(game, Body("Mine")), Held(game, Named("Forest")));
        var it = Play(game, "Arboreal Grazer", "{G}");
        Assert.Equal((Zone.Hand, yes ? Zone.Battlefield : Zone.Hand, yes, true), (In(game, bear), In(game, land), Tapped(game, land), Has(game, it, "Reach")));
        PlayLand(game, "Forest");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void On_the_Trail_puts_a_land_down_for_the_second_card(bool yes)
    {
        var game = Start(new Do("Mine|Swamp|Island", yes: yes));
        ObjectId[] ids = [Held(game, Body("Mine")), Held(game, Named("Swamp")), Held(game, Named("Island"))];
        Play(game, "On the Trail", "{1}{G}");
        Draws(game, P0);
        Assert.Equal("Hand,Hand,Hand", Zones(game, ids));
        Draws(game, P0, 2);
        Draws(game, P1, 2);
        Assert.Equal((yes ? "Hand,Battlefield,Hand" : "Hand,Hand,Hand", yes), (Zones(game, ids), Tapped(game, ids[1])));
        Turn(game, P1);
        Draws(game, P0, 2);
        Assert.Equal(yes ? "Hand,Battlefield,Battlefield" : "Hand,Hand,Hand", Zones(game, ids));
    }

    [Theory]
    [InlineData("Spirit", true, true)]
    [InlineData("Spirit", false, false)]
    [InlineData("Arcane", true, true)]
    [InlineData("Bear", true, false)]
    public void Loam_Dweller_puts_a_land_down_for_a_spirit_or_arcane_spell(string type, bool yes, bool put)
    {
        var game = Start(new Do("Mine|Forest|P1", yes: yes));
        var (bear, land) = (Held(game, Body("Mine")), Held(game, Named("Forest")));
        Play(game, "Loam Dweller", "{1}{G}");
        if (type == "Arcane") Cast(game, "Lava Spike");
        else Cast(game, Body("Spell", type: type));
        Assert.Equal((Zone.Hand, put ? Zone.Battlefield : Zone.Hand, put), (In(game, bear), In(game, land), Tapped(game, land)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sledge_Class_Seedship_is_stationed_and_lands_a_creature(bool yes)
    {
        var game = Start(new Do("Stone|Crew|Held", yes: yes));
        ObjectId[] held = [Held(game, Thing("Stone", "{2}", "Artifact")), Held(game, Body("Held"))];
        var (small, crew) = (Mine(game, 3, 3, "Crew"), Mine(game, 4, 4, "Crew"));
        var it = Play(game, "Sledge-Class Seedship", "{2}{G}");
        Pay(game, it, text: "station", settle: true);
        Assert.Equal((3, false), (Counters(game, it, "charge"), Now(game, it).IsCreature));
        Assert.True(Tapped(game, small));
        OnlyAsASorcery(game, it, "", "station");
        Pay(game, it, text: "station", settle: true);
        Assert.Equal((7, "4/5", true, true), (Counters(game, it, "charge"), PT(game, it), Has(game, it, "Flying"), Tapped(game, crew)));
        Declare(game, it);
        Assert.Equal(yes ? "Hand,Battlefield" : "Hand,Hand", Zones(game, held));
    }

    [Theory]
    [InlineData(true, "Hand,Hand,Battlefield,Battlefield")]
    [InlineData(false, "Hand,Hand,Hand,Hand")]
    public void Warren_Instigator_lets_two_goblins_out_in_one_combat(bool yes, string zones)
    {
        var game = Start(new Do("Mine|Trick|First|Second", yes: yes));
        ObjectId[] held = [Held(game, Body("Mine")), Held(game, Body("Trick", type: "Goblin", types: "Kindred Artifact")), Held(game, Body("First", type: "Goblin")), Held(game, Body("Second", type: "Goblin"))];
        var it = Play(game, "Warren Instigator", "{R}{R}");
        Fight(game, [it]);
        Assert.Equal((18, zones), (Life(game, P1), Zones(game, held)));
    }

    [Fact]
    public void Warren_Instigator_need_not_be_in_combat()
    {
        var game = Start(new Do("First"));
        var first = Held(game, Body("First", type: "Goblin"));
        var it = Put(game, "Warren Instigator");
        Hit(game, it, P0, 1, combat: false);
        Assert.Equal(Zone.Hand, In(game, first));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(Zone.Battlefield, In(game, first));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Root_Elemental_brings_a_creature_as_it_is_turned_up(bool yes)
    {
        var game = Start(new Do("Stone|Held", yes: yes));
        ObjectId[] held = [Held(game, Thing("Stone", "{2}", "Artifact")), Held(game, Body("Held"))];
        Play(game, "Root Elemental", "{4}{G}{G}");
        Assert.Equal("Hand,Hand", Zones(game, held));
        var it = Morph(game, "Root Elemental", "{5}{G}{G}");
        Assert.Equal((yes ? "Hand,Battlefield" : "Hand,Hand", "6/5"), (Zones(game, held), PT(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Invasion_of_Shandalar_regrows_three_and_becomes_a_Leyline_Surge(bool yes)
    {
        var game = Start(new Do("Opt|Theirs|Mine|Forest|Stone|Fourth", no: yes ? null : "onto the battlefield"));
        ObjectId[] ids = [Dead(game, Body("Mine")), Dead(game, "Forest"), Dead(game, Thing("Stone", "{2}", "Artifact")), Dead(game, Body("Fourth")), Dead(game, "Opt")];
        var theirs = Dead(game, Body("Theirs"), P1);
        var it = Play(game, "Invasion of Shandalar // Leyline Surge", "{3}{G}{G}");
        Assert.Equal(("Hand,Hand,Hand,Graveyard,Graveyard", Zone.Graveyard, 4), (Zones(game, ids), In(game, theirs), Counters(game, it, "defense")));
        game.DealDamage(ids[3], TargetRef.Of(it), 4, false);
        Settle(game);
        Assert.Equal("Green Enchantment", Looks(game, it));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Hand,Hand,Hand", Zones(game, ids[..3]));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(yes ? "Battlefield,Hand,Hand" : "Hand,Hand,Hand", Zones(game, ids[..3]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Holy_Avenger_lays_an_aura_on_its_bearer(bool yes)
    {
        var game = Start(new Do("Mine|Stone|Foe|Rancor|Unholy Strength", yes: yes));
        var mine = Mine(game, 2, 9);
        ObjectId[] held = [Held(game, Thing("Stone", "{2}", "Enchantment")), Held(game, Named("Rancor")), Held(game, Named("Unholy Strength"))];
        var it = Play(game, "Holy Avenger", "{2}{W}");
        Equip(game, it, "{2}{W}", mine);
        Assert.True(Has(game, mine, "DoubleStrike"));
        var foe = Foe(game, 1, 20);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers }) Combat(game, step, [mine], (foe, mine));
        FirstStrikeThenRest(game);
        Assert.Equal(yes ? "Hand,Battlefield,Battlefield" : "Hand,Hand,Hand", Zones(game, held));
        if (yes) Assert.Equal((mine, mine, "6/10", 6), (On(game, held[1]), On(game, held[2]), PT(game, mine), Damage(game, foe)));
    }

    [Theory]
    [InlineData(true, "Mine|Forest", "Hand,Battlefield,Graveyard")]
    [InlineData(true, "Mine|Island", "Hand,Hand,Battlefield")]
    [InlineData(false, "Mine|Forest", "Hand,Hand,Graveyard")]
    public void Dread_Tiller_plows_the_withered_under(bool yes, string wants, string zones)
    {
        var game = Start(new Do("Foe|" + wants, yes: yes));
        ObjectId[] ids = [Held(game, Body("Mine")), Held(game, Named("Forest")), Dead(game, "Island")];
        Dies(game, Foe(game, name: "Hale"));
        var (foe, other) = (Foe(game, 1, 1), Foe(game, name: "Other"));
        var it = Play(game, "Dread Tiller", "{1}{B}{G}");
        Assert.Equal((Zone.Graveyard, zones, "2/4"), (In(game, foe), Zones(game, ids), PT(game, it)));
        if (yes) Assert.Single(game.State.Battlefield, x => x.Card.IsLand && x.Tapped && x.Controller == P0);
        Dies(game, other);
        Assert.Equal(zones, Zones(game, ids));
    }

    // ---- return a card, or itself ----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bloodwater_Entity_puts_a_spell_back_on_the_library(bool yes)
    {
        var game = Start(new Do("Mine|Theirs|Opt", yes: yes));
        ObjectId[] ids = [Dead(game, Body("Mine")), Dead(game, Body("Theirs", types: "Sorcery"), P1), Dead(game, "Opt")];
        var it = Play(game, "Bloodwater Entity", "{1}{U}{R}");
        Assert.Equal((yes ? "Graveyard,Graveyard,Library" : "Graveyard,Graveyard,Graveyard", true), (Zones(game, ids), Has(game, it, "Flying")));
        if (yes) Assert.Equal(ids[2], Topmost(game));
        Cast(game, Body("Bear"));
        Assert.Equal("2/2", PT(game, it));
        Cast(game, Thing("Stone", "{2}", "Artifact"));
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData("Stone", "Artifact", true)]
    [InlineData("Dead", "Creature", true)]
    [InlineData("Aura", "Enchantment", true)]
    [InlineData("Spell", "Sorcery", false)]
    public void Treasury_Thrull_returns_a_card_as_it_attacks(string name, string type, bool returned)
    {
        var game = Start(new Do("Theirs|" + name));
        var (theirs, dead) = (Dead(game, Body("Theirs"), P1), Dead(game, Thing(name, "{2}", type)));
        var it = Play(game, "Treasury Thrull", "{4}{W}{B}");
        Declare(game, it);
        Assert.Equal((returned ? Zone.Hand : Zone.Graveyard, Zone.Graveyard), (In(game, dead), In(game, theirs)));
    }

    [Theory]
    [InlineData(true, "21:19")]
    [InlineData(false, "20:20")]
    public void Treasury_Thrull_extorts_and_may_leave_the_card(bool yes, string lives)
    {
        var game = Start(new Do(yes: yes));
        var dead = Dead(game, Body("Dead"));
        var it = Put(game, "Treasury Thrull");
        Cast(game, Body("Bear"));
        Assert.Equal(lives, Lives(game));
        Declare(game, it);
        Assert.Equal(yes ? Zone.Hand : Zone.Graveyard, In(game, dead));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Vexing_Scuttler_returns_a_spell_as_it_is_cast(bool yes, bool emerges)
    {
        var game = Start(new Do("Fodder|Bear|Theirs|Opt", yes: yes));
        ObjectId[] ids = [Dead(game, Body("Bear")), Dead(game, Body("Theirs", types: "Instant"), P1), Dead(game, "Opt")];
        var it = Put(game, "Vexing Scuttler", zone: Zone.Hand);
        if (emerges)
        {
            var fodder = Mine(game, name: "Fodder", cost: "{3}{G}");
            Assert.False(For(game, it, "{1}{U}", Emerge));
            As(game, it, "{2}{U}", Emerge, settle: false);
            Assert.Equal(Zone.Graveyard, In(game, fodder));
        }
        else
        {
            Assert.False(For(game, it, "{7}"));
            As(game, it, "{8}", settle: false);
        }
        ResolveTop(game);
        Assert.Equal((Zone.Stack, yes ? "Graveyard,Graveyard,Hand" : "Graveyard,Graveyard,Graveyard"), (In(game, it), Zones(game, ids)));
        Settle(game);
        Assert.Equal("4/5", PT(game, it));
    }

    [Theory]
    [InlineData("Rancor", true, Zone.Hand)]
    [InlineData("Bonesplitter", true, Zone.Hand)]
    [InlineData("Bonesplitter", false, Zone.Graveyard)]
    [InlineData("Crystalline Resonance", true, Zone.Graveyard)]
    public void Ironclad_Slayer_returns_an_aura_or_equipment(string name, bool yes, Zone zone)
    {
        var game = Start(new Do("Theirs|" + name, yes: yes));
        var (theirs, dead) = (Dead(game, Body("Theirs", type: "Equipment", types: "Artifact"), P1), Dead(game, name));
        Assert.Equal("3/2", PT(game, Play(game, "Ironclad Slayer", "{2}{W}")));
        Assert.Equal((zone, Zone.Graveyard), (In(game, dead), In(game, theirs)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nantuko_Tracer_buries_a_card_under_its_owners_library(bool yes)
    {
        var game = Start(new Do("Theirs|Mine", yes: yes));
        var (theirs, mine) = (Dead(game, Body("Theirs"), P1), Dead(game, Body("Mine")));
        Assert.Equal("2/1", PT(game, Play(game, "Nantuko Tracer", "{1}{G}")));
        Assert.Equal((yes ? Zone.Library : Zone.Graveyard, Zone.Graveyard), (In(game, theirs), In(game, mine)));
        if (yes) Assert.Equal(theirs, game.P1().Library[^1]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Charnelhoard_Wurm_returns_any_card_for_damage_to_an_opponent(bool yes)
    {
        var game = Start(new Do("Theirs|Forest|Opt", yes: yes));
        ObjectId[] ids = [Dead(game, Body("Theirs"), P1), Dead(game, "Forest"), Dead(game, "Opt")];
        var it = Play(game, "Charnelhoard Wurm", "{4}{B}{R}{G}");
        Assert.True(Has(game, it, "Trample"));
        Hit(game, it, P0, 1, combat: false);
        Assert.Equal("Graveyard,Graveyard,Graveyard", Zones(game, ids));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(yes ? "Graveyard,Hand,Graveyard" : "Graveyard,Graveyard,Graveyard", Zones(game, ids));
        Fight(game, [it]);
        Assert.Equal(yes ? "Graveyard,Hand,Hand" : "Graveyard,Graveyard,Graveyard", Zones(game, ids));
    }

    [Theory]
    [InlineData(true, "{B}{R}{G}")]
    [InlineData(true, "{6}")]
    [InlineData(false, "{B}{2}{G}")]
    public void The_Reaper_withers_two_and_reaps_one_each_turn(bool yes, string mana)
    {
        var game = Start(new Do("First|Second", yes: yes));
        var (first, second, whole, mine) = (Foe(game, 1, 1, "First"), Foe(game, 2, 2, "Second"), Foe(game), Mine(game));
        Dies(game, whole);
        var it = Play(game, "The Reaper, King No More", mana);
        Assert.Equal((yes ? Zone.Battlefield : Zone.Graveyard, "1/1", "3/3"), (In(game, first), PT(game, second), PT(game, it)));
        if (yes) Assert.Equal((P0, "1/1"), (Whose(game, first), PT(game, first)));
        Assert.Equal(Zone.Graveyard, In(game, whole));
        Dies(game, second);
        Assert.Equal(Zone.Graveyard, In(game, second));
        Turn(game, P1);
        Count(game, mine, "-1/-1", 1);
        Dies(game, mine);
        Assert.Equal(Zone.Graveyard, In(game, mine));
        var third = Foe(game, 3, 3, "Third");
        Count(game, third, "-1/-1", 1);
        Dies(game, third);
        Assert.Equal(yes ? Zone.Battlefield : Zone.Graveyard, In(game, third));
    }

    [Theory]
    [InlineData(P1Turn.Theirs, true, Zone.Hand)]
    [InlineData(P1Turn.Theirs, false, Zone.Graveyard)]
    [InlineData(P1Turn.Mine, true, Zone.Graveyard)]
    public void Cloud_Cover_hides_what_an_opponent_aims_at(P1Turn by, bool yes, Zone zone)
    {
        var game = Start(new Do("Mine", yes: yes), new Do("Mine"));
        var mine = Mine(game);
        Play(game, "Cloud Cover", "{2}{W}{U}");
        Cast(game, "Shock", by == P1Turn.Theirs ? P1 : P0);
        Assert.Equal(zone, In(game, mine));
    }

    public enum P1Turn { Mine, Theirs }

    [Fact]
    public void Cloud_Cover_hides_from_abilities_too_but_not_itself()
    {
        var game = Start(new Do(), new Do("Cloud Cover|Stone"));
        var stone = Stone(game);
        var it = Play(game, "Cloud Cover", "{2}{W}{U}");
        Cast(game, "Disenchant", P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        it = Put(game, "Cloud Cover");
        var icy = Put(game, "Icy Manipulator", P1);
        game.MoveToZone(it, Zone.Exile);
        it = Put(game, Named("Cloud Cover"), P0);
        Use(game, icy, by: P1);
        Assert.Equal((Zone.Battlefield, Zone.Hand), (In(game, it), In(game, stone)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cunning_Evasion_returns_a_blocked_creature(bool yes)
    {
        var game = Start(new Do("Free", yes: yes));
        var (blocked, free, foe) = (Mine(game), Mine(game, name: "Free"), Foe(game));
        Play(game, "Cunning Evasion", "{1}{U}");
        Fight(game, [blocked, free], (foe, blocked));
        Assert.Equal((yes ? Zone.Hand : Zone.Graveyard, yes ? Zone.Battlefield : Zone.Graveyard, Zone.Battlefield, 18), (In(game, blocked), In(game, foe), In(game, free), Life(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Epharas_Enlightenment_returns_when_a_creature_enters(bool yes)
    {
        var game = Start(new Do("Mine", yes: yes));
        var mine = Mine(game);
        var it = Play(game, "Ephara's Enlightenment", "{1}{W}{U}");
        Assert.Equal(("3/3", 1, true), (PT(game, mine), Counters(game, mine), Has(game, mine, "Flying")));
        Arrives(game, Body("Foe"), P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Arrives(game, Body("Friend"));
        Assert.Equal((yes ? Zone.Hand : Zone.Battlefield, "3/3", !yes), (In(game, it), PT(game, mine), Has(game, mine, "Flying")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Voidmage_Husher_hushes_an_ability_and_slips_away_with_your_next_spell(bool yes)
    {
        var game = Start(new Do("Prodigal Pyromancer", yes: yes), new Do("Mine"));
        var (mine, pinger) = (Mine(game, 2, 9), Put(game, "Prodigal Pyromancer", P1));
        game.Take(Abilities(game, pinger, P1).Single(), P1);
        var it = As(game, "Voidmage Husher", "{3}{U}");
        Assert.Equal((0, Zone.Battlefield), (Damage(game, mine), In(game, it)));
        Cast(game, "Opt", P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Cast(game, "Opt");
        Assert.Equal(yes ? Zone.Hand : Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("Opt", Step.Main1, true, true)]
    [InlineData("Opt", Step.Main2, true, true)]
    [InlineData("Opt", Step.Main1, false, false)]
    [InlineData("Opt", Step.Upkeep, true, false)]
    [InlineData("Divination", Step.Main1, true, false)]
    public void Dovins_Acuity_returns_for_an_instant_in_your_main_phase(string spell, Step step, bool yes, bool returned)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Dovin's Acuity", "{1}{W}{U}");
        Assert.Equal((22, 1), (Life(game), Hand(game)));
        Turn(game, P1);
        Cast(game, "Opt");
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0);
        Begin(game, step);
        Cast(game, spell);
        Assert.Equal(returned ? Zone.Hand : Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("Spirit", true, true)]
    [InlineData("Spirit", false, false)]
    [InlineData("Arcane", true, true)]
    [InlineData("Bear", true, false)]
    public void Kemuri_Onna_takes_a_card_and_returns_with_a_spirit_or_arcane_spell(string type, bool yes, bool returned)
    {
        var game = Start(new Do("P1", yes: yes));
        var theirs = Held(game, Body("Theirs"), P1);
        var it = Play(game, "Kemuri-Onna", "{4}{B}");
        Assert.Equal((Zone.Graveyard, "3/3"), (In(game, theirs), PT(game, it)));
        if (type == "Arcane") Cast(game, "Lava Spike");
        else Cast(game, Body("Spell", type: type));
        Assert.Equal(returned ? Zone.Hand : Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(0, "{8}")]
    [InlineData(3, "{5}")]
    public void Gate_Colossus_is_cheaper_for_gates_and_strides_past_the_small(int gates, string mana)
    {
        var game = Start();
        for (var i = 0; i < gates; i++) game.Emit(new Tapped(Put(game, "Azorius Guildgate")));
        Put(game, "Azorius Guildgate", P1);
        var it = Play(game, "Gate Colossus", mana);
        var (small, big) = (Foe(game, 2, 9), Foe(game, 3, 9));
        Fight(game, [it], (small, it));
        Assert.Equal(12, Life(game, P1));
        game.Emit(new Untapped(it));
        Fight(game, [it], (big, it));
        Assert.Equal((12, 8), (Life(game, P1), Damage(game, big)));
    }

    [Theory]
    [InlineData("Azorius Guildgate", true, true, true)]
    [InlineData("Azorius Guildgate", true, false, false)]
    [InlineData("Azorius Guildgate", false, true, false)]
    [InlineData("Forest", true, true, false)]
    public void Gate_Colossus_returns_to_the_library_for_a_gate(string land, bool mine, bool yes, bool returned)
    {
        var game = Start(new Do(yes: yes));
        var it = Dead(game, "Gate Colossus");
        Enter(game, land, mine ? P0 : P1);
        Assert.Equal(returned ? Zone.Library : Zone.Graveyard, In(game, it));
        if (returned) Assert.Equal(it, Topmost(game));
    }

    [Theory]
    [InlineData(true, false, Zone.Hand)]
    [InlineData(false, false, Zone.Graveyard)]
    [InlineData(true, true, Zone.Graveyard)]
    public void Zodiac_Dragon_returns_to_your_hand_from_your_graveyard(bool yes, bool stolen, Zone zone)
    {
        var game = Start(new Do(yes: yes), new Do(yes: yes));
        var it = Play(game, "Zodiac Dragon", "{7}{R}{R}");
        if (stolen) game.Emit(new ControlChanged(it, P1));
        Dies(game, it);
        Assert.Equal((zone, 0), (In(game, it), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true, "Bear|Forest", "Battlefield,Battlefield,Hand")]
    [InlineData(true, "Forest", "Hand,Battlefield,Hand")]
    [InlineData(false, "Bear|Forest", "Hand,Hand,Hand")]
    public void Michelangelo_sneaks_in_and_brings_a_creature_and_a_land(bool yes, string wants, string zones)
    {
        var game = Start(new Do(wants, no: yes ? null : "onto the battlefield", few: true));
        ObjectId[] held = [Held(game, Body("Bear")), Held(game, Named("Forest")), Held(game, Thing("Stone", "{2}", "Artifact"))];
        var free = Mine(game, name: "Free");
        var it = Put(game, "Michelangelo, Improviser", zone: Zone.Hand);
        Declare(game, free);
        Assert.False(For(game, it, "{2}{G}{G}", Sneak));
        Combat(game, Step.DeclareBlockers, [free]);
        Assert.False(For(game, it, "{3}{G}", Sneak));
        As(game, it, "{2}{G}{G}", Sneak);
        Assert.Equal((Zone.Hand, true, true, "4/4"), (In(game, free), Tapped(game, it), game.State.Object(it).Attacking, PT(game, it)));
        Combat(game, Step.CombatDamage, [free]);
        Assert.Equal((16, zones), (Life(game, P1), Zones(game, held)));
    }

    [Fact]
    public void Michelangelo_is_cast_for_four()
    {
        var game = Start();
        Assert.False(Tapped(game, Play(game, "Michelangelo, Improviser", "{3}{G}")));
    }

    [Theory]
    [InlineData("Opt", "4/1", true, "4/1")]
    [InlineData("Divination", "4/1", true, "4/1")]
    [InlineData("Wizard", "4/1", true, "4/1")]
    [InlineData("Opt", "1/4", true, "1/4")]
    [InlineData("Opt", "4/1", false, "1/4")]
    [InlineData("Bear", "4/1", true, "1/4")]
    public void Master_of_Winds_turns_with_your_spells(string spell, string says, bool yes, string pt)
    {
        var game = Start(new Do(yes: yes, says: says));
        var it = Play(game, "Master of Winds", "{2}{U}{U}");
        Assert.Equal((1, 1, "1/4", true), (Hand(game), game.P0().Graveyard.Count, PT(game, it), Has(game, it, "Flying")));
        if (spell is "Wizard" or "Bear") Cast(game, Body("Spell", type: spell));
        else Cast(game, spell);
        Assert.Equal(pt, PT(game, it));
        Count(game, it, "+1/+1", 1);
        Assert.Equal(pt == "4/1" ? "5/2" : "2/5", PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/5", PT(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Everforger_copies_an_artifact_creature_or_equipment_each_turn(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "The Everforger", "{6}");
        Assert.Equal("4/5", PT(game, it));
        Cast(game, Thing("Stone", "{2}", "Artifact"));
        Cast(game, Body("Bear"));
        Assert.Equal((1, 1), (On(game, "Stone"), On(game, "Bear")));
        Cast(game, Body("Robot", types: "Artifact Creature", type: "Robot"));
        Assert.Equal((yes ? 2 : 1, yes ? 1 : 0), (On(game, "Robot"), Tokens(game).Count));
        Cast(game, "Bonesplitter");
        Assert.Equal(1, On(game, "Bonesplitter"));
        Turn(game, P1);
        Turn(game, P0);
        Cast(game, "Bonesplitter");
        Assert.Equal(yes ? 3 : 2, On(game, "Bonesplitter"));
    }

    [Theory]
    [InlineData(2, true, 0, "22:18")]
    [InlineData(2, false, 1, "21:19")]
    [InlineData(0, true, 0, "21:19")]
    public void Social_Snub_is_told_twice_in_company(int mine, bool yes, int left, string lives)
    {
        var game = Start(new Do(yes: yes));
        for (var i = 0; i < mine; i++) Mine(game);
        for (var i = 0; i < 3; i++) Foe(game);
        Play(game, "Social Snub", "{1}{W}{B}");
        Assert.Equal((left, lives.StartsWith("22") ? 1 : 2, lives), (On(game, "Mine"), On(game, "Foe", P1), Lives(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Frilled_Mystic_counters_a_spell(bool yes)
    {
        var game = Start(new Do("Big", yes: yes));
        Turn(game, P1);
        var big = Cast(game, Body("Big"), P1, settle: false);
        var it = As(game, "Frilled Mystic", "{G}{G}{U}{U}");
        Assert.Equal((yes ? Zone.Graveyard : Zone.Battlefield, "3/2"), (In(game, big), PT(game, it)));
    }

    // ---- create tokens ----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Najeela_recruits_for_whoever_attacks_with_a_warrior(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var (bear, warrior, theirs) = (Mine(game), Mine(game, type: "Warrior"), Foe(game, type: "Warrior"));
        var it = Play(game, "Najeela, the Blade-Blossom", "{2}{R}");
        Declare(game, it, bear, warrior);
        Assert.Equal(yes ? "1/1 White Creature Warrior, 1/1 White Creature Warrior" : "", Made(game));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped && x.Attacking));
        Finish(game, [it, bear, warrior]);
        Assert.Equal(yes ? 11 : 13, Life(game, P1));
        Turn(game, P1);
        Declare(game, theirs);
        Assert.Equal(yes ? "1/1 White Creature Warrior" : "", Made(game, P1));
        Assert.Equal(yes ? 2 : 0, Tokens(game).Count);
    }

    [Fact]
    public void Najeela_goes_on_to_another_combat()
    {
        var game = Start(new Do(yes: false));
        var (bear, home) = (Mine(game), Mine(game));
        var it = Play(game, "Najeela, the Blade-Blossom", "{2}{R}");
        game.Emit(new Tapped(home));
        Assert.False(Offered(game, it, "{W}{U}{B}{R}{G}"));
        Declare(game, it, bear);
        Pay(game, it, "{W}{U}{B}{R}{G}");
        Assert.Equal((false, false, true), (Tapped(game, it), Tapped(game, bear), Tapped(game, home)));
        foreach (var keyword in new[] { "Trample", "Lifelink", "Haste" })
            Assert.Equal((true, true, false), (Has(game, it, keyword), Has(game, bear, keyword), Has(game, home, keyword)));
        Turn(game, P1);
        Assert.False(Has(game, bear, "Trample"));
    }

    /// <summary>Activates the source's ability once, as soon as it attacks.</summary>
    sealed class UsesIt(ObjectId source) : IDecisionMaker
    {
        readonly Do _rest = new(yes: false);
        bool _used;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (_used || decision is not ChooseAction choice || !state.Object(source).Attacking) return _rest.Decide(state, decision);
            _used = true;
            return DecisionResponse.Choose(choice.Options.FindIndex(x => x is ActivateAbility a && a.Source == source));
        }
    }

    [Fact]
    public void Najeela_attacks_twice_in_a_turn()
    {
        var game = Start(new UsesIt(new ObjectId(81)));
        Assert.Equal(new ObjectId(81), Put(game, "Najeela, the Blade-Blossom"));
        foreach (var land in new[] { "Plains", "Island", "Swamp", "Mountain", "Forest" }) Put(game, land);
        game.PlayTurn(P0);
        Assert.Equal((2, "26:14"), (game.StepsBegunThisTurn(Step.BeginCombat), Lives(game)));
    }

    [Theory]
    [InlineData(1, true, 2)]
    [InlineData(2, true, 1)]
    [InlineData(1, false, 1)]
    public void Sprouting_Phytohydra_sprouts_from_damage(int damage, bool yes, int left)
    {
        var game = Start(new Do(yes: yes));
        var foe = Foe(game);
        var it = Play(game, "Sprouting Phytohydra", "{4}{G}");
        Assert.True(Has(game, it, "Defender"));
        Hit(game, foe, it, damage);
        Assert.Equal((left, yes ? "0/2 Green Creature Hydra Plant Defender" : ""), (On(game, "Sprouting Phytohydra"), Made(game)));
        if (!yes) return;
        Hit(game, foe, Tokens(game)[0].Id, 1);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Basking_Broodscale_adapts_and_spawns(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Basking Broodscale", "{1}{G}");
        Assert.Equal("2/2 Colorless Creature Eldrazi Lizard", Looks(game, it));
        Pay(game, it, "{1}{G}");
        Assert.Equal(("3/3", yes ? "0/1 Colorless Creature Eldrazi Spawn" : ""), (PT(game, it), Made(game)));
        Use(game, it);
        Assert.Equal(("3/3", yes ? 1 : 0), (PT(game, it), Tokens(game).Count));
        Count(game, it, "+1/+1", 2);
        Count(game, it, "-1/-1", 1);
        Assert.Equal(yes ? 2 : 0, Tokens(game).Count);
        if (yes) Spent(game, Tokens(game)[0].Id);
    }

    /// <summary>An Eldrazi Spawn is sacrificed for a colorless mana.</summary>
    static void Spent(Game game, ObjectId spawn)
    {
        var (who, count) = (Whose(game, spawn), Tokens(game).Count);
        Pool(game, "", who);
        game.Take(Abilities(game, spawn, who).Single(), who);
        Settle(game);
        Assert.Equal((1, 1, count - 1), (game.State.Player(who).Pool.Total, game.State.Player(who).Pool.Colorless, Tokens(game).Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Pawn_of_Ulamog_spawns_for_the_dead_and_itself(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var (mine, foe, token) = (Mine(game), Foe(game), Token(game, P0));
        var it = Play(game, "Pawn of Ulamog", "{1}{B}{B}");
        Dies(game, token);
        Dies(game, foe);
        Assert.Equal("", Made(game));
        Dies(game, mine);
        Assert.Equal(yes ? "0/1 Colorless Creature Eldrazi Spawn" : "", Made(game));
        Dies(game, it);
        Assert.Equal(yes ? 2 : 0, Tokens(game).Count);
        if (yes) Spent(game, Tokens(game)[0].Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Awakening_Zone_spawns_in_your_upkeep(bool yes)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Awakening Zone", "{2}{G}");
        Turn(game, P1, Step.Upkeep);
        Assert.Empty(Tokens(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(yes ? "0/1 Colorless Creature Eldrazi Spawn" : "", Made(game));
        if (yes) Spent(game, Tokens(game)[0].Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sharding_Sphinx_makes_thopters_of_artifact_creatures_damage(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var (robot, bear) = (Put(game, Body("Robot", 1, 1, "Robot", types: "Artifact Creature"), P0), Mine(game));
        var it = Play(game, "Sharding Sphinx", "{4}{U}{U}");
        Hit(game, robot, P1, 1, combat: false);
        Assert.Equal("", Made(game));
        Fight(game, [robot, bear, it]);
        Assert.Equal((yes ? "1/1 Blue Artifact Creature Thopter Flying, 1/1 Blue Artifact Creature Thopter Flying" : "", true), (Made(game), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Luminous_Angel_makes_a_spirit_in_your_upkeep(bool yes)
    {
        var game = Start(new Do(yes: yes));
        Assert.True(Has(game, Play(game, "Luminous Angel", "{4}{W}{W}{W}"), "Flying"));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("", Made(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(yes ? "1/1 White Creature Spirit Flying" : "", Made(game));
    }

    [Theory]
    [InlineData("{1}{G}", true, true, "2/2 Green Creature Wolf")]
    [InlineData("{1}{U}", true, true, "1/1 Blue Creature Bird Flying")]
    [InlineData("{G}{U}", true, true, "1/1 Blue Creature Bird Flying, 2/2 Green Creature Wolf")]
    [InlineData("{1}{R}", true, true, "")]
    [InlineData("{G}{U}", false, true, "")]
    [InlineData("{G}{U}", true, false, "")]
    public void Fable_of_Wolf_and_Owl_tells_of_green_and_blue_spells(string cost, bool mine, bool yes, string made)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Fable of Wolf and Owl", mine ? "{3}{G}{G}{G}" : "{3}{U}{G}{U}");
        if (!mine) Turn(game, P1);
        Cast(game, Body("Spell", cost: cost), mine ? P0 : P1);
        Assert.Equal(made, Made(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bant_Sojourners_leave_a_soldier_cycled_or_dead(bool yes)
    {
        var game = Start(new Do(yes: yes));
        Cycle(game, "Bant Sojourners", "{2}{W}");
        Assert.Equal((yes ? "1/1 White Creature Soldier" : "", 1), (Made(game), Hand(game)));
        var it = Play(game, "Bant Sojourners", "{1}{G}{W}{U}");
        Assert.Equal(yes ? 1 : 0, Tokens(game).Count);
        Dies(game, it);
        Assert.Equal(yes ? 2 : 0, Tokens(game).Count);
        game.Discard(P0, Put(game, "Bant Sojourners", zone: Zone.Hand));
        Settle(game);
        Assert.Equal(yes ? 2 : 0, Tokens(game).Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Herd_Baloth_begets_a_beast_for_counters(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Herd Baloth", "{3}{G}{G}");
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        Count(game, it, "-1/-1", 1);
        Assert.Equal("", Made(game));
        Count(game, it, "+1/+1", 3);
        Assert.Equal(yes ? "4/4 Green Creature Beast" : "", Made(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Stonybrook_Schoolmaster_schools_a_merfolk_when_tapped(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var mine = Mine(game);
        var it = Play(game, "Stonybrook Schoolmaster", "{2}{W}");
        game.Tap(mine);
        Settle(game);
        Assert.Equal("", Made(game));
        game.Tap(it);
        Settle(game);
        game.Tap(it);
        Settle(game);
        Assert.Equal(yes ? "1/1 Blue Creature Merfolk Wizard" : "", Made(game));
        game.Untap(it);
        Declare(game, it);
        Assert.Equal(yes ? 2 : 0, Tokens(game).Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ogre_Slumlord_lets_rats_into_the_homes_of_the_dead(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var (mine, foe, token, rat) = (Mine(game), Foe(game), Token(game, P1), Foe(game, name: "Rat", type: "Rat"));
        var it = Play(game, "Ogre Slumlord", "{3}{B}{B}");
        Dies(game, token);
        Assert.Equal("", Made(game));
        Dies(game, foe);
        Dies(game, mine);
        Assert.Equal((yes ? "1/1 Black Creature Rat Deathtouch, 1/1 Black Creature Rat Deathtouch" : "", false), (Made(game), Has(game, rat, "Deathtouch")));
        Dies(game, it);
        Assert.Equal(yes ? "1/1 Black Creature Rat, 1/1 Black Creature Rat" : "", Made(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Wirewood_Hivemaster_raises_an_insect_for_each_other_elf(bool yes)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Wirewood Hivemaster", "{1}{G}");
        Token(game, P0, "Elf");
        Settle(game);
        Arrives(game, Body("Bear"));
        Assert.DoesNotContain("Insect", Made(game));
        Arrives(game, Body("Theirs", type: "Elf"), P1);
        Arrives(game, Body("Mine", type: "Elf"));
        Assert.Equal(yes ? "1/1 Green Creature Elf, 1/1 Green Creature Insect, 1/1 Green Creature Insect" : "1/1 Green Creature Elf", Made(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Prowess_of_the_Fair_replaces_your_dead_elves(bool yes)
    {
        var game = Start(new Do(yes: yes));
        ObjectId[] others = [Mine(game), Foe(game, type: "Elf"), Token(game, P0, "Elf"), Foe(game, name: "Lent", type: "Elf")];
        game.Emit(new ControlChanged(others[3], P0));
        var (elf, stolen) = (Mine(game, type: "Elf"), Mine(game, name: "Stolen", type: "Elf"));
        game.Emit(new ControlChanged(stolen, P1));
        var it = Play(game, "Prowess of the Fair", "{1}{B}");
        foreach (var id in others) Dies(game, id);
        Dead(game, Body("Discarded", type: "Elf"));
        Settle(game);
        Assert.Equal("", Made(game));
        Dies(game, elf);
        Assert.Equal(yes ? "1/1 Green Creature Elf Warrior" : "", Made(game));
        Dies(game, stolen);
        Assert.Equal(yes ? 2 : 0, Tokens(game).Count);
        Dies(game, it);
        Assert.Equal(yes ? 2 : 0, Tokens(game).Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Infested_Roothold_hatches_insects_from_their_artifacts(bool yes)
    {
        var game = Start(new Do(yes: yes), new Do("Infested Roothold|Mine"));
        var mine = Mine(game, 2, 9);
        var it = Play(game, "Infested Roothold", "{4}{G}");
        Assert.True(Has(game, it, "Defender"));
        Cast(game, Thing("Stone", "{2}", "Artifact"));
        Turn(game, P1);
        Cast(game, Body("Bear"), P1);
        Assert.Equal("", Made(game));
        Cast(game, "Icy Manipulator", P1);
        Assert.Equal(yes ? "1/1 Green Creature Insect" : "", Made(game));
        Use(game, game.State.Battlefield.Single(x => x.Card.Name == "Icy Manipulator").Id, by: P1);
        Assert.Equal((false, true), (Tapped(game, it), Tapped(game, mine)));
    }

    [Theory]
    [InlineData("{1}{U}", false, true, true)]
    [InlineData("{1}{U}", false, false, false)]
    [InlineData("{1}{U}", true, true, false)]
    [InlineData("{1}{G}", false, true, false)]
    public void Eyes_of_the_Wisent_answer_blue_spells_in_your_turn(string cost, bool theirTurn, bool yes, bool made)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Eyes of the Wisent", "{1}{G}");
        Cast(game, Body("Spell", cost: "{1}{U}"));
        if (theirTurn) Turn(game, P1);
        Cast(game, Body("Spell", cost: cost, keywords: "Flash"), P1);
        Assert.Equal(made ? "4/4 Green Creature Elemental" : "", Made(game));
    }

    [Theory]
    [InlineData("{1}{U}", true, true)]
    [InlineData("{1}{B}", true, true)]
    [InlineData("{1}{B}", false, false)]
    [InlineData("{1}{R}", true, false)]
    public void Snake_Pit_answers_blue_and_black_spells(string cost, bool yes, bool made)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Snake Pit", "{3}{G}");
        Cast(game, Body("Spell", cost: "{U}{B}"));
        Turn(game, P1);
        Cast(game, Body("Spell", cost: cost), P1);
        Assert.Equal(made ? "1/1 Green Creature Snake" : "", Made(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Darien_musters_a_soldier_for_each_damage(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var foe = Foe(game);
        var it = Play(game, "Darien, King of Kjeldor", "{4}{W}{W}");
        Hit(game, foe, it, 2);
        Hit(game, foe, P1, 2);
        Assert.Equal("", Made(game));
        Hit(game, foe, P0, 3, combat: false);
        Assert.Equal(yes ? "1/1 White Creature Soldier, 1/1 White Creature Soldier, 1/1 White Creature Soldier" : "", Made(game));
    }

    // ---- have it deal damage ----

    /// <summary>The name of what dealt damage last.</summary>
    static string Striker(Game game) => Name(game, game.Log.OfType<DamageDealt>().Last().Source.Value);

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Munitions_Expert_throws_what_the_goblins_have(bool yes, int damage)
    {
        var game = Start(new Do("Mine|Foe", yes: yes));
        Mine(game, name: "Goblin", type: "Goblin");
        Put(game, Body("Gear", type: "Goblin", types: "Kindred Artifact"), P0);
        Foe(game, name: "Theirs", type: "Goblin");
        var foe = Foe(game, 2, 9);
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, Play(game, "Munitions Expert", "{B}{R}")));
        Assert.Equal(damage, Damage(game, foe));
    }

    [Fact]
    public void Munitions_Expert_hits_a_planeswalker()
    {
        var game = Start(new Do("Ajani Goldmane"));
        var walker = Enter(game, "Ajani Goldmane", P1);
        Play(game, "Munitions Expert", "{B}{R}");
        Assert.Equal(3, Counters(game, walker, "loyalty"));
    }

    [Theory]
    [InlineData("Murasa Pyromancer", "{4}{R}{R}", "", "1 3")]
    [InlineData("Tajuru Archer", "{2}{G}", "Flying", "1 3")]
    [InlineData("Tajuru Archer", "{2}{G}", "", "0 0")]
    public void Murasa_Pyromancer_and_Tajuru_Archer_shoot_as_the_allies_gather(string name, string cost, string keywords, string damages)
    {
        var game = Start(new Do("Mine|Foe"));
        var foe = Foe(game, 2, 9, keywords: keywords);
        Foe(game, name: "Theirs", type: "Ally");
        Play(game, name, cost);
        Arrives(game, Body("Bear"));
        Arrives(game, Body("Enemy", type: "Ally"), P1);
        var first = Damage(game, foe);
        Arrives(game, Body("Friend", type: "Ally"));
        Assert.Equal(damages, $"{first} {Damage(game, foe)}");
        if (first > 0) Assert.Equal(name, Striker(game));
    }

    [Theory]
    [InlineData("Murasa Pyromancer")]
    [InlineData("Tajuru Archer")]
    [InlineData("Munitions Expert")]
    [InlineData("Geistcatcher's Rig")]
    [InlineData("Igneous Elemental")]
    public void Murasa_Pyromancer_Tajuru_Archer_Geistcatchers_Rig_and_Igneous_Elemental_may_hold_their_fire(string name)
    {
        var game = Start(new Do("Foe", yes: false));
        var foe = Foe(game, 2, 9, keywords: "Flying");
        Cast(game, name);
        Assert.Equal(0, Damage(game, foe));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Goblin_Razerunners_burn_lands_and_then_the_opponent(bool yes)
    {
        var game = Start(new Do("Forest|P1", yes: yes));
        ObjectId[] lands = [Put(game, "Forest"), Put(game, "Forest"), Put(game, "Plains", P1)];
        foreach (var land in lands) game.Emit(new Tapped(land));
        var it = Play(game, "Goblin Razerunners", "{2}{R}{R}");
        Pay(game, it, "{1}{R}");
        Pay(game, it, "{1}{R}");
        Assert.False(Offered(game, it, "{1}{R}"));
        Assert.Equal(("5/6", "Graveyard,Graveyard,Battlefield"), (PT(game, it), Zones(game, lands)));
        Go(game, Step.End);
        Assert.Equal(yes ? 18 : 20, Life(game, P1));
        Turn(game, P1, Step.End);
        Assert.Equal(yes ? 18 : 20, Life(game, P1));
    }

    [Theory]
    [InlineData(true, 18)]
    [InlineData(false, 20)]
    public void Ruination_Rioter_burns_for_your_dead_lands(bool yes, int life)
    {
        var game = Start(new Do("P1", yes: yes));
        foreach (var land in new[] { "Forest", "Swamp" }) Dead(game, land);
        Dead(game, "Forest", P1);
        Dead(game, Body("Bear"));
        var it = Play(game, "Ruination Rioter", "{R}{G}");
        Dies(game, it);
        Assert.Equal((life, 20), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData("P1", true, "20:17")]
    [InlineData("P0", true, "19:20")]
    [InlineData("P1", false, "20:20")]
    public void Vicious_Shadows_burn_a_player_for_the_cards_in_their_hand(string whom, bool yes, string lives)
    {
        var game = Start(new Do(whom, yes: yes));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Vicious Shadows", "{6}{R}");
        for (var i = 0; i < 3; i++) Held(game, Body("Card"), P1);
        Held(game, Body("Card"));
        Dies(game, foe);
        Assert.Equal(lives, Lives(game));
        Dies(game, mine);
        Assert.Equal(lives switch { "20:17" => "20:14", "19:20" => "18:20", _ => lives }, Lives(game));
    }

    [Theory]
    [InlineData("Ronin Cliffrider", "{3}{R}{R}", true, "1 1 0")]
    [InlineData("Ronin Cliffrider", "{3}{R}{R}", false, "0 0 0")]
    [InlineData("Scalding Salamander", "{2}{R}", true, "1 0 0")]
    [InlineData("Scalding Salamander", "{2}{R}", false, "0 0 0")]
    public void Ronin_Cliffrider_and_Scalding_Salamander_scorch_the_defenders(string name, string cost, bool yes, string damages)
    {
        var game = Start(new Do(yes: yes));
        var (foe, flier, mine) = (Foe(game, 1, 9), Foe(game, 1, 9, keywords: "Flying"), Mine(game, 1, 9));
        var it = Play(game, name, cost);
        Declare(game, it);
        Assert.Equal(damages, Damages(game, foe, flier, mine));
        Combat(game, Step.DeclareBlockers, [it], (foe, it));
        Assert.Equal(name == "Ronin Cliffrider" ? "3/3" : "2/1", PT(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Skirk_Commando_follows_its_blow_with_another(bool yes)
    {
        var game = Start(new Do("Mine|Foe", yes: yes));
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 2, 9));
        Assert.Equal("2/1", PT(game, Play(game, "Skirk Commando", "{1}{R}{R}")));
        var it = Morph(game, "Skirk Commando", "{2}{R}");
        game.Emit(new SummoningSicknessCleared(P0));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal("0 0", Damages(game, mine, foe));
        Fight(game, [it]);
        Assert.Equal((17, yes ? "0 2" : "0 0"), (Life(game, P1), Damages(game, mine, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Slice_and_Dice_deals_four_or_one_to_each_creature(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 2, 9));
        var card = Put(game, "Slice and Dice", zone: Zone.Hand);
        Pay(game, card, "{2}{R}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((yes ? "1 1" : "0 0", 0), (Damages(game, mine, foe), Hand(game)));
        Settle(game);
        Assert.Equal(1, Hand(game));
        Play(game, "Slice and Dice", "{4}{R}{R}");
        Assert.Equal(yes ? "5 5" : "4 4", Damages(game, mine, foe));
    }

    [Theory]
    [InlineData("Deem Worthy", "{3}{R}", true, 2)]
    [InlineData("Deem Worthy", "{3}{R}", false, 0)]
    [InlineData("Jund Sojourners", "{2}{R}", true, 1)]
    [InlineData("Jund Sojourners", "{2}{R}", false, 0)]
    public void Deem_Worthy_and_Jund_Sojourners_sting_as_they_are_cycled(string name, string cost, bool yes, int damage)
    {
        var game = Start(new Do("Foe", yes: yes));
        var (foe, mine) = (Foe(game, 2, 9), Mine(game, 2, 9));
        Cycle(game, name, cost);
        Assert.Equal(($"{damage} 0", 1), (Damages(game, foe, mine), Hand(game)));
        if (damage > 0) Assert.Equal(name, Striker(game));
    }

    [Fact]
    public void Deem_Worthy_deals_seven()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 9);
        Turn(game, P1);
        Play(game, "Deem Worthy", "{4}{R}");
        Assert.Equal(7, Damage(game, foe));
    }

    [Theory]
    [InlineData("Jund Sojourners", "{B}{R}{G}", "3/2")]
    [InlineData("Goblin Arsonist", "{R}", "1/1")]
    public void Jund_Sojourners_and_Goblin_Arsonist_sting_as_they_die(string name, string cost, string pt)
    {
        foreach (var yes in new[] { true, false })
        {
            var game = Start(new Do("P1|Foe", yes: yes));
            Foe(game);
            var it = Play(game, name, cost);
            Assert.Equal((pt, 20), (PT(game, it), Life(game, P1)));
            Dies(game, it);
            Assert.Equal(yes ? 19 : 20, Life(game, P1));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Forerunner_of_the_Empire_finds_a_dinosaur_and_trembles_at_it(bool yes)
    {
        var game = Start(new Do("Bear|Rex", yes: yes));
        var (rex, _) = (Put(game, Body("Rex", 5, 5, "Dinosaur"), P0, Zone.Library), Put(game, Body("Bear"), P0, Zone.Library));
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 2, 9));
        var it = Play(game, "Forerunner of the Empire", "{3}{R}");
        Assert.Equal(yes, Topmost(game) == rex);
        Arrives(game, Body("Theirs", type: "Dinosaur"), P1);
        Assert.Equal("0 0", Damages(game, mine, foe));
        var dino = Arrives(game, Body("Trike", 5, 5, "Dinosaur"));
        Assert.Equal(yes ? "1 1 1 1" : "0 0 0 0", Damages(game, mine, foe, dino, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rage_Forger_arms_the_shamans_and_they_lash_out(bool yes)
    {
        var game = Start(new Do("P1", yes: yes));
        var (shaman, bear, theirs) = (Mine(game, name: "Shaman", type: "Shaman"), Mine(game), Foe(game, type: "Shaman"));
        var it = Play(game, "Rage Forger", "{2}{R}");
        Assert.Equal("3/3 2/2 2/2 2/2", PTs(game, shaman, bear, theirs, it));
        Declare(game, bear);
        Assert.Equal(20, Life(game, P1));
        Finish(game, [bear]);
        Declare(game, shaman);
        Assert.Equal(yes ? 17 : 18, Life(game, P1));
        if (yes) Assert.Equal("Shaman", Striker(game));
    }

    [Theory]
    [InlineData("Beast", true, true, 16)]
    [InlineData("Beast", true, false, 20)]
    [InlineData("Beast", false, true, 20)]
    [InlineData("Bear", true, true, 20)]
    public void Aether_Charge_lets_a_beast_charge_the_opponent(string type, bool mine, bool yes, int life)
    {
        var game = Start(new Do("P0|P1", yes: yes));
        Play(game, "Aether Charge", "{4}{R}");
        Arrives(game, Body("Newcomer", type: type), mine ? P0 : P1);
        Assert.Equal((life, 20), (Life(game, P1), Life(game)));
        if (life < 20) Assert.Equal("Newcomer", Striker(game));
    }

    [Theory]
    [InlineData(true, true, 19)]
    [InlineData(true, false, 20)]
    [InlineData(false, true, 19)]
    public void Karplusan_Wolverine_bites_when_blocked(bool blocked, bool yes, int life)
    {
        var game = Start(new Do("P1", yes: yes));
        var foe = Foe(game);
        var it = Play(game, "Karplusan Wolverine", "{R}");
        Assert.Contains("Snow", game.State.Object(it).Card.Supertypes);
        Fight(game, [it], blocked ? [(foe, it)] : []);
        Assert.Equal((life, !blocked), (Life(game, P1), In(game, it) == Zone.Battlefield));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Hissing_Iguanar_spits_for_each_other_death(bool yes)
    {
        var game = Start(new Do("P1", yes: yes));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Hissing Iguanar", "{2}{R}");
        Dies(game, foe);
        Dies(game, mine);
        Dies(game, it);
        Assert.Equal(yes ? 18 : 20, Life(game, P1));
    }

    [Theory]
    [InlineData(5, true, true, 15)]
    [InlineData(5, true, false, 20)]
    [InlineData(4, true, true, 20)]
    [InlineData(5, false, true, 20)]
    public void Where_Ancients_Tread_the_ground_shakes_for_five(int power, bool mine, bool yes, int life)
    {
        var game = Start(new Do("P1", yes: yes));
        Play(game, "Where Ancients Tread", "{4}{R}");
        Arrives(game, Body("Newcomer", power, 1), mine ? P0 : P1);
        Assert.Equal(life, Life(game, P1));
        if (life < 20) Assert.Equal("Where Ancients Tread", Striker(game));
    }

    [Theory]
    [InlineData(0, "{4}{R}{R}")]
    [InlineData(1, "{2}{R}{R}")]
    [InlineData(2, "{2}{R}{R}")]
    public void Igneous_Elemental_is_cheaper_with_a_dead_land_and_burns_a_creature(int lands, string mana)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 9);
        for (var i = 0; i < lands; i++) Dead(game, "Forest");
        Dead(game, "Forest", P1);
        Dead(game, Body("Bear"));
        Assert.Equal("4/3", PT(game, Play(game, "Igneous Elemental", mana)));
        Assert.Equal(2, Damage(game, foe));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Boggart_Shenanigans_avenge_each_other_goblin(bool yes)
    {
        var game = Start(new Do("P1", yes: yes));
        var (goblin, token, bear, theirs) = (Mine(game, type: "Goblin"), Token(game, P0, "Goblin"), Mine(game), Foe(game, type: "Goblin"));
        var it = Play(game, "Boggart Shenanigans", "{2}{R}");
        Dies(game, bear);
        Dies(game, theirs);
        Assert.Equal(20, Life(game, P1));
        Dies(game, goblin);
        Dies(game, token);
        Assert.Equal(yes ? 18 : 20, Life(game, P1));
        Dies(game, it);
        Assert.Equal(yes ? 18 : 20, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Razormane_Masticore_burns_a_creature_in_your_draw_step(bool yes)
    {
        var game = Start(new Do("Foe|Card", no: yes ? null : "damage"));
        var (foe, card) = (Foe(game, 2, 9), Held(game, Body("Card")));
        var it = Play(game, "Razormane Masticore", "{5}");
        Assert.True(Has(game, it, "FirstStrike"));
        Turn(game, P1, Step.Upkeep, Step.Draw);
        Assert.Equal((Zone.Hand, 0), (In(game, card), Damage(game, foe)));
        Turn(game, P0, Step.Upkeep, Step.Draw);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, yes ? 3 : 0), (In(game, card), In(game, it), Damage(game, foe)));
    }

    [Fact]
    public void Razormane_Masticore_is_sacrificed_without_a_card()
    {
        var game = Start();
        var it = Put(game, "Razormane Masticore");
        Go(game, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(true, 19)]
    [InlineData(false, 20)]
    public void Kyren_Sniper_shoots_in_your_upkeep(bool yes, int life)
    {
        var game = Start(new Do("P1", yes: yes));
        Play(game, "Kyren Sniper", "{2}{R}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(20, Life(game, P1));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Geistcatchers_Rig_brings_a_flier_down()
    {
        var game = Start(new Do("Walker|Foe"));
        var (walker, flier) = (Foe(game, 2, 9, "Walker"), Foe(game, 2, 9, keywords: "Flying"));
        Assert.Equal("4/5", PT(game, Play(game, "Geistcatcher's Rig", "{6}")));
        Assert.Equal("0 4", Damages(game, walker, flier));
    }

    [Theory]
    [InlineData("Elf", true, true, "0 2")]
    [InlineData("Elf", true, false, "0 0")]
    [InlineData("Elf", false, true, "0 0")]
    [InlineData("Bear", true, true, "0 0")]
    public void Lys_Alana_Bowmaster_shoots_a_flier_for_each_elf_spell(string type, bool mine, bool yes, string damages)
    {
        var game = Start(new Do("Walker|Foe", yes: yes));
        var (walker, flier) = (Foe(game, 2, 9, "Walker"), Foe(game, 2, 9, keywords: "Flying"));
        var it = Play(game, "Lys Alana Bowmaster", "{2}{G}");
        Assert.Equal(("0 0", true), (Damages(game, walker, flier), Has(game, it, "Reach")));
        if (!mine) Turn(game, P1);
        Cast(game, Body("Spell", type: type), mine ? P0 : P1);
        Assert.Equal(damages, Damages(game, walker, flier));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Jennifer_Walters_becomes_the_Sensational_She_Hulk_who_hits_back(bool yes)
    {
        var game = Start(new Do("P1", yes: yes));
        var shock = Put(game, "Shock", P1, Zone.Hand);
        Assert.True(CanCast(game, shock, P1));
        var it = Play(game, "Jennifer Walters // The Sensational She-Hulk", "{1}{W}");
        Assert.False(CanCast(game, shock, P1));
        OnlyAsASorcery(game, it, "{3}{G}{W}{W}");
        Pay(game, it, "{3}{G}{W}{W}");
        Assert.Equal(("6/6", true, true, "The Sensational She-Hulk"), (PT(game, it), Has(game, it, "Reach"), Has(game, it, "Trample"), Name(game, it)));
        Assert.False(CanCast(game, shock, P1));
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 2, 9));
        Hit(game, mine, foe, 3);
        Assert.Equal(20, Life(game, P1));
        Hit(game, foe, mine, 3);
        Hit(game, foe, mine, 1);
        Assert.Equal(yes ? 17 : 20, Life(game, P1));
        Turn(game, P1);
        Assert.True(CanCast(game, shock, P1));
        Hit(game, foe, mine, 2);
        Assert.Equal(yes ? 15 : 20, Life(game, P1));
    }

    /// <summary>Says no to the first question with these words, and yes from then on.</summary>
    sealed class NoAtFirst(string wants, string to) : IDecisionMaker
    {
        readonly Do _rest = new(wants);
        bool _refused;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (_refused || decision is not YesNo || !decision.Prompt.Contains(to, StringComparison.OrdinalIgnoreCase)) return _rest.Decide(state, decision);
            _refused = true;
            return new DecisionResponse(Yes: false);
        }
    }

    [Fact]
    public void The_Everforger_declined_once_may_still_copy_this_turn()
    {
        var game = Start(new NoAtFirst("", "copy"));
        Put(game, "The Everforger");
        foreach (var made in new[] { 0, 1, 1 })
        {
            Cast(game, Body("Robot", types: "Artifact Creature", type: "Robot"));
            Assert.Equal(made, Tokens(game).Count);
        }
    }

    [Fact]
    public void The_Reaper_declined_once_may_still_reap_this_turn()
    {
        var game = Start(new NoAtFirst("", "onto the battlefield"));
        ObjectId[] foes = [Foe(game, 3, 3), Foe(game, 3, 3), Foe(game, 3, 3)];
        foreach (var foe in foes) game.Emit(new CountersChanged(foe, "-1/-1", 1));
        game.MoveToZone(Put(game, "The Reaper, King No More", zone: Zone.Hand), Zone.Battlefield);
        foreach (var foe in foes) Dies(game, foe);
        Assert.Equal("Graveyard,Battlefield,Graveyard", Zones(game, foes));
    }

    [Fact]
    public void The_Sensational_She_Hulk_declined_once_may_still_hit_back_this_turn()
    {
        var game = Start(new NoAtFirst("P1", "damage"));
        var (mine, foe) = (Mine(game, 2, 9), Foe(game));
        var it = Put(game, "Jennifer Walters // The Sensational She-Hulk");
        game.Transform(it);
        foreach (var life in new[] { 20, 18, 18 })
        {
            Hit(game, foe, mine, 2);
            Assert.Equal(life, Life(game, P1));
        }
    }

    // ---- siblings of what was mended ----

    [Theory]
    [InlineData("Foe|Curse of the Pierced Heart", false)]
    [InlineData("P1|Curse of the Pierced Heart", true)]
    public void Ardenn_hands_a_curse_to_a_player(string wants, bool moved)
    {
        var game = Start(new Do(wants, few: true));
        Foe(game);
        var curse = Put(game, "Curse of the Pierced Heart", zone: Zone.Hand);
        game.MoveToZone(curse, Zone.Battlefield, P0, attachToPlayer: P0);
        Put(game, "Ardenn, Intrepid Archaeologist");
        Go(game, Step.BeginCombat);
        Assert.Equal((Zone.Battlefield, moved ? P1 : P0), (In(game, curse), game.State.Object(curse).AttachedToPlayer));
    }

    [Theory]
    [InlineData("Beatrix, Loyal General", "Mine|Bonesplitter", true, false)]
    [InlineData("Beatrix, Loyal General", "Mine|Bonesplitter|Loxodon Warhammer", true, true)]
    [InlineData("Battlefield Improvisation", "Mine|Loxodon Warhammer", false, true)]
    [InlineData("Armed and Armored", "Mine|Bonesplitter", true, false)]
    public void Beatrix_Battlefield_Improvisation_and_Armed_and_Armored_attach_what_you_choose(string name, string wants, bool splits, bool hammers)
    {
        var game = Start(new Do(wants, few: true));
        var mine = Mine(game, type: "Dwarf");
        var (splitter, hammer) = (Put(game, "Bonesplitter"), Put(game, "Loxodon Warhammer"));
        if (name.StartsWith("Beatrix")) Enter(game, name);
        else if (name.StartsWith("Battle")) Declare(game, mine);
        if (name.StartsWith("Beatrix")) Go(game, Step.BeginCombat);
        else Cast(game, name);
        Assert.Equal((splits ? mine : null, hammers ? mine : null), (On(game, splitter), On(game, hammer)));
    }

    [Theory]
    [InlineData("Genju of the Cedars", "Forest", true, Zone.Hand)]
    [InlineData("Genju of the Cedars", "Forest", false, Zone.Graveyard)]
    [InlineData("Genju of the Falls", "Island", true, Zone.Hand)]
    [InlineData("Genju of the Fens", "Swamp", true, Zone.Hand)]
    [InlineData("Genju of the Fields", "Plains", true, Zone.Hand)]
    [InlineData("Genju of the Spires", "Mountain", true, Zone.Hand)]
    [InlineData("Genju of the Realm", "Forest", true, Zone.Hand)]
    public void A_Genju_returns_as_its_land_is_put_into_a_graveyard(string name, string land, bool yes, Zone zone)
    {
        var game = Start(new Do(land, yes: yes));
        var (enchanted, other) = (Put(game, land), Put(game, land));
        var it = Wear(game, name, enchanted);
        Dies(game, other);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Dies(game, enchanted);
        Assert.Equal(zone, In(game, it));
    }

    [Theory]
    [InlineData("Bear", Zone.Battlefield)]
    [InlineData("Elf", Zone.Graveyard)]
    public void Reins_of_the_Vinesteed_remember_a_token(string type, Zone zone)
    {
        var game = Start(new Do("Token|Kin"));
        var token = Token(game, P0);
        var it = Wear(game, "Reins of the Vinesteed", token);
        Foe(game, name: "Kin", type: type);
        Dies(game, token);
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Minn_measures_an_illusion_as_it_last_was()
    {
        var game = Start(new Do("Four|Three"));
        ObjectId[] held = [Held(game, Body("Four", cost: "{3}{G}")), Held(game, Body("Three", cost: "{2}{G}"))];
        Put(game, "Minn, Wily Illusionist");
        var illusion = Mine(game, 1, 1, type: "Illusion");
        Count(game, illusion, "+1/+1", 2);
        Dies(game, illusion);
        Assert.Equal("Hand,Battlefield", Zones(game, held));
    }
}
