using System.Collections.Immutable;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 036: spells that ask as they resolve what was sacrificed, spent, cast, destroyed or won, and whether their target or the turn is such a one.</summary>
public sealed class Parcel036Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but takes the next of <see cref="Aims"/> where that name is offered, and answers prompts with a part of <see cref="Picks"/> so ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest = rest;

        public readonly List<Decision> Asked = [];

        public readonly Dictionary<string, string> Picks = new() { ["Scry"] = "" };

        public readonly Queue<string> Aims = [];

        /// <summary>What is cast as soon as a turn that is played lets it be.</summary>
        public ObjectId? Plan;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseAction act && Plan is { } plan && act.Options.FindIndex(x => x is CastSpell { Alternative: -1 } cast && cast.Card == plan) is >= 0 and var at)
            {
                Plan = null;
                return DecisionResponse.Choose(at);
            }
            if (decision is ChooseTargets aimed && Aims.TryPeek(out var aim) && aimed.Candidates.Where(x => Name(state, x) == aim).ToList() is { Count: > 0 } hit)
            {
                Aims.Dequeue();
                return DecisionResponse.Of(hit.Take(1));
            }
            foreach (var (part, pick) in Picks)
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                    switch (decision)
                    {
                        case ChooseTargets targets:
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
                        case YesNo: return new DecisionResponse(Yes: pick != "no");
                        case ChooseNumber: return new DecisionResponse(Number: int.Parse(pick));
                        case ChooseOne one: return DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Contains(pick, StringComparison.OrdinalIgnoreCase))));
                    }
            return Rest.Decide(state, decision);
        }
    }

    static string Name(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value)?.Card.Name : null;

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Game, Mind[]> _minds = [];

    static Game Start(Do first = null, Do second = null)
    {
        Mind[] minds = [new(first ?? new Do()), new(second ?? new Do())];
        var game = CardPlay.Start(minds[0], minds[1]);
        _agents.AddOrUpdate(game, [minds[0].Rest, minds[1].Rest]);
        _minds.Add(game, minds);
        return game;
    }

    static Mind Of(Game game, PlayerId? who = null) => _minds.GetValue(game, _ => null)[(who ?? P0).Value];

    /// <summary>From now on this is the answer to prompts with that part.</summary>
    static void Say(Game game, string part, string pick, PlayerId? who = null) => Of(game, who).Picks[part] = pick;

    /// <summary>From now on this player answers so.</summary>
    static void Wants(Game game, Do what, PlayerId? who = null)
    {
        Of(game, who).Rest = what;
        _agents.AddOrUpdate(game, [Of(game, P0).Rest, Of(game, P1).Rest]);
    }

    /// <summary>The names offered by the first choice of objects or players whose prompt has this part.</summary>
    static string Offer(Game game, string part = "", PlayerId? who = null) =>
        Of(game, who).Asked.OfType<ChooseTargets>().FirstOrDefault(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase)) is { } asked ? string.Join(",", asked.Candidates.Select(x => Name(game.State, x)).Order(StringComparer.Ordinal)) : null;

    /// <summary>The names offered by the last such choice.</summary>
    static string LastOffer(Game game) => string.Join(",", Of(game).Asked.OfType<ChooseTargets>().Last().Candidates.Select(x => Name(game.State, x)).Order(StringComparer.Ordinal));

    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}", string keywords = "") => Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}", string keywords = "") => Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    static CardDefinition Rock(string name = "Rock", string cost = "{1}") => Thing(name, cost, "Artifact");

    static CardDefinition Car(string name = "Car") => Rock(name, "{2}") with { Subtypes = ["Vehicle"] };

    static CardDefinition Rune(string name = "Rune", string cost = "{2}{W}") => Thing(name, cost, "Enchantment");

    static CardDefinition Robot(string name = "Robot", string cost = "{2}") => Body(name, type: "Construct", cost: cost) with { Types = ["Artifact", "Creature"] };

    static CardDefinition Walker(string name = "Walker", string type = "Dack", string cost = "{3}", int loyalty = 6) => Thing(name, cost, "Planeswalker") with { Subtypes = [type], Loyalty = loyalty };

    static CardDefinition Legend(CardDefinition card) => card with { Supertypes = ["Legendary"] };

    /// <summary>An instant that does nothing.</summary>
    static CardDefinition Spark(string name = "Spark", string cost = "{1}") => Thing(name, cost, "Instant");

    static ObjectId Bury(Game game, CardDefinition card, PlayerId? who = null) => Put(game, card, who ?? P0, Zone.Graveyard);

    static ObjectId Hold(Game game, CardDefinition card, PlayerId? who = null) => Put(game, card, who ?? P0, Zone.Hand);

    static ObjectId Hold(Game game, string card, PlayerId? who = null) => Hold(game, Named(card), who);

    /// <summary>Lands that are tapped, so that they pay for nothing.</summary>
    static ObjectId[] Lands(Game game, int count, string name = "Forest", PlayerId? who = null)
    {
        ObjectId[] lands = [.. Enumerable.Range(0, count).Select(_ => Put(game, name, who))];
        Tire(game, lands);
        return lands;
    }

    static void Tire(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    /// <summary>Puts cards that do nothing on top of a library, the first one topmost: "Ox:3" is a creature of mana value 3, "Rune:1:Instant" a card of that type, and a basic land is itself.</summary>
    static ObjectId[] Deck(Game game, string cards, PlayerId? of = null)
    {
        var ids = cards.Split(' ').Reverse().Select(x => x.Split(':')).Select(x => Top(game, x.Length == 1 ? Named(x[0]) : x.Length == 2 ? Creature(x[0], cost: $"{{{x[1]}}}") : Thing(x[0], $"{{{x[1]}}}", x[2].Split('+')), of)).ToArray();
        return [.. ids.Reverse()];
    }

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name));

    static string Sorted(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name).Order(StringComparer.Ordinal));

    static string Tops(Game game, int count, PlayerId? of = null) => Names(game, game.State.Player(of ?? P0).Library.Take(count));

    static string Bottoms(Game game, int count, PlayerId? of = null) => Sorted(game, game.State.Player(of ?? P0).Library.TakeLast(count));

    static string HandOf(Game game, PlayerId? of = null) => Sorted(game, game.State.Player(of ?? P0).Hand);

    static string GraveOf(Game game, PlayerId? of = null) => Sorted(game, game.State.Player(of ?? P0).Graveyard);

    static string Board(Game game, PlayerId? of = null) => Sorted(game, game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Id));

    /// <summary>How many cards were looked at by each scry so far.</summary>
    static string Scried(Game game, PlayerId? of = null) => string.Join(",", game.Log.OfType<Scryed>().Where(x => !x.Surveil && x.Player == (of ?? P0)).Select(x => x.Top.Count + x.Bottom.Count));

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "U"));

    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).GroupBy(x => x).Select(x => $"{x.Count()} {x.Key}").Order());

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static void Give(Game game, ObjectId id, PlayerId to)
    {
        game.Emit(new ControlChanged(id, to));
        Settle(game);
    }

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new PoolEmptied(P0));
        game.Emit(new PoolEmptied(P1));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps.DefaultIfEmpty(Step.Main1)) Combat(game, step, []);
    }

    /// <summary>These attack, and what triggers has resolved. Names all that attack.</summary>
    static string Declare(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        return Names(game, game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Id));
    }

    /// <summary>After <see cref="Declare"/>: these are the blocks wanted. Names all that block.</summary>
    static string Blocks(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        Combat(game, Step.DeclareBlockers, [], blocks);
        return Names(game, game.State.Battlefield.Where(x => x.Blocking is not null).Select(x => x.Id));
    }

    static void Strike(Game game)
    {
        Combat(game, Step.CombatDamage, []);
        Combat(game, Step.EndCombat, []);
        game.Emit(new CombatEnded());
    }

    /// <summary>A way to cast a card for just this mana: for its mana cost, or "alt" for another cost its text offers, or by a keyword ("with escape").</summary>
    static CastSpell Way(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null)
    {
        var who = by ?? P0;
        Pool(game, mana, who);
        game.Emit(new PriorityGiven(who));
        return game.LegalActions(who).OfType<CastSpell>().FirstOrDefault(x => x.Card == card
            && (way switch { null => x.Alternative == -1 && !x.Free, "alt" => x.Alternative >= 0, "back" => x.Alternative == Game.BackFaceCast, _ => Game.AlternativeName(x.Alternative) == way }));
    }

    /// <summary>Casts a card so, all the mana being spent, after seeing that less isn't enough (unless <paramref name="any"/>, where some of it is for the card's own question or its X).</summary>
    static ObjectId Spend(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null, bool settle = true, bool any = false)
    {
        var who = by ?? P0;
        if (!any)
            foreach (var less in TooLittle(mana)) Assert.Null(Way(game, card, less, way, who));
        var cast = Way(game, card, mana, way, who);
        Assert.True(cast is not null, "not offered");
        game.Take(cast, who);
        Assert.Equal(0, game.State.Player(who).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId Spend(Game game, CardDefinition card, string mana, string way = null, PlayerId? by = null, bool settle = true, bool any = false) => Spend(game, Hold(game, card, by), mana, way, by, settle, any);

    static ObjectId Spend(Game game, string card, string mana, string way = null, PlayerId? by = null, bool settle = true, bool any = false) => Spend(game, Named(card), mana, way, by, settle, any);

    /// <summary>The next coin comes up as told.</summary>
    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

    /// <summary>The cards a clash will reveal, by mana value.</summary>
    static ObjectId[] Duel(Game game, int ours, int yours) => [.. Deck(game, $"Ours:{ours}"), .. Deck(game, $"Yours:{yours}", P1)];

    // ---- The city's blessing, what was sacrificed, what the target is -----------------------------------------

    [Theory]
    [InlineData(8, "3/3")]
    [InlineData(9, "4/4")]
    public void Pride_of_Conquerors_gives_one_or_with_the_blessing_two(int lands, string size)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Lands(game, lands);
        Spend(game, "Pride of Conquerors", "{1}{W}");
        var late = Mine(game, name: "Late");
        Assert.Equal($"{size} 2/2 2/2", PTs(game, mine, foe, late));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(9, true, "Hand")]
    [InlineData(10, true, "Library")]
    [InlineData(10, false, "Hand")]
    public void Expel_from_Orazca_may_put_it_on_the_library_with_the_blessing(int lands, bool yes, string zone)
    {
        var game = Start(new Do("Foe", yes: yes));
        var foe = Foe(game);
        Give(game, foe, P0);
        Give(game, foe, P1);
        var mine = Lands(game, lands);
        Spend(game, "Expel from Orazca", "{1}{U}");
        Assert.Equal((zone, zone == "Library" ? "Foe" : "Plains", "Foe"), (In(game, foe).ToString(), Tops(game, 1, P1), Offer(game)));
        foreach (var land in mine.Take(5)) Dies(game, land);
        var second = Foe(game);
        Spend(game, "Expel from Orazca", "{1}{U}");
        Assert.Equal(zone, In(game, second).ToString());
    }

    [Theory]
    [InlineData("Paladin of Predation", 4)]
    [InlineData("Serra Angel", 2)]
    public void Hexgold_Slash_deals_four_to_a_creature_with_toxic(string foe, int damage)
    {
        var game = Start(new Do(foe));
        var it = Put(game, foe, P1);
        if (damage == 2) Count(game, it, "+1/+1", 4);
        Spend(game, "Hexgold Slash", "{R}");
        Assert.Equal((damage, 1), (Damage(game, it), game.Log.OfType<DamageDealt>().Count()));
    }

    [Fact]
    public void Reason_scries_three()
    {
        var game = Start();
        Deck(game, "A:1 B:1 C:1 D:1");
        Say(game, "Scry", "A|C");
        var it = Spend(game, Hold(game, "Reason // Believe"), "{U}");
        Assert.Equal(("3", "B,D", "A,C", Zone.Graveyard), (Scried(game), Tops(game, 2), Bottoms(game, 2), In(game, it)));
    }

    [Theory]
    [InlineData("Top:5", true, Zone.Battlefield)]
    [InlineData("Top:5", false, Zone.Hand)]
    [InlineData("Top:5:Artifact", true, Zone.Hand)]
    public void Believe_puts_a_creature_from_the_top_down_or_any_card_into_the_hand(string top, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var card = Deck(game, top)[0];
        var it = Hold(game, "Reason // Believe");
        Assert.Null(Way(game, it, "{4}{G}", "back"));
        Assert.Null(Way(game, it, "{4}{G}"));
        game.MoveToZone(it, Zone.Graveyard);
        Assert.Null(Way(game, it, "{U}"));
        Pool(game, "{4}{G}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal((zone, Zone.Exile, 0), (In(game, card), In(game, it), game.P0().Pool.Total));
    }

    /// <summary>A library of these cards alone.</summary>
    static ObjectId[] Only(Game game, params CardDefinition[] cards)
    {
        foreach (var id in game.P0().Library) game.MoveToZone(id, Zone.Exile);
        return [.. cards.Select(x => Top(game, x))];
    }

    [Theory]
    [InlineData("Lightning Bolt", true, "Graveyard", "Graveyard", 17)]
    [InlineData("Lightning Bolt", false, "Library", "Graveyard", 20)]
    [InlineData("Doom Blade", true, "Library", "Graveyard", 20)]
    [InlineData("Serra Angel", true, "Battlefield", "Graveyard", 20)]
    [InlineData("Forest", true, "Battlefield", "Hand", 20)]
    [InlineData("Forest", false, "Library", "Graveyard", 20)]
    public void Unexpected_Results_casts_or_puts_down_what_the_shuffled_library_shows(string top, bool yes, string zone, string spell, int life)
    {
        var game = Start(new Do("P1", yes: yes));
        var card = Only(game, Named(top))[0];
        var it = Spend(game, "Unexpected Results", "{2}{G}{U}");
        Assert.Equal((zone, spell, life), (In(game, card).ToString(), In(game, it).ToString(), Life(game, P1)));
        Assert.Contains(game.Log.OfType<LibraryShuffled>(), x => x.Player == P0 && x.EffectOf is not null);
    }

    [Theory]
    [InlineData("Junk", "Forest,Forest,Giant", 25)]
    [InlineData("", "", 20)]
    public void Nissas_Revelation_scries_five_and_draws_by_the_creature_on_top(string bottom, string hand, int life)
    {
        var game = Start();
        Top(game, Body("Giant", 3, 5));
        Top(game, Rock("Junk"));
        Say(game, "Scry", bottom);
        Spend(game, "Nissa's Revelation", "{5}{G}{G}");
        Assert.Equal(("5", hand, life), (Scried(game), HandOf(game), Life(game)));
    }

    [Theory]
    [InlineData("Car", "Foe", 1)]
    [InlineData("Rock", "Foe", 0)]
    [InlineData("Mine", "Truck", 0)]
    public void Hellish_Sideswipe_draws_for_a_vehicle_sacrificed(string paid, string target, int drawn)
    {
        var game = Start();
        foreach (var aim in new[] { target, paid }) Of(game).Aims.Enqueue(aim);
        var it = Hold(game, "Hellish Sideswipe");
        ObjectId[] foes = [Foe(game), Put(game, Car("Truck"), P1), Put(game, Rock("Stone"), P1)];
        Put(game, Rune(), P0);
        Assert.Null(Way(game, it, "{B}"));
        ObjectId[] mine = [Put(game, Car(), P0), Put(game, Rock(), P0), Mine(game)];
        Spend(game, it, "{B}");
        Assert.Equal((drawn, string.Join(",", new[] { "Hellish Sideswipe", paid }.Order()), target), (Hand(game), GraveOf(game), GraveOf(game, P1)));
        Assert.Equal("Car,Foe,Mine,Truck", Offer(game));
    }

    [Theory]
    [InlineData("Rock", "24:16")]
    [InlineData("Forest", "20:16")]
    public void Foundry_Helix_gains_four_for_an_artifact_sacrificed(string paid, string lives)
    {
        var game = Start(new Do($"{paid}|P1"));
        var it = Hold(game, "Foundry Helix");
        Assert.Null(Way(game, it, "{1}{R}{W}"));
        Put(game, Rock(), P0);
        Lands(game, 1);
        Spend(game, it, "{1}{R}{W}");
        Assert.Equal((lives, string.Join(",", new[] { "Foundry Helix", paid }.Order())), (Lives(game), GraveOf(game)));
    }

    [Theory]
    [InlineData("Thrull", "4/4", 1)]
    [InlineData("Bear", "2/2", 0)]
    public void Soul_Exchange_returns_one_stronger_for_a_Thrull_exiled(string type, string size, int counters)
    {
        var game = Start(new Do("Dead"));
        var it = Hold(game, "Soul Exchange");
        var dead = Bury(game, Body("Dead"));
        Assert.Null(Way(game, it, "{B}{B}"));
        var paid = Mine(game, type: type);
        Spend(game, it, "{B}{B}");
        Assert.Equal((Zone.Battlefield, Zone.Exile, size, counters), (In(game, dead), In(game, paid), PT(game, dead), Counters(game, dead, "+2/+2")));
    }

    [Theory]
    [InlineData("Elf Druid", "2 1/1 Green Creature Elf Warrior")]
    [InlineData("Bear", "")]
    public void Return_Upon_the_Tide_brings_two_Elves_with_an_Elf(string type, string made)
    {
        var game = Start(new Do("Dead"));
        var dead = Bury(game, Body("Dead", type: type));
        Spend(game, "Return Upon the Tide", "{4}{B}");
        Assert.Equal((Zone.Battlefield, made), (In(game, dead), Made(game)));
        var again = Bury(game, Body("Dead", type: type));
        var it = Hold(game, "Return Upon the Tide");
        Spend(game, it, "{2}", "foretell");
        Assert.Null(Way(game, it, "{3}{B}", "foretold"));
        Turn(game, P1);
        Turn(game, P0);
        Spend(game, it, "{3}{B}", "foretold");
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, made.Replace("2 ", "4 ")), (In(game, again), In(game, it), Made(game)));
    }

    [Theory]
    [InlineData("Cyclops", Zone.Graveyard)]
    [InlineData("Giant", Zone.Battlefield)]
    public void Eye_Gouge_destroys_a_Cyclops(string type, Zone zone)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 5, type: type);
        Spend(game, "Eye Gouge", "{B}");
        Assert.Equal(zone, In(game, foe));
        if (zone == Zone.Graveyard) return;
        Assert.Equal("4/4", PT(game, foe));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData("Zombie", 2)]
    [InlineData("Bear", 1)]
    public void Cemetery_Recruitment_draws_for_a_Zombie(string type, int hand)
    {
        var game = Start(new Do("Dead"));
        var dead = Bury(game, Body("Dead", type: type));
        Bury(game, Rock());
        Bury(game, Body("Other"), P1);
        Spend(game, "Cemetery Recruitment", "{1}{B}");
        Assert.Equal((Zone.Hand, hand), (In(game, dead), Hand(game)));
    }

    [Theory]
    [InlineData("Spider", 22)]
    [InlineData("Bear", 20)]
    public void Thwip_gains_two_life_with_a_Spider(string type, int life)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, type: type);
        Spend(game, "Thwip!", "{W}");
        Assert.Equal(("4/4", true, life), (PT(game, mine), Has(game, mine, "Flying"), Life(game)));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Flying")));
    }

    [Theory]
    [InlineData("Ally", "{1}{W}", "2")]
    [InlineData("Ally", "{1}{G}", "2")]
    [InlineData("Bear", "{1}{W}", "")]
    public void Stand_United_scries_two_with_an_Ally(string type, string mana, string scried)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, type: type);
        Spend(game, "Stand United", mana);
        Assert.Equal(("4/4", scried), (PT(game, foe), Scried(game)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Theory]
    [InlineData("Goblin", true)]
    [InlineData("Orc Shaman", true)]
    [InlineData("Bear", false)]
    public void Rush_the_Room_hastens_a_Goblin_or_an_Orc(string type, bool haste)
    {
        var game = Start(new Do("Runner"));
        var it = Hold(game, "Rush the Room");
        var runner = Spend(game, Body("Runner", type: type), "{1}{G}");
        Spend(game, it, "{R}");
        Assert.Equal(("3/2", true, haste), (PT(game, runner), Has(game, runner, "FirstStrike"), Has(game, runner, "Haste")));
        Assert.Equal(haste ? "Runner" : "", Declare(game, runner));
        Turn(game, P1);
        Assert.Equal(("2/2", false, false), (PT(game, runner), Has(game, runner, "FirstStrike"), Has(game, runner, "Haste")));
    }

    [Theory]
    [InlineData("Snow-Covered Forest", "20:19")]
    [InlineData("Forest", "20:20")]
    public void Icequake_hurts_the_controller_of_a_snow_land(string land, string lives)
    {
        var game = Start(new Do(land));
        var it = Put(game, land, P1);
        Foe(game);
        Spend(game, "Icequake", "{1}{B}{B}");
        Assert.Equal((Zone.Graveyard, lives, land), (In(game, it), Lives(game), Offer(game)));
    }

    [Theory]
    [InlineData(true, 25)]
    [InlineData(false, 20)]
    public void Gideons_Defeat_gains_five_for_a_Gideon(bool gideon, int life)
    {
        var game = Start(new Do("Foe"));
        var card = Body("Foe", 4, 4, gideon ? "Soldier Gideon" : "Soldier", "{W}");
        var foe = Put(game, gideon ? card with { Types = ["Creature", "Planeswalker"], Loyalty = 4 } : card, P1);
        var (idle, green) = (Foe(game, name: "Idle", cost: "{W}"), Foe(game, name: "Green"));
        var mine = Mine(game, name: "Guard", cost: "{W}");
        Turn(game, P1);
        Assert.Equal("Foe,Green", Declare(game, foe, green));
        Assert.Equal("Guard", Blocks(game, (mine, green)));
        Spend(game, "Gideon's Defeat", "{W}");
        Assert.Equal((Zone.Exile, life, "Foe,Guard"), (In(game, foe), Life(game), Offer(game)));
        Assert.Equal(Zone.Battlefield, In(game, idle));
    }

    [Theory]
    [InlineData("Chandra", 6, true, "Forest", "Chandra's Defeat,Old")]
    [InlineData("Chandra", 5, true, "Forest", "Chandra's Defeat,Old")]
    [InlineData("Chandra", 6, false, "Old", "Chandra's Defeat")]
    [InlineData("Jaya", 6, true, "Old", "Chandra's Defeat")]
    public void Chandras_Defeat_may_trade_a_card_for_a_Chandra(string type, int loyalty, bool yes, string hand, string graveyard)
    {
        var game = Start(new Do("Walker", yes: yes));
        var walker = Put(game, Walker(type: type, cost: "{2}{R}", loyalty: loyalty), P1);
        Put(game, Walker("Blue", cost: "{2}{U}"), P1);
        Foe(game, name: "Red", cost: "{R}");
        Foe(game);
        Hold(game, Rock("Old"));
        Spend(game, "Chandra's Defeat", "{R}");
        Assert.Equal(("Red,Walker", hand, graveyard, loyalty == 5 ? Zone.Graveyard : Zone.Battlefield), (Offer(game), HandOf(game), GraveOf(game), In(game, walker)));
        if (loyalty == 6) Assert.Equal(1, Counters(game, walker, "loyalty"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Built_to_Last_makes_an_artifact_creature_indestructible(bool artifact)
    {
        var game = Start(new Do("Robot|Mine"));
        var it = artifact ? Put(game, Robot(), P0) : Mine(game);
        Spend(game, "Built to Last", "{W}");
        Assert.Equal(("4/4", artifact), (PT(game, it), Has(game, it, "Indestructible")));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, it), Has(game, it, "Indestructible")));
    }

    [Theory]
    [InlineData("Robot", "4/4")]
    [InlineData("Mine", "2/2")]
    [InlineData("Forest", null)]
    public void Blacksmiths_Skill_shields_a_permanent_and_strengthens_an_artifact_creature(string name, string size)
    {
        var game = Start(new Do(name));
        var it = name == "Robot" ? Put(game, Robot(), P0) : name == "Mine" ? Mine(game) : Put(game, name);
        Spend(game, "Blacksmith's Skill", "{W}");
        Assert.Equal((true, true), (Has(game, it, "Hexproof"), Has(game, it, "Indestructible")));
        if (size is not null) Assert.Equal(size, PT(game, it));
        Turn(game, P1);
        Assert.Equal((false, false), (Has(game, it, "Hexproof"), Has(game, it, "Indestructible")));
        if (size is not null) Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData("Jace", "2")]
    [InlineData("Teferi", "")]
    public void Jaces_Defeat_counters_blue_and_scries_for_a_Jace(string type, string scried)
    {
        var game = Start(new Do("Walker"));
        Turn(game, P1);
        var it = Hold(game, "Jace's Defeat");
        var green = Spend(game, Spark("Green", "{G}"), "{G}", by: P1, settle: false);
        Assert.Null(Way(game, it, "{1}{U}"));
        ResolveTop(game);
        var spell = Spend(game, Walker(type: type, cost: "{1}{U}{U}"), "{1}{U}{U}", by: P1, settle: false);
        Spend(game, it, "{1}{U}");
        Assert.Equal((Zone.Graveyard, scried, Zone.Graveyard), (In(game, spell), Scried(game), In(game, green)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Glorious_Gale_tempts_for_a_legendary_spell(bool legendary)
    {
        var game = Start(new Do("Foe|Mine"));
        var mine = Mine(game);
        Turn(game, P1);
        var card = Body("Foe");
        var rock = Spend(game, Rock(), "{1}", by: P1, settle: false);
        var it = Hold(game, "Glorious Gale");
        Assert.Null(Way(game, it, "{1}{U}"));
        ResolveTop(game);
        var spell = Spend(game, legendary ? Legend(card) : card, "{1}{G}", by: P1, settle: false);
        Spend(game, it, "{1}{U}");
        Assert.Equal((Zone.Graveyard, legendary ? 1 : 0, legendary), (In(game, spell), game.P0().RingTempted, game.P0().RingBearer == mine));
        Assert.Equal((legendary, Zone.Battlefield), (Now(game, mine).Supertypes.Contains("Legendary"), In(game, rock)));
    }

    [Theory]
    [InlineData("main", 0)]
    [InlineData("combat", 2)]
    [InlineData("theirs", 2)]
    public void Dose_of_Dawnglow_blights_outside_your_main_phase(string when, int counters)
    {
        var game = Start(new Do("Dead|Mine"));
        var dead = Bury(game, Body("Dead", 3, 3));
        if (when == "theirs") Turn(game, P1);
        if (when == "combat") Declare(game);
        Say(game, "counter", "Dead");
        Spend(game, "Dose of Dawnglow", "{4}{B}");
        Assert.Equal((Zone.Battlefield, counters), (In(game, dead), Counters(game, dead, "-1/-1")));
    }

    [Theory]
    [InlineData(true, "TT")]
    [InlineData(false, "UT")]
    public void Zealous_Display_untaps_them_in_another_turn(bool yours, string taps)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        if (!yours) Turn(game, P1);
        Tire(game, mine, foe);
        Spend(game, "Zealous Display", "{2}{W}");
        Assert.Equal(("4/2 2/2", taps), (PTs(game, mine, foe), Turned(game, mine, foe)));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Mine_Collapse_is_cast_for_a_Mountain_in_your_turn()
    {
        var game = Start(new Do("Walker"));
        var (walker, foe) = (Put(game, Walker(), P1), Foe(game, 6, 6));
        var it = Hold(game, "Mine Collapse");
        Lands(game, 1);
        Assert.Null(Way(game, it, "", "alt"));
        var mountain = Lands(game, 2, "Mountain");
        Spend(game, it, "", "alt");
        Assert.Equal(("Forest,Mountain", 1, "Foe,Walker"), (Board(game), Counters(game, walker, "loyalty"), Offer(game, "target")));
        var second = Hold(game, "Mine Collapse");
        Turn(game, P1);
        Assert.Null(Way(game, second, "", "alt"));
        Wants(game, new Do("Foe"));
        Spend(game, second, "{3}{R}");
        Assert.Equal((5, "Forest,Mountain"), (Damage(game, foe), Board(game)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Feed_the_Cauldron_cooks_in_your_turn(bool yours, int food)
    {
        var game = Start(new Do("Foe"));
        var (foe, big) = (Foe(game, cost: "{2}{G}"), Foe(game, name: "Big", cost: "{3}{G}"));
        if (!yours) Turn(game, P1);
        Spend(game, "Feed the Cauldron", "{2}{B}");
        Assert.Equal(("Foe", Zone.Graveyard, Zone.Battlefield, food), (Offer(game), In(game, foe), In(game, big), On(game, "Food")));
        if (food == 0) return;
        Pay(game, Tokens(game).Single().Id, "{2}{T}");
        Assert.Equal((23, 0), (Life(game), On(game, "Food")));
    }

    [Fact]
    public void Days_Undoing_deals_seven_to_each_and_ends_your_turn()
    {
        var game = Start();
        var mine = Mine(game);
        ObjectId[] old = [Hold(game, Rock("Held")), Bury(game, Rock("Dead")), Hold(game, Rock("Theirs"), P1)];
        Hit(game, mine, mine, 1);
        var it = Hold(game, "Day's Undoing");
        foreach (var _ in Enumerable.Range(0, 3)) Put(game, "Island");
        Of(game).Plan = it;
        var (ours, yours) = (Library(game), Library(game, P1));
        game.PlayTurn(P0);
        Assert.Equal((7, 7, ours + 2 - 7, yours + 1 - 7), (Hand(game), Hand(game, P1), Library(game), Library(game, P1)));
        Assert.Equal((Zone.Exile, "20:20", 0), (In(game, it), Lives(game), Damage(game, mine)));
        Assert.DoesNotContain(game.Log.OfType<StepBegan>(), x => x.Step is Step.DeclareAttackers or Step.End);
    }

    [Fact]
    public void Days_Undoing_in_another_turn_lets_it_go_on()
    {
        var game = Start();
        Put(game, "Vedalken Orrery");
        Hold(game, Rock("Held"), P1);
        Turn(game, P1);
        var it = Spend(game, "Day's Undoing", "{2}{U}");
        Assert.Equal((7, 7, Zone.Graveyard), (Hand(game), Hand(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData(true, "2")]
    [InlineData(false, "")]
    public void Fated_Conflagration_scries_in_your_turn(bool yours, string scried)
    {
        var game = Start(new Do(yours ? "Walker" : "Foe"));
        var (walker, foe) = (Put(game, Walker(), P1), Foe(game, 6, 6));
        if (!yours) Turn(game, P1);
        Spend(game, "Fated Conflagration", "{1}{R}{R}{R}");
        Assert.Equal((scried, yours ? 1 : 6, yours ? 0 : 5), (Scried(game), Counters(game, walker, "loyalty"), Damage(game, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Stolen_Vitality_gives_trample_in_your_turn_and_else_first_strike(bool yours)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        if (!yours) Turn(game, P1);
        Spend(game, "Stolen Vitality", "{1}{R}");
        Assert.Equal(("5/3", yours, !yours), (PT(game, mine), Has(game, mine, "Trample"), Has(game, mine, "FirstStrike")));
        Turn(game, yours ? P1 : P0);
        Assert.Equal(("2/2", false, false), (PT(game, mine), Has(game, mine, "Trample"), Has(game, mine, "FirstStrike")));
    }

    [Theory]
    [InlineData(true, 1, "T")]
    [InlineData(false, 0, "U")]
    public void Rapier_Wit_stuns_in_your_turn(bool yours, int stun, string later)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        if (!yours) Turn(game, P1);
        Spend(game, "Rapier Wit", "{1}{W}");
        Assert.Equal(("T", stun, 1), (Turned(game, foe), Counters(game, foe, "stun"), Hand(game)));
        Turn(game, P1, Step.Untap);
        Assert.Equal((later, 0), (Turned(game, foe), Counters(game, foe, "stun")));
    }

    // ---- What was spent, and what there is as it resolves ------------------------------------------------------

    [Theory]
    [InlineData("{0}", "", Zone.Graveyard)]
    [InlineData("{1}", "{1}", Zone.Battlefield)]
    public void Nix_counters_what_no_mana_was_spent_for(string cost, string mana, Zone zone)
    {
        var game = Start(new Do("Stone"));
        Turn(game, P1);
        var spell = Spend(game, Rock("Stone", cost), mana, by: P1, settle: false);
        var nix = Spend(game, "Nix", "{U}");
        Assert.Equal((zone, Zone.Graveyard), (In(game, spell), In(game, nix)));
    }

    [Theory]
    [InlineData("{3}{W}", "2 1/1 White Creature Kithkin Soldier", Zone.Battlefield)]
    [InlineData("{3}{U}", "", Zone.Graveyard)]
    [InlineData("{2}{W}{U}", "2 1/1 White Creature Kithkin Soldier", Zone.Graveyard)]
    public void Repel_Intruders_makes_Kithkin_for_white_and_counters_for_blue(string mana, string made, Zone zone)
    {
        var game = Start(new Do("Foe"));
        Turn(game, P1);
        var spell = Spend(game, Body("Foe"), "{1}{G}", by: P1, settle: false);
        Spend(game, "Repel Intruders", mana, any: true);
        Assert.Equal((made, zone, ""), (Made(game), In(game, spell), Made(game, P1)));
        Spend(game, "Repel Intruders", "{3}{W}");
        Assert.Equal(made == "" ? 2 : 4, Tokens(game).Count);
    }

    [Theory]
    [InlineData("{2}{W}", "18:20", 0)]
    [InlineData("{1}{R}{W}", "18:17", 3)]
    public void Boros_Fury_Shield_prevents_one_creatures_combat_damage_and_for_red_hits_its_controller(string mana, string lives, int dealt)
    {
        var game = Start(new Do("Foe"));
        ObjectId[] foes = [Foe(game, 3, 3), Foe(game, name: "Other")];
        Foe(game, name: "Idle");
        Turn(game, P1);
        Declare(game, foes);
        var it = Spend(game, "Boros Fury-Shield", mana, any: dealt > 0);
        Assert.Equal("Foe,Other", Offer(game));
        Assert.Equal(dealt, game.Log.OfType<DamageDealt>().Where(x => x.Source == it).Sum(x => x.Amount));
        Strike(game);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("{4}{B}", 0)]
    [InlineData("{3}{U}{B}", 1)]
    public void Ribbons_of_Night_draws_for_blue(string mana, int drawn)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 5);
        Spend(game, "Ribbons of Night", mana, any: drawn > 0);
        Assert.Equal((4, "24:20", drawn), (Damage(game, foe), Lives(game), Hand(game)));
    }

    [Theory]
    [InlineData("{2}{B}{B}", 0)]
    [InlineData("{1}{G}{B}{B}", 1)]
    public void Vigor_Mortis_returns_a_creature_and_for_green_with_a_counter(string mana, int counters)
    {
        var game = Start(new Do("Dead"));
        var dead = Bury(game, Body("Dead"));
        Spend(game, "Vigor Mortis", mana, any: counters > 0);
        Assert.Equal((Zone.Battlefield, counters), (In(game, dead), Counters(game, dead)));
    }

    [Theory]
    [InlineData("{5}{R}", 20)]
    [InlineData("{4}{R}{W}", 23)]
    public void Flash_Conscription_borrows_a_creature_and_for_white_gains_life_by_its_damage(string mana, int life)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 3);
        Tire(game, foe);
        Spend(game, "Flash Conscription", mana, any: life > 20);
        Assert.Equal((P0, false, true), (Whose(game, foe), Tapped(game, foe), Has(game, foe, "Haste")));
        Fight(game, [foe]);
        Assert.Equal($"{life}:17", Lives(game));
        Turn(game, P1, Step.Untap, Step.Main1);
        Assert.Equal((P1, false), (Whose(game, foe), Has(game, foe, "Haste")));
        Fight(game, [foe]);
        Assert.Equal($"{life - 3}:17", Lives(game));
    }

    [Theory]
    [InlineData("{1}{W}", "20:20")]
    [InlineData("{1}{B}", "16:18")]
    [InlineData("{W}{B}", "20:18")]
    public void Batwing_Brume_prevents_for_white_and_drains_attackers_for_black(string mana, string lives)
    {
        var game = Start();
        ObjectId[] foes = [Foe(game), Foe(game)];
        Foe(game, name: "Idle");
        Mine(game);
        Turn(game, P1);
        Declare(game, foes);
        Spend(game, "Batwing Brume", mana, any: true);
        Blocks(game);
        Strike(game);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("{3}{B}", true, "1/1 2/2")]
    [InlineData("{3}{G}", true, "4/4 5/5")]
    [InlineData("{2}{B}{G}", true, "1/1 5/5")]
    [InlineData("{2}{B}{G}", false, "4/4 2/2")]
    public void Cankerous_Thirst_weakens_for_black_and_strengthens_for_green(string mana, bool yes, string sizes)
    {
        var game = Start(new Do(yes: yes));
        var (foe, mine) = (Foe(game, 4, 4), Mine(game));
        foreach (var aim in new[] { "Foe", "Mine" }) Of(game).Aims.Enqueue(aim);
        Spend(game, "Cankerous Thirst", mana, any: true);
        Assert.Equal(sizes, PTs(game, foe, mine));
        Turn(game, P1);
        Assert.Equal("4/4 2/2", PTs(game, foe, mine));
    }

    [Theory]
    [InlineData("{2}{G}{G}", "3/3 3/3")]
    [InlineData("{1}{B}{G}{G}", "2/2 2/2")]
    public void Rolling_Spoil_weakens_all_creatures_for_black(string mana, string sizes)
    {
        var game = Start(new Do("Plains"));
        var (mine, foe, land) = (Mine(game, 3, 3), Foe(game, 3, 3), Put(game, "Plains", P1));
        Spend(game, "Rolling Spoil", mana, any: mana.Contains('B'));
        Assert.Equal((sizes, Zone.Graveyard, "Plains"), (PTs(game, mine, foe), In(game, land), Offer(game)));
        Turn(game, P1);
        Assert.Equal("3/3 3/3", PTs(game, mine, foe));
    }

    [Theory]
    [InlineData("{3}{U}", "Foe", "Foe,Plains,Spark", "", null)]
    [InlineData("{3}{B}", "Spark", "Plains", "Spark", "Spark")]
    [InlineData("{2}{U}{B}", "Foe", "Plains,Spark", "Foe", "Foe,Spark")]
    public void Rivers_Grasp_returns_for_blue_then_takes_a_card_for_black(string mana, string pick, string hand, string graveyard, string offered)
    {
        var game = Start(new Do("Foe|P1"));
        Foe(game);
        Hold(game, Spark(), P1);
        Hold(game, Named("Plains"), P1);
        foreach (var aim in new[] { "Foe", "P1", pick }) Of(game).Aims.Enqueue(aim);
        Spend(game, "River's Grasp", mana, any: true);
        Assert.Equal((hand, graveyard), (HandOf(game, P1), GraveOf(game, P1)));
        if (offered is not null) Assert.Contains(Of(game).Asked.OfType<ChooseTargets>(), x => string.Join(",", x.Candidates.Select(c => Name(game.State, c)).Order()) == offered);
    }

    [Theory]
    [InlineData("{4}{B}", "Battlefield", "2/2 2/2", false)]
    [InlineData("{4}{R}", "Graveyard", "2/2 4/2", true)]
    [InlineData("{3}{B}{R}", "Battlefield", "4/2 4/2", true)]
    public void Torrent_of_Souls_returns_for_black_and_rouses_for_red(string mana, string zone, string sizes, bool haste)
    {
        var game = Start(new Do("Dead|P0"));
        var (dead, mine, foe) = (Bury(game, Body("Dead")), Mine(game), Foe(game));
        Spend(game, "Torrent of Souls", mana, any: true);
        Assert.Equal((zone, sizes, haste, "2/2"), (In(game, dead).ToString(), PTs(game, dead, mine), Has(game, mine, "Haste"), PT(game, foe)));
        if (zone == "Battlefield") Assert.Equal(haste, Has(game, dead, "Haste"));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Haste")));
    }

    [Theory]
    [InlineData("{4}{G}{G}", "TTTT")]
    [InlineData("{3}{W}{G}{G}", "UUTT")]
    public void Dryads_Caress_gains_by_all_creatures_and_for_white_untaps_yours(string mana, string taps)
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Mine(game), Foe(game), Put(game, "Forest")];
        Tire(game, all);
        Spend(game, "Dryad's Caress", mana, any: mana.Contains('W'));
        Assert.Equal(("23:20", taps), (Lives(game), Turned(game, all)));
    }

    [Theory]
    [InlineData("Forest A:1 B:2 C:3 D:4", 2)]
    [InlineData("A:1 B:2 C:3 D:4 E:4 F:1", 1)]
    public void Tainted_Indulgence_discards_short_of_five_mana_values(string graveyard, int hand)
    {
        var game = Start();
        foreach (var id in Deck(game, graveyard)) game.MoveToZone(id, Zone.Graveyard);
        Bury(game, Rock("Theirs", "{9}"), P1);
        Spend(game, "Tainted Indulgence", "{U}{B}");
        Assert.Equal(hand, Hand(game));
    }

    [Theory]
    [InlineData("Villain", "20:20")]
    [InlineData("Hero", "18:20")]
    public void The_Spots_Portal_costs_two_life_without_a_Villain(string type, string lives)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, type: type == "Villain" ? "Hero" : "Villain");
        Mine(game, type: type);
        Spend(game, "The Spot's Portal", "{2}{B}");
        Assert.Equal((Zone.Library, "Foe", lives), (In(game, foe), Bottoms(game, 1, P1), Lives(game)));
    }

    [Theory]
    [InlineData("A:1:Artifact Ox:3 B:1:Instant Bull:2 Forest", "Ox", "Ox", "A,B,Bull,Forest")]
    [InlineData("A:1:Artifact Ox:3 B:1:Instant Bull:2 Forest", "", "Sixth", "A,B,Bull,Forest,Ox")]
    [InlineData("A:1:Artifact B:1:Artifact C:1:Instant D:1:Instant Forest", "Ox", "Sixth", "A,B,C,D,Forest")]
    public void Adventure_Awaits_takes_a_creature_or_draws(string top, string pick, string hand, string bottom)
    {
        var game = Start(new Do(pick == "" ? "-" : pick, few: true, yes: pick != ""));
        Deck(game, top + " Sixth:1:Artifact");
        Spend(game, "Adventure Awaits", "{1}{G}");
        Assert.Equal((hand, bottom), (HandOf(game), Bottoms(game, bottom.Split(',').Length)));
    }

    [Theory]
    [InlineData(2, true, 3, true)]
    [InlineData(2, false, 2, false)]
    [InlineData(1, true, 2, false)]
    public void Timeline_Inquiry_discards_without_teamwork(int power, bool team, int hand, bool tapped)
    {
        var game = Start(new Do(no: team ? null : "teamwork"));
        var mine = Mine(game, power);
        Spend(game, "Timeline Inquiry", "{3}{U}");
        Assert.Equal((hand, tapped), (Hand(game), Tapped(game, mine)));
    }

    [Theory]
    [InlineData("Rock", "2/2 Colorless Artifact Creature")]
    [InlineData("Forest", "2/2 Colorless Creature Land Forest")]
    [InlineData("Mine", "4/4 Green Creature Bear")]
    public void Tawnoss_Tinkering_strengthens_untaps_and_animates(string name, string looks)
    {
        var game = Start(new Do(name));
        Put(game, Rock(), P0);
        Lands(game, 1);
        Mine(game);
        Put(game, Rune(), P0);
        Foe(game);
        var it = game.State.Battlefield.Single(x => x.Card.Name == name).Id;
        Tire(game, it);
        Spend(game, "Tawnos's Tinkering", "{3}{G}");
        Assert.Equal((looks, false, 2, "Forest,Mine,Rock"), (Looks(game, it), Tapped(game, it), Counters(game, it), Offer(game)));
        Turn(game, P1);
        Assert.Equal(looks, Looks(game, it));
    }

    [Theory]
    [InlineData("Rock", "2/2 Colorless Artifact Creature Construct")]
    [InlineData("Car", "Colorless Artifact Vehicle")]
    [InlineData("Robot", "4/4 Colorless Artifact Creature Golem")]
    public void Lifecraft_Awakening_animates_what_is_neither_creature_nor_Vehicle(string name, string looks)
    {
        var game = Start(new Do(name));
        var it = Put(game, name switch { "Rock" => Rock(), "Car" => Car(), _ => Robot() with { Subtypes = ["Golem"] } }, P0);
        Put(game, Rock("Theirs"), P1);
        Spend(game, "Lifecraft Awakening", "{2}{G}", any: true);
        Turn(game, P1);
        Assert.Equal((looks, 2, name), (Looks(game, it), Counters(game, it), Offer(game)));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void Prophesied_End_lets_the_controller_draw_for_one_that_was_not_attacking(bool attacks, int drawn)
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Turn(game, P1);
        Declare(game, attacks ? foe : other);
        Spend(game, "Prophesied End", "{1}{W}");
        Assert.Equal((Zone.Graveyard, drawn, 0), (In(game, foe), Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData("Ancestral Recall", "{U}", "0:20")]
    [InlineData("Lightning Bolt", "{R}", "0:17")]
    public void Burnout_counters_an_instant_if_it_is_blue_and_draws_a_turn_later(string spell, string mana, string after)
    {
        var game = Start(new Do(spell), new Do("P0"));
        Wants(game, new Do(spell == "Lightning Bolt" ? "P0" : "P1"), P1);
        Spend(game, spell, mana, by: P1, settle: false);
        Spend(game, "Burnout", "{1}{R}");
        Assert.Equal((after, 0), ($"{Hand(game, P1)}:{Life(game)}", Hand(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(1, Hand(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("{W}", Zone.Graveyard)]
    [InlineData("{B}", Zone.Battlefield)]
    public void Soul_Rend_destroys_a_white_creature_past_regeneration_and_draws_a_turn_later(string cost, Zone zone)
    {
        var game = Start(new Do("Foe"), new Do("Foe"));
        var foe = Foe(game, cost: cost);
        Spend(game, "Death Ward", "{W}", by: P1);
        Spend(game, "Soul Rend", "{1}{B}");
        Assert.Equal((zone, 0), (In(game, foe), Hand(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("{R}", Zone.Library)]
    [InlineData("{1}{G}{U}", Zone.Library)]
    [InlineData("{W}", Zone.Hand)]
    public void Consign_to_Dream_puts_red_or_green_on_the_library(string cost, Zone zone)
    {
        var game = Start(new Do("Rune"));
        var rune = Put(game, Rune(cost: cost), P1);
        Give(game, rune, P0);
        Spend(game, "Consign to Dream", "{2}{U}");
        Assert.Equal((zone, zone == Zone.Library ? "Rune" : "Plains"), (In(game, rune), Tops(game, 1, P1)));
    }

    [Theory]
    [InlineData("{W}", "1/1")]
    [InlineData("{B}", "1/4")]
    public void Ray_of_Enfeeblement_weakens_white_more(string cost, string size)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 5, cost: cost);
        Spend(game, "Ray of Enfeeblement", "{B}");
        Assert.Equal(size, PT(game, foe));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData(true, 2, "4/4")]
    [InlineData(false, 0, "2/2")]
    public void Will_of_the_All_Hunter_strengthens_a_blocker_for_good(bool blocks, int counters, string later)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Turn(game, P1);
        Declare(game, foe);
        Blocks(game, blocks ? [(mine, foe)] : []);
        Spend(game, "Will of the All-Hunter", "{1}{W}");
        Assert.Equal(("4/4", counters), (PT(game, mine), Counters(game, mine)));
        Turn(game, P0);
        Assert.Equal(later, PT(game, mine));
        var it = Hold(game, "Will of the All-Hunter");
        Pay(game, it, "{2}", "cycling");
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(true, "Bonesplitter|Short Sword", "7/5")]
    [InlineData(true, "Bonesplitter", "6/4")]
    [InlineData(false, "Bonesplitter|Short Sword", "4/4")]
    public void Battlefield_Improvisation_arms_an_attacker(bool attacks, string picks, string size)
    {
        var game = Start(new Do("Mine|" + picks));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var splitter = Hold(game, "Bonesplitter");
        game.MoveToZone(splitter, Zone.Battlefield, P0, attachTo: other);
        Put(game, "Short Sword");
        Put(game, "Bonesplitter", P1);
        Declare(game, attacks ? mine : other);
        Spend(game, "Battlefield Improvisation", "{1}{W}");
        Assert.Equal((size, attacks ? "2/2" : "4/2"), (PT(game, mine), PT(game, other)));
        if (attacks) Assert.Contains(Of(game).Asked.OfType<ChooseTargets>(), x => string.Join(",", x.Candidates.Select(c => Name(game.State, c)).Order()) == "Bonesplitter,Short Sword");
    }

    [Theory]
    [InlineData(true, "Loose")]
    [InlineData(false, "Bonesplitter,Loose,Short Sword")]
    public void Awaken_the_Sleeper_may_destroy_what_the_borrowed_creature_wears(bool yes, string left)
    {
        var game = Start(new Do("Foe", yes: yes));
        var foe = Foe(game);
        foreach (var arm in new[] { "Bonesplitter", "Short Sword" }) game.MoveToZone(Hold(game, arm, P1), Zone.Battlefield, P1, attachTo: foe);
        Put(game, Rock("Loose") with { Subtypes = ["Equipment"] }, P1);
        Tire(game, foe);
        Spend(game, "Awaken the Sleeper", "{3}{R}");
        Assert.Equal((P0, false, true, left), (Whose(game, foe), Tapped(game, foe), Has(game, foe, "Haste"), Board(game, P1)));
        Assert.Equal(yes ? "2/2" : "5/3", PT(game, foe));
        Turn(game, P1);
        Assert.Equal((P1, false), (Whose(game, foe), Has(game, foe, "Haste")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Blessing_of_Belzenlok_gives_a_legend_lifelink(bool legendary)
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, legendary ? Legend(Body("Mine")) : Body("Mine"), P0);
        Spend(game, "Blessing of Belzenlok", "{B}");
        Assert.Equal(("4/3", legendary), (PT(game, mine), Has(game, mine, "Lifelink")));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Lifelink")));
    }

    [Theory]
    [InlineData(true, 1, 3)]
    [InlineData(false, 0, 2)]
    public void Ancient_Animus_strengthens_a_legend_before_it_fights(bool legendary, int counters, int dealt)
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Hold(game, "Ancient Animus");
        var mine = Put(game, legendary ? Legend(Body("Mine")) : Body("Mine"), P0);
        Assert.Null(Way(game, it, "{1}{G}"));
        var foe = Foe(game, 1, 5);
        Spend(game, it, "{1}{G}");
        Assert.Equal((counters, dealt, 1), (Counters(game, mine), Damage(game, foe), Damage(game, mine)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Enshrouding_Mist_untaps_the_renowned(bool renowned)
    {
        var game = Start(new Do("Knight of the Pilgrim's Road"));
        var (knight, foe) = (Put(game, "Knight of the Pilgrim's Road"), Foe(game));
        if (renowned) Fight(game, [knight]);
        Tire(game, knight);
        Assert.Equal(renowned ? 1 : 0, Counters(game, knight));
        Combat(game, Step.Main2, []);
        Spend(game, "Enshrouding Mist", "{W}");
        Assert.Equal((!renowned, renowned ? "5/4" : "4/3"), (Tapped(game, knight), PT(game, knight)));
        Hit(game, foe, knight, 2);
        Assert.Equal(0, Damage(game, knight));
        Turn(game, P1);
        Hit(game, foe, knight, 1);
        Assert.Equal((1, renowned ? "4/3" : "3/2"), (Damage(game, knight), PT(game, knight)));
    }

    [Theory]
    [InlineData(true, "1 1/1 Colorless Artifact Creature Drone")]
    [InlineData(false, "")]
    public void Desculpting_Blast_makes_a_Drone_of_an_attacker(bool attacks, string made)
    {
        var game = Start(new Do("Foe"));
        var (foe, other, bird) = (Foe(game), Foe(game, name: "Other"), Foe(game, name: "Bird", keywords: "Flying"));
        Put(game, "Plains", P1);
        Turn(game, P1);
        Declare(game, attacks ? foe : other);
        Spend(game, "Desculpting Blast", "{1}{U}");
        Assert.Equal((Zone.Hand, made, "Bird,Foe,Other"), (In(game, foe), Made(game), Offer(game)));
        if (!attacks) return;
        var drone = Tokens(game).Single().Id;
        Assert.True(Has(game, drone, "Flying"));
        Turn(game, P1);
        Declare(game, other, bird);
        Assert.Equal("", Blocks(game, (drone, other)));
        Turn(game, P1, Step.Untap, Step.Main1);
        Declare(game, other, bird);
        Assert.Equal("Drone", Blocks(game, (drone, bird)));
    }

    [Theory]
    [InlineData("{U}", "1 1/2 Green Creature Spider")]
    [InlineData("{1}{W}{B}", "1 1/2 Green Creature Spider")]
    [InlineData("{R}", "")]
    public void Gloomwidows_Feast_makes_a_Spider_of_a_blue_or_black_flyer(string cost, string made)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, cost: cost, keywords: "Flying");
        Foe(game, name: "Walks", cost: "{U}");
        Spend(game, "Gloomwidow's Feast", "{3}{G}");
        Assert.Equal((Zone.Graveyard, made, "Foe"), (In(game, foe), Made(game), Offer(game)));
        if (made != "") Assert.True(Has(game, Tokens(game).Single().Id, "Reach"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Brackish_Blunder_makes_a_Map_of_a_tapped_creature(bool tapped)
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, mine) = (Foe(game), Mine(game));
        if (tapped) Tire(game, foe);
        Spend(game, "Brackish Blunder", "{1}{U}");
        Assert.Equal((Zone.Hand, tapped ? "1 Colorless Artifact Map" : ""), (In(game, foe), Made(game)));
        if (!tapped) return;
        Top(game, Rock("Junk"));
        Say(game, "Explore", "yes");
        Pay(game, Tokens(game).Single().Id, "{1}{T}");
        Assert.Equal((1, "Junk", ""), (Counters(game, mine), GraveOf(game).Split(',')[^1], Made(game)));
    }

    [Theory]
    [InlineData("{U}", "Rock", 1)]
    [InlineData("{1}{G}{B}", "Rune", 1)]
    [InlineData("{2}", "Rock", 0)]
    public void Filigree_Fracture_draws_for_blue_or_black(string cost, string name, int drawn)
    {
        var game = Start(new Do(name));
        var it = Put(game, name == "Rock" ? Rock(cost: cost) : Rune(cost: cost), P1);
        Foe(game);
        Spend(game, "Filigree Fracture", "{2}{G}");
        Assert.Equal((Zone.Graveyard, drawn, name), (In(game, it), Hand(game), Offer(game)));
    }

    [Theory]
    [InlineData("Human Soldier", "", "24:20", Zone.Graveyard)]
    [InlineData("Human Soldier", "Indestructible", "24:20", Zone.Battlefield)]
    [InlineData("Soldier", "", "20:20", Zone.Graveyard)]
    public void Deaths_Caress_gains_a_Humans_toughness(string type, string keywords, string lives, Zone zone)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 3, type: type, keywords: keywords);
        Count(game, foe, "+1/+1", 1);
        Spend(game, "Death's Caress", "{3}{B}{B}");
        Assert.Equal((zone, lives), (In(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData("Creature", 23, 0)]
    [InlineData("Creature Enchantment", 23, 0)]
    [InlineData("Instant", 20, 1)]
    public void Cling_to_Dust_gains_three_for_a_creature_card_or_draws(string types, int life, int drawn)
    {
        var game = Start(new Do("Dead"));
        var dead = Bury(game, Thing("Dead", "{2}", types.Split(' ')), P1);
        Spend(game, "Cling to Dust", "{B}");
        Assert.Equal((Zone.Exile, life, drawn), (In(game, dead), Life(game), Hand(game)));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(4)]
    public void Cling_to_Dust_escapes_for_five_others(int others)
    {
        var game = Start(new Do("Dead"));
        var dead = Bury(game, Body("Dead"), P1);
        var it = Bury(game, Named("Cling to Dust"));
        ObjectId[] fuel = [.. Enumerable.Range(0, others).Select(_ => Bury(game, Rock()))];
        if (others < 5)
        {
            Assert.Null(Way(game, it, "{3}{B}", "with escape"));
            return;
        }
        Spend(game, it, "{3}{B}", "with escape");
        Assert.Equal((Zone.Exile, 23, 5), (In(game, dead), Life(game), fuel.Count(x => In(game, x) == Zone.Exile)));
    }

    // ---- Paid extras, and what was done or not -------------------------------------------------------------------

    [Fact]
    public void Brave_the_Wilds_bargained_animates_a_land_and_finds_a_basic()
    {
        var game = Start(new Do("Swamp|Rock|Mutavault"));
        var (rock, swamp) = (Put(game, Rock(), P0), Put(game, "Swamp"));
        Put(game, "Plains", P1);
        Top(game, "Mutavault");
        Spend(game, "Brave the Wilds", "{G}");
        Assert.Equal(("Forest", Zone.Graveyard), (HandOf(game), In(game, rock)));
        Assert.Contains(game.Log.OfType<LibraryShuffled>(), x => x.Player == P0 && x.EffectOf is not null);
        Assert.Equal(("3/3 Colorless Creature Land Elemental Swamp", true, "B", "Swamp"), (Looks(game, swamp), Has(game, swamp, "Haste"), TapsFor(game, swamp), Offer(game, "target")));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, swamp));
    }

    [Fact]
    public void Brave_the_Wilds_bargained_finds_nothing_when_its_land_is_gone()
    {
        var game = Start();
        Put(game, Rock(), P0);
        var land = Put(game, "Swamp");
        Tire(game, land);
        Spend(game, "Brave the Wilds", "{G}", settle: false);
        game.MoveToZone(land, Zone.Graveyard);
        Settle(game);
        Assert.Equal(0, Hand(game));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Brave_the_Wilds_asks_for_no_land_when_not_bargained_and_is_not_bargained_without_one(bool land, bool wish)
    {
        var game = Start(new Do(no: wish ? null : "bargain"));
        var rock = Put(game, Rock(), P0);
        if (land) Lands(game, 1);
        Spend(game, "Brave the Wilds", "{G}");
        Assert.Equal(("Forest", Zone.Battlefield, null), (HandOf(game), In(game, rock), Offer(game, "target")));
        Assert.DoesNotContain(game.State.Battlefield, x => Now(game, x.Id).Types.Contains("Creature"));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard, 0)]
    [InlineData(false, Zone.Battlefield, 3)]
    public void Kellans_Lightblades_deals_three_or_bargained_destroys(bool bargained, Zone zone, int damage)
    {
        var game = Start(new Do("Foe|Rock", no: bargained ? null : "bargain"));
        var rock = Put(game, Rock(), P0);
        var (foe, blocked, mine) = (Foe(game, 5, 5), Foe(game, name: "Second"), Mine(game));
        Foe(game, name: "Idle");
        Turn(game, P1);
        Declare(game, foe, blocked);
        Blocks(game, (mine, blocked));
        Spend(game, "Kellan's Lightblades", "{1}{W}");
        Assert.Equal((zone, bargained ? Zone.Graveyard : Zone.Battlefield, "Foe,Mine,Second"), (In(game, foe), In(game, rock), Offer(game, "target")));
        Assert.Equal(damage, game.Log.OfType<DamageDealt>().Sum(x => x.Amount));
    }

    [Theory]
    [InlineData(false, "B|D", "B,D", "A,C", "E,F")]
    [InlineData(true, "B|H", "B,H", "A,C,D,E,F,G", "I")]
    public void Farsight_Ritual_looks_at_four_or_bargained_eight(bool bargained, string picks, string hand, string bottom, string top)
    {
        var game = Start(new Do("Rock|" + picks, no: bargained ? null : "bargain"));
        Put(game, Rock(), P0);
        Deck(game, "A:1 B:1 C:1 D:1 E:1 F:1 G:1 H:1 I:1");
        Spend(game, "Farsight Ritual", "{2}{U}{U}");
        Assert.Equal((hand, bottom, top), (HandOf(game), Bottoms(game, bottom.Split(',').Length), Tops(game, top.Split(',').Length)));
    }

    [Theory]
    [InlineData(true, "1/1")]
    [InlineData(false, "3/3")]
    public void Candy_Grapple_takes_three_or_bargained_five(bool bargained, string size)
    {
        var game = Start(new Do("Foe|Rune", no: bargained ? null : "bargain"));
        var (foe, rune) = (Foe(game, 6, 6), Put(game, Rune(), P0));
        Spend(game, "Candy Grapple", "{1}{B}");
        Assert.Equal((size, bargained ? Zone.Graveyard : Zone.Battlefield), (PT(game, foe), In(game, rune)));
        Turn(game, P1);
        Assert.Equal("6/6", PT(game, foe));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Archons_Glory_bargained_gives_flying_and_lifelink(bool bargained)
    {
        var game = Start(new Do("Mine|Rock", no: bargained ? null : "bargain"));
        var mine = Mine(game);
        Put(game, Rock(), P0);
        Spend(game, "Archon's Glory", "{W}");
        Assert.Equal(("4/4", bargained, bargained), (PT(game, mine), Has(game, mine, "Flying"), Has(game, mine, "Lifelink")));
        Turn(game, P1);
        Assert.Equal(("2/2", false, false), (PT(game, mine), Has(game, mine, "Flying"), Has(game, mine, "Lifelink")));
    }

    [Theory]
    [InlineData("reveals", 5)]
    [InlineData("keeps", 1)]
    [InlineData("controls", 4)]
    [InlineData("theirs", 0)]
    public void Dragonlords_Prerogative_cannot_be_countered_with_a_Dragon(string dragon, int hand)
    {
        var game = Start(new Do(yes: dragon != "keeps"), new Do("Dragonlord's Prerogative"));
        if (dragon is "reveals" or "keeps") Hold(game, Body("Drake", type: "Dragon"));
        if (dragon == "controls") Mine(game, type: "Dragon");
        if (dragon == "theirs") Foe(game, type: "Dragon");
        var it = Spend(game, "Dragonlord's Prerogative", "{4}{U}{U}", settle: false);
        Spend(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Equal((hand, Zone.Graveyard), (Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData("Spark", "20:19", Zone.Exile)]
    [InlineData("Quick", "20:19", Zone.Exile)]
    [InlineData("Foe", "19:20", Zone.Exile)]
    [InlineData("Plains", "19:20", Zone.Hand)]
    public void Check_for_Traps_costs_them_life_for_an_instant_or_flash_and_you_for_another(string card, string lives, Zone zone)
    {
        var game = Start(new Do(card));
        var it = Hold(game, card switch { "Spark" => Spark(), "Quick" => Body("Quick", keywords: "Flash"), "Foe" => Body("Foe"), _ => Named("Plains") }, P1);
        Hold(game, Named("Island"), P1);
        Spend(game, "Check for Traps", "{1}{B}");
        Assert.Equal((lives, zone), (Lives(game), In(game, it)));
        if (zone == Zone.Exile) Assert.Equal(card, LastOffer(game));
    }

    [Theory]
    [InlineData(false, false, "20:20", 3)]
    [InlineData(false, true, "20:15", 0)]
    [InlineData(true, false, "15:20", 0)]
    public void Browbeat_draws_three_unless_somebody_takes_five(bool me, bool they, string lives, int drawn)
    {
        var game = Start(new Do("P0", yes: me), new Do(yes: they));
        Spend(game, "Browbeat", "{2}{R}");
        Assert.Equal((lives, drawn, 0), (Lives(game), Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(false, false, "20:20", "Graveyard,Graveyard")]
    [InlineData(false, true, "20:14", "Battlefield,Battlefield")]
    [InlineData(true, false, "14:20", "Battlefield,Battlefield")]
    public void Breaking_Point_destroys_all_creatures_unless_somebody_takes_six(bool me, bool they, string lives, string zones)
    {
        var game = Start(new Do(yes: me), new Do("Foe", yes: they));
        var (mine, foe) = (Mine(game), Foe(game));
        Spend(game, "Death Ward", "{W}", by: P1);
        Spend(game, "Breaking Point", "{1}{R}{R}");
        Assert.Equal((lives, zones), (Lives(game), Zones(game, mine, foe)));
    }

    [Theory]
    [InlineData("{4}{G}", 5)]
    [InlineData("{0}", 0)]
    public void Energy_Tap_turns_a_creature_into_its_mana_value(string cost, int mana)
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game, cost: cost), Mine(game, name: "Tired"));
        Foe(game);
        Tire(game, other);
        Spend(game, "Energy Tap", "{U}");
        Assert.Equal((true, mana, mana, "Mine"), (Tapped(game, mine), game.P0().Pool.Colorless, game.P0().Pool.Total, Offer(game)));
    }

    [Theory]
    [InlineData("A:1 Forest B:1 C:1", true, "Forest", "", "A,B,C")]
    [InlineData("A:1 Forest B:1 C:1", false, "", "B", "A,C,Forest")]
    [InlineData("A:1 D:1 B:1 C:1", true, "", "B", "A,C,D")]
    public void Planar_Genesis_puts_a_land_down_or_a_card_into_the_hand(string top, bool yes, string board, string hand, string bottom)
    {
        var game = Start(new Do(yes ? "Forest|B" : "B", yes: yes, few: true));
        Deck(game, top + " E:1");
        Spend(game, "Planar Genesis", "{G}{U}");
        Assert.Equal((board, hand, bottom, "E"), (Board(game), HandOf(game), Bottoms(game, 3), Tops(game, 1)));
        Assert.All(game.State.Battlefield, x => Assert.True(x.Tapped));
    }

    [Theory]
    [InlineData("{2}", 0, true, Zone.Battlefield, 0)]
    [InlineData("{2}", 0, false, Zone.Graveyard, 2)]
    [InlineData("{3}", 0, true, Zone.Graveyard, 2)]
    [InlineData("{3}", 2, true, Zone.Battlefield, 1)]
    public void Jolted_Awake_returns_a_card_for_energy(string cost, int before, bool yes, Zone zone, int energy)
    {
        var game = Start(new Do("Rock", yes: yes));
        var rock = Bury(game, Rock(cost: cost));
        Bury(game, Rune());
        Bury(game, Body("Dead"));
        if (before > 0) game.Emit(new EnergyChanged(P0, before));
        Spend(game, "Jolted Awake", "{W}");
        Assert.Equal((zone, energy, "Dead,Rock"), (In(game, rock), game.P0().Energy, Offer(game)));
    }

    [Fact]
    public void Jolted_Awake_gives_energy_without_a_target_and_cycles()
    {
        var game = Start();
        Spend(game, "Jolted Awake", "{W}");
        Assert.Equal(2, game.P0().Energy);
        Pay(game, Hold(game, "Jolted Awake"), "{2}", "cycling");
        Assert.Equal((1, 2), (Hand(game), game.P0().Energy));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Dead_Reckoning_hits_for_the_power_of_the_card_put_back(bool yes, int damage)
    {
        var game = Start(new Do("Dead|Foe", yes: yes));
        var it = Hold(game, "Dead Reckoning");
        var (dead, foe) = (Bury(game, Body("Dead", 3, 1)), Foe(game, 4, 4));
        Spend(game, it, "{1}{B}{B}");
        Assert.Equal((damage, yes ? "Dead" : "Forest", yes ? Zone.Library : Zone.Graveyard), (Damage(game, foe), Tops(game, 1), In(game, dead)));
    }

    [Fact]
    public void Spirit_Flare_taps_yours_to_hit_an_attacker_and_flashes_back_for_life()
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Hold(game, "Spirit Flare");
        var (mine, second, foe) = (Mine(game, 3, 3), Mine(game, 2, 2, "Second"), Foe(game, 7, 7));
        Foe(game, name: "Idle");
        Turn(game, P1);
        Assert.Null(Way(game, it, "{3}{W}"));
        Declare(game, foe);
        Spend(game, it, "{3}{W}");
        Assert.Equal((3, "TU", mine), (Damage(game, foe), Turned(game, mine, second), game.Log.OfType<DamageDealt>().Single().Source));
        Wants(game, new Do("Second|Foe"));
        Spend(game, it, "{1}{W}", "with flashback");
        Assert.Equal((5, "TT", "17:20", Zone.Exile), (Damage(game, foe), Turned(game, mine, second), Lives(game), In(game, it)));
    }

    // ---- Coins and clashes ---------------------------------------------------------------------------------------

    [Theory]
    [InlineData(true, "19:19", 1, 0)]
    [InlineData(false, "20:20", 0, 1)]
    public void Winter_Sky_burns_all_or_lets_each_draw(bool won, string lives, int damage, int drawn)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Toss(game, won);
        Spend(game, "Winter Sky", "{R}");
        Assert.Equal((lives, damage, damage, drawn, drawn), (Lives(game), Damage(game, mine), Damage(game, foe), Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true, "Big", "Strong")]
    [InlineData(false, "Small", "Weak")]
    public void Puppets_Verdict_destroys_the_weak_or_the_strong(bool won, string mine, string theirs)
    {
        var game = Start();
        Mine(game, 2, 5, "Small");
        Mine(game, 3, 1, "Big");
        Foe(game, 0, 1, "Weak");
        Foe(game, 7, 7, "Strong");
        Toss(game, won);
        Spend(game, "Puppet's Verdict", "{1}{R}{R}");
        Assert.Equal((mine, theirs), (Board(game), Board(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Stitch_in_Time_takes_an_extra_turn_for_a_flip_won(bool won)
    {
        var game = Start();
        Toss(game, won);
        Spend(game, "Stitch in Time", "{1}{U}{R}");
        Assert.Equal(won ? [P0] : [], game.ExtraTurns);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Unexpected_Request_lends_the_borrowed_creature_an_Equipment_until_the_end_step(bool arms)
    {
        var game = Start(new Do("Foe|Bonesplitter", no: arms ? null : "attach"));
        var foe = Foe(game);
        var sword = Put(game, "Bonesplitter");
        Put(game, "Short Sword", P1);
        Tire(game, foe);
        Spend(game, "Unexpected Request", "{2}{R}");
        Assert.Equal((P0, false, true, arms ? "4/2" : "2/2"), (Whose(game, foe), Tapped(game, foe), Has(game, foe, "Haste"), PT(game, foe)));
        if (!arms) Pay(game, sword, "{1}", "equip");
        Assert.Equal("4/2", PT(game, foe));
        Combat(game, Step.End, []);
        Assert.Equal((P0, arms ? "2/2" : "4/2", Zone.Battlefield), (Whose(game, foe), PT(game, foe), In(game, sword)));
        Turn(game, P1);
        Assert.Equal((P1, false), (Whose(game, foe), Has(game, foe, "Haste")));
    }

    [Theory]
    [InlineData(5, 2, true, 4)]
    [InlineData(5, 2, false, 0)]
    [InlineData(2, 2, true, 0)]
    public void Scattering_Stroke_turns_the_countered_spell_into_mana_for_a_clash_won(int ours, int yours, bool yes, int mana)
    {
        var game = Start(new Do("Foe", no: yes ? "Clash" : "mana"));
        Duel(game, ours, yours);
        Turn(game, P1);
        var spell = Spend(game, Body("Foe", cost: "{3}{G}"), "{3}{G}", by: P1, settle: false);
        var it = Spend(game, "Scattering Stroke", "{2}{U}{U}");
        Assert.Equal(Zone.Graveyard, In(game, spell));
        Combat(game, Step.Main2, []);
        int Added() => game.Log.OfType<ManaAdded>().Count(x => x.Player == P0 && x.Source == it);
        Assert.Equal(0, Added());
        Turn(game, P0);
        Assert.Equal(mana, Added());
        Combat(game, Step.Main2, []);
        Assert.Equal((mana, true), (Added(), game.Log.OfType<ManaAdded>().Where(x => x.Source == it).All(x => x.Color is null)));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(40)]
    public void Providence_makes_your_life_total_twenty_six(int before)
    {
        var game = Start();
        game.Emit(new LifeChanged(P0, before - 20, "set"));
        Spend(game, "Providence", "{5}{W}{W}");
        Assert.Equal("26:20", Lives(game));
    }

    [Theory]
    [InlineData(true, 26)]
    [InlineData(false, 20)]
    public void Providence_revealed_from_the_opening_hand_works_in_the_first_upkeep(bool yes, int life)
    {
        IDecisionMaker[] agents = [new Do(no: yes ? null : "reveal"), new Do()];
        var game = Game.Start([Cards.DeckOf("A", (Named("Providence"), 1), (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40))], agents, seed: 1, handSize: 1, shuffle: false);
        Assert.Equal(("20:20", 1), (Lives(game), Hand(game)));
        game.PlayTurn(P0);
        Assert.Equal($"{life}:20", Lives(game));
        game.Emit(new LifeChanged(P0, -5, "set"));
        game.PlayTurn(P1);
        game.PlayTurn(P0);
        Assert.Equal(life - 5, Life(game));
    }

    [Theory]
    [InlineData(3, 2, "Mark", "")]
    [InlineData(2, 2, "Mark", "Second")]
    public void Spring_Cleaning_sweeps_their_enchantments_for_a_clash_won(int ours, int yours, string mine, string theirs)
    {
        var game = Start(new Do("Rune"));
        Duel(game, ours, yours);
        Put(game, Rune("Mark"), P0);
        Put(game, Rune(), P1);
        Put(game, Rune("Second"), P1);
        Spend(game, "Spring Cleaning", "{1}{G}");
        Assert.Equal((mine, theirs), (Board(game), Board(game, P1)));
    }

    [Theory]
    [InlineData(3, 2, 1)]
    [InlineData(2, 3, 2)]
    public void Pulling_Teeth_takes_two_cards_for_a_clash_won_and_else_one(int ours, int yours, int left)
    {
        var game = Start(new Do("P1"));
        Duel(game, ours, yours);
        foreach (var name in new[] { "A", "B", "C" }) Hold(game, Rock(name), P1);
        Spend(game, "Pulling Teeth", "{1}{B}");
        Assert.Equal((left, 0, 3 - left), (Hand(game, P1), Hand(game), GraveOf(game, P1).Split(',').Length));
    }

    [Theory]
    [InlineData(5, 2, "TU")]
    [InlineData(2, 2, "UU")]
    public void Pollen_Lullaby_prevents_combat_damage_and_holds_their_creatures_for_a_clash_won(int ours, int yours, string taps)
    {
        var game = Start();
        var (foe, mine) = (Foe(game), Mine(game));
        Duel(game, ours, yours);
        Turn(game, P1);
        Declare(game, foe);
        Spend(game, "Pollen Lullaby", "{1}{W}");
        Blocks(game);
        Strike(game);
        Assert.Equal(("20:20", "T"), (Lives(game), Turned(game, foe)));
        Tire(game, mine);
        Turn(game, P0, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.Equal(taps, Turned(game, foe, mine));
        Turn(game, P0, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.Equal("U", Turned(game, foe));
    }

    [Theory]
    [InlineData(3, 2, 25)]
    [InlineData(3, 3, 20)]
    public void Weed_Strangle_gains_its_toughness_for_a_clash_won(int ours, int yours, int life)
    {
        var game = Start(new Do("Foe"));
        Duel(game, ours, yours);
        var foe = Foe(game, 1, 4);
        Count(game, foe, "+1/+1", 1);
        Spend(game, "Weed Strangle", "{3}{B}{B}");
        Assert.Equal((Zone.Graveyard, life), (In(game, foe), Life(game)));
    }

    [Theory]
    [InlineData("Foe", true, "Foe", false)]
    [InlineData("Siege", true, "Siege", false)]
    [InlineData("Foe", false, "", true)]
    public void Traumatic_Revelation_takes_a_creature_or_battle_or_incubates_three(string card, bool yes, string graveyard, bool egg)
    {
        var game = Start(new Do(yes ? card : "-", yes: yes, few: true));
        foreach (var held in new[] { Body("Foe"), Thing("Siege", "{2}", "Battle"), Rock() }) Hold(game, held, P1);
        Spend(game, "Traumatic Revelation", "{1}{B}");
        Assert.Equal((graveyard, egg ? 1 : 0), (GraveOf(game, P1), Tokens(game).Count));
        if (!egg) return;
        var token = Tokens(game).Single().Id;
        Assert.Equal(("Colorless Artifact Incubator", 3), (Looks(game, token), Counters(game, token)));
        Pay(game, token, "{2}", "transform");
        Assert.Equal("3/3 Colorless Artifact Creature Phyrexian", Looks(game, token));
    }

    [Theory]
    [InlineData(3, 1, false, Zone.Graveyard, 5)]
    [InlineData(1, 3, false, Zone.Graveyard, 1)]
    [InlineData(3, 1, true, Zone.Battlefield, 4)]
    public void Broken_Ambitions_counters_unless_paid_and_mills_four_for_a_clash_won(int ours, int yours, bool pays, Zone zone, int buried)
    {
        var game = Start(new Do("Stone"), new Do(no: pays ? null : "pay"));
        Duel(game, ours, yours);
        Turn(game, P1);
        var spell = Spend(game, Rock("Stone"), "{1}", by: P1, settle: false);
        ObjectId[] lands = [Put(game, "Plains", P1), Put(game, "Plains", P1)];
        Spend(game, "Broken Ambitions", "{2}{U}", any: true);
        Assert.Equal((zone, buried, pays ? "TT" : "UU", 1), (In(game, spell), game.P1().Graveyard.Count, Turned(game, lands), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData(3, 1, true, Zone.Library)]
    [InlineData(3, 1, false, Zone.Hand)]
    [InlineData(1, 1, true, Zone.Hand)]
    public void Whirlpool_Whelm_returns_a_creature_or_for_a_clash_won_puts_it_on_top(int ours, int yours, bool yes, Zone zone)
    {
        var game = Start(new Do("Foe", no: yes ? null : "may"));
        Duel(game, ours, yours);
        var foe = Foe(game);
        Spend(game, "Whirlpool Whelm", "{1}{U}");
        Assert.Equal(zone, In(game, foe));
        if (zone == Zone.Library) Assert.Equal("Foe", Tops(game, 1, P1));
    }

    [Theory]
    [InlineData(3, 1, true)]
    [InlineData(1, 3, false)]
    public void Gilt_Leaf_Ambush_makes_two_Elves_deadly_for_a_clash_won(int ours, int yours, bool deadly)
    {
        var game = Start();
        Duel(game, ours, yours);
        var mine = Mine(game);
        Spend(game, "Gilt-Leaf Ambush", "{2}{G}");
        Assert.Equal(("2 1/1 Green Creature Elf Warrior", deadly ? 2 : 0, false), (Made(game), Tokens(game).Count(x => Has(game, x.Id, "Deathtouch")), Has(game, mine, "Deathtouch")));
        Turn(game, P1);
        Assert.DoesNotContain(Tokens(game), x => Has(game, x.Id, "Deathtouch"));
    }

    [Theory]
    [InlineData("Rock", true, "Rock", "0 0 0")]
    [InlineData("Rock", false, "", "0 2 0")]
    [InlineData("Plains", true, "", "0 2 0")]
    public void Reckoner_Shakedown_takes_a_card_or_strengthens_a_creature_or_Vehicle(string held, bool yes, string graveyard, string counters)
    {
        var game = Start(new Do(yes ? "Rock|Car" : "Car", yes: yes, few: true));
        ObjectId[] mine = [Mine(game), Put(game, Car(), P0), Put(game, Rune(), P0)];
        Hold(game, held == "Rock" ? Rock() : Named("Plains"), P1);
        Spend(game, "Reckoner Shakedown", "{2}{B}");
        Assert.Equal((graveyard, counters), (GraveOf(game, P1), string.Join(" ", mine.Select(x => Counters(game, x)))));
    }

    [Theory]
    [InlineData(3, 1, "6/6", true)]
    [InlineData(1, 1, "4/4", false)]
    public void Fistful_of_Force_gives_more_for_a_clash_won(int ours, int yours, string size, bool trample)
    {
        var game = Start(new Do("Mine"));
        Duel(game, ours, yours);
        var mine = Mine(game);
        Spend(game, "Fistful of Force", "{1}{G}");
        Assert.Equal((size, trample), (PT(game, mine), Has(game, mine, "Trample")));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Trample")));
    }

    [Theory]
    [InlineData(3, 1, "UTT")]
    [InlineData(1, 1, "TTT")]
    public void Woodland_Guidance_returns_a_card_and_untaps_Forests_for_a_clash_won(int ours, int yours, string taps)
    {
        var game = Start(new Do("Rock"));
        Duel(game, ours, yours);
        ObjectId[] lands = [.. Lands(game, 1), .. Lands(game, 1, "Island"), .. Lands(game, 1, "Forest", P1)];
        var rock = Bury(game, Rock());
        var it = Spend(game, "Woodland Guidance", "{3}{G}");
        Assert.Equal((Zone.Hand, taps, Zone.Exile), (In(game, rock), Turned(game, lands), In(game, it)));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Graveyard)]
    public void Divert_Disaster_counters_or_gives_you_a_Lander(bool pays, Zone zone)
    {
        var game = Start(new Do("Stone"), new Do(no: pays ? null : "pay"));
        Turn(game, P1);
        var spell = Spend(game, Rock("Stone"), "{1}", by: P1, settle: false);
        ObjectId[] lands = [Put(game, "Plains", P1), Put(game, "Plains", P1)];
        Spend(game, "Divert Disaster", "{1}{U}");
        Assert.Equal((zone, pays ? "1 Colorless Artifact Lander" : "", "", pays ? "TT" : "UU"), (In(game, spell), Made(game), Made(game, P1), Turned(game, lands)));
        if (!pays) return;
        Pay(game, Tokens(game).Single().Id, "{2}{T}");
        Assert.Equal(("Forest", "T"), (Board(game), string.Concat(game.State.Battlefield.Where(x => x.Controller == P0).Select(x => x.Tapped ? "T" : "U"))));
    }

    [Theory]
    [InlineData("Expel from Orazca", "{1}{U}")]
    [InlineData("Whirlpool Whelm", "{1}{U}")]
    [InlineData("Sweep Away", "{2}{U}")]
    [InlineData("Ether Well", "{3}{U}")]
    public void A_choice_to_put_it_elsewhere_instead_is_asked_in_the_cards_words(string card, string mana)
    {
        var game = Start(new Do("Foe"));
        Duel(game, 3, 1);
        Lands(game, 10);
        var foe = Foe(game, cost: "{R}");
        Turn(game, P1);
        Declare(game, foe);
        Spend(game, card, mana);
        var asked = Assert.Single(Of(game).Asked.OfType<YesNo>(), x => !x.Prompt.StartsWith("Clash"));
        Assert.Matches(@"^You may put (it|that creature|that permanent) on (top|the bottom) of its owner's library instead\?$", asked.Prompt);
    }

    // ---- Traps, "this way", and when and whence it was cast ------------------------------------------------------

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Arrow_Volley_Trap_is_cheap_against_four_attackers_and_divides_five(int attackers, bool cheap)
    {
        var game = Start(new Do("Ann|Ben"));
        var it = Hold(game, "Arrow Volley Trap");
        ObjectId[] foes = [.. new[] { "Ann", "Ben", "Cid", "Dan" }.Take(attackers).Select(x => Foe(game, 1, 9, x))];
        Foe(game, name: "Idle");
        Turn(game, P1);
        Assert.Null(Way(game, it, "{1}{W}", "alt"));
        Declare(game, foes);
        Say(game, "Ann", "4");
        Say(game, "Ben", "1");
        if (cheap) Spend(game, it, "{1}{W}", "alt");
        else
        {
            Assert.Null(Way(game, it, "{1}{W}", "alt"));
            Spend(game, it, "{3}{W}{W}");
        }
        Assert.Equal((4, 1, 5, Sorted(game, foes)), (Damage(game, foes[0]), Damage(game, foes[1]), game.Log.OfType<DamageDealt>().Sum(x => x.Amount), Offer(game)));
    }

    [Theory]
    [InlineData("Black", "{B}", "Flying", true)]
    [InlineData("Black", "{B}", "", false)]
    [InlineData("Blue", "{U}", "Flying", false)]
    public void Slingbow_Trap_is_cheap_against_a_black_flyer(string name, string cost, string keywords, bool cheap)
    {
        var game = Start(new Do("Bird"));
        var it = Hold(game, "Slingbow Trap");
        var (foe, bird) = (Foe(game, name: name, cost: cost, keywords: keywords), Foe(game, name: "Bird", cost: "{W}", keywords: "Flying"));
        Foe(game, name: "Idle", cost: "{B}", keywords: "Flying");
        Turn(game, P1);
        Assert.Null(Way(game, it, "{G}", "alt"));
        Declare(game, foe, bird);
        if (!cheap) Assert.Null(Way(game, it, "{G}", "alt"));
        Spend(game, it, cheap ? "{G}" : "{3}{G}", cheap ? "alt" : null);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, keywords == "" ? "Bird" : $"Bird,{name}"), (In(game, bird), In(game, foe), Offer(game)));
    }

    [Theory]
    [InlineData("{3}{R}", 3, Zone.Exile, false)]
    [InlineData("{3}{R}", 9, Zone.Exile, false)]
    [InlineData("{R}", 3, Zone.Graveyard, true)]
    public void Burn_from_Within_takes_indestructible_and_exiles_what_it_burned(string mana, int toughness, Zone zone, bool indestructible)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, toughness, keywords: "Indestructible");
        Spend(game, "Burn from Within", mana, any: true);
        if (toughness != 3 || indestructible)
        {
            Assert.Equal((Zone.Battlefield, indestructible), (In(game, foe), Has(game, foe, "Indestructible")));
            Dies(game, foe);
        }
        Assert.Equal(zone, In(game, foe));
    }

    [Fact]
    public void Burn_from_Within_lasts_a_turn_and_may_hit_a_player()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game, 3, 9, keywords: "Indestructible"), Foe(game, name: "Other"));
        Spend(game, "Burn from Within", "{3}{R}", any: true);
        Dies(game, other);
        Turn(game, P1);
        Assert.True(Has(game, foe, "Indestructible"));
        Dies(game, foe);
        Assert.Equal("Graveyard,Graveyard", Zones(game, foe, other));
        Turn(game, P0);
        Wants(game, new Do("P1"));
        Spend(game, "Burn from Within", "{2}{R}", any: true);
        Assert.Equal("20:18", Lives(game));
    }

    [Theory]
    [InlineData("Foe", false, "7/5", 3, 20)]
    [InlineData("Foe", true, "3/6", 0, 20)]
    [InlineData("P1", false, "2/5", 0, 17)]
    public void Provoke_the_Trolls_enrages_a_creature_it_hurt(string wants, bool shielded, string size, int damage, int life)
    {
        var game = Start(new Do(wants), new Do("Foe"));
        var foe = Foe(game, 2, 5);
        if (shielded) Spend(game, "Enshrouding Mist", "{W}", by: P1);
        Spend(game, "Provoke the Trolls", "{3}{R}");
        Assert.Equal((size, damage, life), (PT(game, foe), Damage(game, foe), Life(game, P1)));
        Turn(game, P1);
        Assert.Equal("2/5", PT(game, foe));
    }

    [Theory]
    [InlineData("{G}", 1)]
    [InlineData("{1}", 1)]
    [InlineData("{R}", 2)]
    [InlineData("{R}{G}", 2)]
    public void Redcap_Melee_costs_a_land_unless_it_hit_red(string cost, int lands)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 5, cost: cost);
        Lands(game, 2);
        Mine(game);
        Spend(game, "Redcap Melee", "{R}");
        Assert.Equal((4, lands, 1), (Damage(game, foe), On(game, "Forest"), On(game, "Mine")));
    }

    [Theory]
    [InlineData("Rock", "", Zone.Graveyard, 1)]
    [InlineData("Rock", "Indestructible", Zone.Battlefield, 0)]
    [InlineData("Plains", "", Zone.Graveyard, 0)]
    public void Smashing_Success_makes_a_Treasure_of_an_artifact(string name, string keyword, Zone zone, int treasures)
    {
        var game = Start(new Do(name));
        var it = Put(game, name == "Rock" ? Rock() with { Keywords = keyword == "" ? [] : [keyword] } : Named(name), P1);
        Spend(game, "Smashing Success", "{3}{R}");
        Assert.Equal((zone, treasures, 0), (In(game, it), On(game, "Treasure"), On(game, "Treasure", P1)));
        Assert.Equal(treasures > 0, Way(game, Hold(game, Spark(cost: "{G}")), "") is not null);
    }

    [Theory]
    [InlineData("Creature", "", Zone.Graveyard, 20)]
    [InlineData("Enchantment", "", Zone.Graveyard, 18)]
    [InlineData("Enchantment Creature", "", Zone.Graveyard, 18)]
    [InlineData("Enchantment", "Indestructible", Zone.Battlefield, 20)]
    public void Shredders_Technique_costs_two_life_for_an_enchantment(string types, string keyword, Zone zone, int life)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Thing("Foe", "{2}", types.Split(' ')) with { Keywords = keyword == "" ? [] : [keyword] }, P1);
        Put(game, Rock(), P1);
        Spend(game, "Shredder's Technique", "{2}{B}");
        Assert.Equal((zone, life, "Foe"), (In(game, foe), Life(game), Offer(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shredders_Technique_is_sneaked_in_for_an_unblocked_attacker(bool blocked)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Hold(game, "Shredder's Technique");
        Declare(game, mine);
        Assert.Null(Way(game, it, "{B}", "with sneak"));
        Blocks(game, blocked ? [(foe, mine)] : []);
        if (blocked)
        {
            Assert.Null(Way(game, it, "{B}", "with sneak"));
            return;
        }
        Wants(game, new Do("Foe|Mine"));
        Spend(game, it, "{B}", "with sneak");
        Assert.Equal("Hand,Graveyard,Graveyard", Zones(game, mine, foe, it));
    }

    [Theory]
    [InlineData("", Zone.Graveyard, "20:17")]
    [InlineData("Indestructible", Zone.Battlefield, "20:20")]
    public void Kaerveks_Purge_hits_the_controller_of_what_it_destroyed(string keywords, Zone zone, string lives)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 3, keywords: keywords);
        Foe(game, name: "Dear", cost: "{3}");
        Foe(game, name: "Cheap", cost: "{1}");
        Spend(game, "Kaervek's Purge", "{2}{B}{R}", any: true);
        Assert.Equal((zone, lives, "Foe"), (In(game, foe), Lives(game), Offer(game)));
    }

    [Theory]
    [InlineData("Plains", Zone.Hand)]
    [InlineData("Rock", Zone.Graveyard)]
    public void Psychic_Miasma_comes_back_for_a_land_discarded(string card, Zone zone)
    {
        var game = Start(new Do("P1"), new Do(card));
        Hold(game, Named("Plains"), P1);
        Hold(game, Rock(), P1);
        var it = Spend(game, "Psychic Miasma", "{1}{B}");
        Assert.Equal((card, zone), (GraveOf(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData("Pirate", 1)]
    [InlineData("Bear", 0)]
    public void Sirens_Ruse_blinks_a_creature_and_draws_for_a_Pirate(string type, int drawn)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, type: type);
        Give(game, foe, P0);
        Count(game, foe, "+1/+1", 1);
        Foe(game, name: "Other");
        Spend(game, "Siren's Ruse", "{1}{U}");
        Assert.Equal((Zone.Battlefield, P1, 0, drawn, "Foe"), (In(game, foe), Whose(game, foe), Counters(game, foe), Hand(game), Offer(game)));
    }

    [Fact]
    public void Sirens_Ruse_draws_for_a_Pirate_token_that_is_gone()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Body("Mine", type: "Pirate") with { IsToken = true }, P0);
        Spend(game, "Siren's Ruse", "{1}{U}");
        Assert.Equal((0, 1), (On(game, "Mine"), Hand(game)));
        Assert.NotEqual(Zone.Battlefield, game.State.Object(mine)?.Zone ?? Zone.Exile);
    }

    [Theory]
    [InlineData("Rock", 16)]
    [InlineData("Plains", 20)]
    public void Vengeful_Rebirth_deals_the_mana_value_of_a_nonland_card_returned(string card, int life)
    {
        var game = Start(new Do($"{card}|P1"));
        var back = Bury(game, card == "Rock" ? Rock(cost: "{3}{W}") : Named(card));
        var it = Spend(game, "Vengeful Rebirth", "{4}{R}{G}");
        Assert.Equal((Zone.Hand, life, Zone.Exile), (In(game, back), Life(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData("main", 3)]
    [InlineData("combat", 2)]
    [InlineData("theirs", 2)]
    public void Sulfurous_Blast_deals_three_in_your_main_phase(string when, int damage)
    {
        var game = Start();
        var (mine, foe) = (Mine(game, 4, 4), Foe(game, 4, 4));
        At(game, when);
        Spend(game, "Sulfurous Blast", "{2}{R}{R}");
        Assert.Equal((damage, damage, $"{20 - damage}:{20 - damage}"), (Damage(game, mine), Damage(game, foe), Lives(game)));
    }

    /// <summary>Your main phase, your combat or the other player's main phase.</summary>
    static void At(Game game, string when)
    {
        if (when == "combat") Declare(game);
        if (when == "theirs") Turn(game, P1);
        if (when == "second") Combat(game, Step.Main2, []);
    }

    [Theory]
    [InlineData("main", 1)]
    [InlineData("second", 1)]
    [InlineData("combat", 3)]
    [InlineData("theirs", 3)]
    public void Haunting_Hymn_takes_four_cards_in_your_main_phase(string when, int left)
    {
        var game = Start(new Do("P1"));
        foreach (var name in new[] { "A", "B", "C", "D", "E" }) Hold(game, Rock(name), P1);
        At(game, when);
        Spend(game, "Haunting Hymn", "{4}{B}{B}");
        Assert.Equal((left, 5 - left), (Hand(game, P1), game.P1().Graveyard.Count));
    }

    [Theory]
    [InlineData("main", "6/6")]
    [InlineData("combat", "4/4")]
    [InlineData("theirs", "4/4")]
    public void Might_of_Old_Krosa_gives_four_in_your_main_phase(string when, string size)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        At(game, when);
        Spend(game, "Might of Old Krosa", "{G}");
        Assert.Equal(size, PT(game, mine));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("main", true, "")]
    [InlineData("main", false, "Rune")]
    [InlineData("combat", true, "Rune")]
    [InlineData("theirs", true, "Rune")]
    public void Return_to_Dust_may_exile_a_second_in_your_main_phase(string when, bool yes, string left)
    {
        var game = Start(new Do("Rune|Rock", yes: yes));
        var (rock, rune) = (Put(game, Rock(), P1), Put(game, Rune(), P1));
        At(game, when);
        Of(game).Aims.Enqueue("Rock");
        Spend(game, "Return to Dust", "{2}{W}{W}");
        Assert.Equal((left, Zone.Exile, left == "" ? Zone.Exile : Zone.Battlefield), (Board(game, P1), In(game, rock), In(game, rune)));
    }

    [Theory]
    [InlineData("main", 2)]
    [InlineData("combat", 1)]
    [InlineData("theirs", 1)]
    public void Careful_Consideration_discards_two_in_your_main_phase_and_else_three(string when, int hand)
    {
        var game = Start(new Do("P0"));
        At(game, when);
        Spend(game, "Careful Consideration", "{2}{U}{U}");
        Assert.Equal((hand, 4 - hand + 1, 4), (Hand(game), game.P0().Graveyard.Count, game.Log.OfType<Drew>().Count(x => x.Player == P0)));
    }

    [Theory]
    [InlineData(false, "{R}{R}", "P1", 14, 0)]
    [InlineData(true, "{3}{R}{R}", "P1", 11, 0)]
    [InlineData(true, "{3}{R}{R}", "Foe", 17, 6)]
    public void Increasing_Vengeance_copies_your_spell_or_from_the_graveyard_twice(bool back, string mana, string copies, int life, int damage)
    {
        var game = Start(new Do("P1"), new Do("P1"));
        var foe = Foe(game, 9, 9);
        var it = Hold(game, "Increasing Vengeance");
        if (back) game.MoveToZone(it, Zone.Graveyard);
        Spend(game, "Ancestral Recall", "{U}", by: P1, settle: false);
        Assert.Null(Way(game, it, mana, back ? "with flashback" : null));
        Spend(game, "Lightning Bolt", "{R}", settle: false);
        Wants(game, new Do($"Lightning Bolt|{copies}"));
        Spend(game, it, mana, back ? "with flashback" : null);
        Assert.Equal((life, damage, back ? Zone.Exile : Zone.Graveyard), (Life(game, P1), Damage(game, foe), In(game, it)));
    }

    [Fact]
    public void Increasing_Devotion_makes_five_Humans_and_ten_from_the_graveyard()
    {
        var game = Start();
        var it = Spend(game, "Increasing Devotion", "{3}{W}{W}");
        Assert.Equal("5 1/1 White Creature Human", Made(game));
        Spend(game, it, "{7}{W}{W}", "with flashback");
        Assert.Equal(("15 1/1 White Creature Human", Zone.Exile), (Made(game), In(game, it)));
    }

    [Fact]
    public void Plunder_the_Trollshaws_draws_one_and_two_from_the_graveyard()
    {
        var game = Start();
        var it = Spend(game, "Plunder the Trollshaws", "{1}{U}");
        Assert.Equal(1, Hand(game));
        Spend(game, it, "{3}{U}", "with flashback");
        Assert.Equal((3, Zone.Exile), (Hand(game), In(game, it)));
    }

    [Fact]
    public void Tidings_of_War_amasses_one_and_three_from_the_graveyard()
    {
        var game = Start();
        var it = Spend(game, "Tidings of War", "{R}");
        Assert.Equal("1 1/1 Black Creature Army Goblin", Made(game));
        Spend(game, it, "{3}{R}", "with flashback");
        Assert.Equal(("1 4/4 Black Creature Army Goblin", Zone.Exile, 4), (Made(game), In(game, it), Counters(game, Tokens(game).Single().Id)));
    }

    [Fact]
    public void Increasing_Savagery_puts_five_counters_and_ten_from_the_graveyard()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Spend(game, "Increasing Savagery", "{2}{G}{G}");
        Assert.Equal((5, "7/7"), (Counters(game, mine), PT(game, mine)));
        Spend(game, it, "{5}{G}{G}", "with flashback");
        Assert.Equal((15, Zone.Exile), (Counters(game, mine), In(game, it)));
    }

    [Theory]
    [InlineData("Might of Old Krosa", "{G}", "Mine", "8/8 12/12 20 0")]
    [InlineData("Ribbons of Night", "{3}{U}{B}", "Foe", "2/2 12/12 28 1")]
    [InlineData("Candy Grapple", "{1}{B}", "Foe|Rock", "2/2 2/2 20 0")]
    [InlineData("Foundry Helix", "{1}{R}{W}", "Foe|Rock", "2/2 12/12 28 0")]
    [InlineData("Haunting Hymn", "{4}{B}{B}", "P1", "2/2 12/12 20 0")]
    public void A_copy_was_not_cast_or_paid_for_but_keeps_what_was_sacrificed(string card, string mana, string wants, string after)
    {
        var game = Start(new Do(wants));
        var (mine, foe) = (Mine(game), Foe(game, 12, 12));
        Put(game, Rock(), P0);
        foreach (var name in "ABCDEFGH") Hold(game, Rock($"{name}"), P1);
        Spend(game, card, mana, any: true, settle: false);
        Of(game).Aims.Enqueue(card);
        Spend(game, "Increasing Vengeance", "{R}{R}");
        Assert.Equal(after, $"{PTs(game, mine, foe)} {Life(game)} {Hand(game)}");
        Assert.Equal(card == "Haunting Hymn" ? 2 : 8, Hand(game, P1));
    }

    [Fact]
    public void Plunder_the_Trollshaws_copied_draws_one_for_the_copy()
    {
        var game = Start(new Do("Plunder the Trollshaws"));
        var it = Bury(game, Named("Plunder the Trollshaws"));
        Spend(game, it, "{3}{U}", "with flashback", settle: false);
        Spend(game, "Increasing Vengeance", "{R}{R}");
        Assert.Equal(3, Hand(game));
    }
}
