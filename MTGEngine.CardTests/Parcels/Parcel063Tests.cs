using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 063: "whenever/when …, draw a card", "…, exile …", fights and "for each …, …", each from one trigger.</summary>
public sealed class Parcel063Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, and keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            return rest.Decide(state, decision);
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

    /// <summary>The names offered by the last choice of objects or players whose prompt has this part.</summary>
    static string Offer(Game game, string part = "", PlayerId? who = null) =>
        Of(game, who).Asked.OfType<ChooseTargets>().LastOrDefault(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase)) is { } asked ? string.Join(",", asked.Candidates.Select(x => Name(game.State, x)).Order()) : null;

    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    static ObjectId Stone(Game game, PlayerId? owner = null, string name = "Stone") => Put(game, Thing(name, "{2}", "Artifact"), owner ?? P0);

    static ObjectId Charm(Game game, PlayerId? owner = null, string name = "Charm", string cost = "{1}{W}") => Put(game, Thing(name, cost, "Enchantment"), owner ?? P0);

    static CardDefinition Trick(string cost = "{1}", string type = "Sorcery", string name = "Trick") => Thing(name, cost, type);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Hand);

    static ObjectId Held(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Hand);

    static ObjectId Grave(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Graveyard);

    static ObjectId Grave(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Graveyard);

    /// <summary>Puts cards that do nothing on top of a library, the first one topmost: "Ox:3" is a creature of mana value 3, "Rune:1:Instant" a card of that type, and a basic land is itself.</summary>
    static ObjectId[] Deck(Game game, string cards, PlayerId? of = null)
    {
        var ids = cards.Split(' ').Reverse().Select(x => x.Split(':')).Select(x => Top(game, x.Length == 1 ? Named(x[0]) : x.Length == 2 ? Creature(x[0], cost: $"{{{x[1]}}}") : Thing(x[0], $"{{{x[1]}}}", x[2].Split('+')), of)).ToArray();
        return [.. ids.Reverse()];
    }

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

    /// <summary>How many cards were looked at by each scry (or surveil) so far.</summary>
    static string Scried(Game game, PlayerId? of = null, bool surveil = false) =>
        string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == (of ?? P0)).Select(x => x.Top.Count + x.Bottom.Count));

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static string All(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

    static void Gain(Game game, int life, PlayerId? who = null)
    {
        game.ChangeLife(who ?? P0, life, "test");
        Settle(game);
    }

    static void Go(Game game, Step step) => Combat(game, step, []);

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps) Go(game, step);
        if (steps.Length == 0) game.Emit(new StepBegan(Step.Main1, player));
    }

    /// <summary>These attack, and what triggers has resolved. Names all that attack.</summary>
    static string Declare(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        return string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name));
    }

    /// <summary>After <see cref="Declare"/>: these are the blocks wanted. Names all that block.</summary>
    static string Blocks(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        Combat(game, Step.DeclareBlockers, [], blocks);
        return string.Join(",", game.State.Battlefield.Where(x => x.Blocking is not null).Select(x => x.Card.Name));
    }

    static void Strike(Game game)
    {
        Go(game, Step.CombatDamage);
        Go(game, Step.EndCombat);
        game.Emit(new CombatEnded());
    }

    static bool For(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card && (way is null || Game.AlternativeName(x.Alternative) == way));
    }

    /// <summary>Casts the card from where it is for this mana, in the way named ("with mutate").</summary>
    static ObjectId As(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null, bool settle = true, int left = 0)
    {
        Assert.True(For(game, card, mana, way, by), "not offered");
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card && (way is null || Game.AlternativeName(x.Alternative) == way)), by ?? P0);
        Assert.Equal(left, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId As(Game game, string card, string mana, string way = null, PlayerId? by = null, bool settle = true) => As(game, Held(game, card, by), mana, way, by, settle);

    static ObjectId As(Game game, CardDefinition card, string mana, string way = null, PlayerId? by = null, bool settle = true) => As(game, Held(game, card, by), mana, way, by, settle);

    static ObjectId Come(Game game, CardDefinition card, PlayerId? owner = null)
    {
        var id = Put(game, card, owner ?? P0);
        Settle(game);
        return id;
    }

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static void Unmask(Game game, ObjectId id, string mana)
    {
        foreach (var less in TooLittle(mana))
        {
            Pool(game, less);
            game.Emit(new PriorityGiven(P0));
            Assert.Empty(game.LegalActions(P0).OfType<TurnFaceUp>());
        }
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == id), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
    }

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Mayhem" or "Mutate" or "Backup" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle" or "Suspend" or "Typecycling" or "Warp" or "Evoke" or "Unearth")).Order());

    /// <summary>"4/4 Flying,Trample": size and every keyword but those that say how it is cast or cycled.</summary>
    static string Is(Game game, params ObjectId[] ids) => string.Join("; ", ids.Select(x => $"{PT(game, x)} {Kw(game, x)}".Trim()));

    static string Counted(Game game, string kind, params ObjectId[] ids) => string.Join(",", ids.Select(x => Counters(game, x, kind)));

    /// <summary>Casts a card in this way for exactly this mana, after seeing that less isn't enough.</summary>
    static ObjectId Way(Game game, string card, string mana, string way, bool settle = true)
    {
        var id = Held(game, card);
        foreach (var less in TooLittle(mana))
            Assert.False(For(game, id, less, way), $"castable for {less}");
        return As(game, id, mana, way, settle: settle);
    }

    /// <summary>A spell that does nothing is cast and, unless told otherwise, resolves with what it triggered.</summary>
    static ObjectId Spell(Game game, string cost, string type = "Instant", PlayerId? by = null, bool settle = true) => As(game, Trick(cost, type), cost, by: by, settle: settle);

    /// <summary>From now on everything that may attack does, and not what the last fight named.</summary>
    static void All(Game game)
    {
        foreach (var who in new[] { P0, P1 }) (Of(game, who).Rest.Attacking, Of(game, who).Rest.Blocking) = (null, null);
    }

    static void Draws(Game game, int count, PlayerId? who = null)
    {
        game.Draw(who ?? P0, count);
        Settle(game);
    }

    /// <summary>Taps it without anything else, for a play about untapping.</summary>
    static void Tire(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    /// <summary>Does this in a main phase of the other player's turn, and goes on in your next.</summary>
    static void Theirs(Game game, Action does)
    {
        Turn(game, P1);
        does();
        Turn(game, P0);
    }

    static ObjectId Junk(Game game, PlayerId? of = null, string name = "Junk") => Held(game, Trick(name: name), of);

    /// <summary>What has triggered waits on the stack while this happens, and then resolves.</summary>
    static void Before(Game game, Action happens)
    {
        game.CheckStateAndTriggers();
        Assert.NotEmpty(game.State.Stack);
        happens();
        Settle(game);
    }

    static void Bounce(Game game, ObjectId id) => game.MoveToZone(id, Zone.Hand);

    /// <summary>The next coin comes up as told.</summary>
    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

    static void Lands(Game game, string name, int count, PlayerId? of = null)
    {
        for (var i = 0; i < count; i++) Put(game, name, of);
    }

    static int Drawn(Game game, PlayerId? of = null) => game.Log.OfType<Drew>().Count(x => x.Player == (of ?? P0) && x.Card is not null);

    /// <summary>A permanent changes its controller for good.</summary>
    static void Taken(Game game, ObjectId id, PlayerId by)
    {
        game.Emit(new ControlChanged(id, by));
        Settle(game);
    }

    /// <summary>Casts the back face of a card from the hand for exactly this mana.</summary>
    static ObjectId Back(Game game, string card, string mana)
    {
        var id = Held(game, card);
        bool Open() => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == id && x.Alternative == Game.BackFaceCast);
        foreach (var less in TooLittle(mana))
        {
            Pool(game, less);
            game.Emit(new PriorityGiven(P0));
            Assert.False(Open(), $"castable for {less}");
        }
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == id && x.Alternative == Game.BackFaceCast), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
    }

    /// <summary>The next turn, with the day or night that the last one's spells make of it.</summary>
    static void Dawn(Game game, PlayerId player)
    {
        var spells = game.State.ThisTurnEventList.OfType<SpellCast>().Count(x => x.Item.Controller == game.State.ActivePlayer);
        Turn(game, player);
        typeof(Game).GetMethod("DayNightAtTurnStart", Hidden).Invoke(game, [spells]);
        Settle(game);
    }

    static CardDefinition Gear => Thing("Gear", "{1}", "Artifact");

    static CardDefinition Golem(string name = "Golem", int power = 2, int toughness = 2, string cost = "{2}") => Body(name, power, toughness, "Golem", cost) with { Types = ["Artifact", "Creature"] };

    [Fact]
    public void Stone_Haven_Outfitter_strengthens_the_equipped_and_draws_as_they_die()
    {
        var game = Start();
        var it = Play(game, "Stone Haven Outfitter", "{1}{W}");
        var (worn, bare, foe) = (Mine(game), Mine(game, name: "Bare"), Foe(game));
        Wear(game, "Leonin Scimitar", worn);
        Wear(game, "Leonin Scimitar", worn);
        Wear(game, "Leonin Scimitar", foe, P1);
        Assert.Equal("5/5; 2/2; 2/2; 3/3", Is(game, worn, bare, it, foe));
        Dies(game, bare);
        Dies(game, foe);
        Assert.Equal(0, Drawn(game));
        Dies(game, worn);
        Assert.Equal(1, Drawn(game));
        Wear(game, "Leonin Scimitar", it);
        Assert.Equal("4/4", PT(game, it));
        Dies(game, it);
        Assert.Equal(2, Drawn(game));
    }

    [Theory]
    [InlineData(1, 4, 0, true, 1)]
    [InlineData(5, 3, 0, true, 0)]
    [InlineData(4, 4, 0, false, 0)]
    [InlineData(4, 4, 1, true, 0)]
    public void Ulvenwald_Observer_draws_for_a_creature_of_toughness_four_that_dies(int power, int toughness, int shrunk, bool mine, int drawn)
    {
        var game = Start();
        Play(game, "Ulvenwald Observer", "{4}{G}{G}");
        var it = mine ? Mine(game, power, toughness) : Foe(game, power, toughness);
        Count(game, it, "-1/-1", shrunk);
        Dies(game, it);
        Assert.Equal(drawn, Drawn(game));
    }

    [Fact]
    public void Ulvenwald_Observer_dying_with_others_draws_for_each_and_itself()
    {
        var game = Start();
        Put(game, "Ulvenwald Observer");
        Mine(game, 0, 6);
        Mine(game);
        Cast(game, "Day of Judgment");
        Assert.Equal(2, Drawn(game));
    }

    [Fact]
    public void Shaile_puts_counters_on_all_that_entered_under_your_control_this_turn()
    {
        var game = Start();
        var old = Mine(game, name: "Old");
        Turn(game, P0);
        var lent = Foe(game, name: "Lent");
        Taken(game, lent, P0);
        var (fresh, given, foe) = (Mine(game), Mine(game, name: "Given"), Foe(game));
        Taken(game, given, P1);
        var it = Play(game, "Shaile, Dean of Radiance // Embrose, Dean of Shadow", "{1}{W}");
        Assert.Equal("1/1 Flying,Vigilance", Is(game, it));
        Pay(game, it, "{T}");
        Assert.Equal("0,0,1,1,0,1", Counted(game, "+1/+1", old, lent, fresh, given, foe, it));
    }

    [Fact]
    public void Embrose_grows_another_creature_and_hurts_it_and_draws_for_those_that_die_grown()
    {
        var game = Start(new Do("Small|Big|Foe"));
        var it = Back(game, "Shaile, Dean of Radiance // Embrose, Dean of Shadow", "{2}{B}{B}");
        Assert.Equal("4/4 Black Creature Human Warlock", Looks(game, it));
        var (small, big, foe) = (Mine(game, 1, 1, "Small"), Mine(game, name: "Big"), Foe(game, 1, 1));
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, 1, "Big,Foe,Small"), (In(game, small), Drawn(game), Offer(game)));
        game.Emit(new Untapped(it));
        Use(game, it);
        Assert.Equal(("3/3", 2, 1), (PT(game, big), Damage(game, big), Drawn(game)));
        Taken(game, big, P1);
        Dies(game, big);
        game.Emit(new Untapped(it));
        Use(game, it);
        Assert.Equal((Zone.Graveyard, 1), (In(game, foe), Drawn(game)));
        Dies(game, Mine(game));
        Assert.Equal(1, Drawn(game));
        Count(game, it, "+1/+1", 1);
        Dies(game, it);
        Assert.Equal(2, Drawn(game));
    }

    [Fact]
    public void The_Scorpion_God_shrinks_another_creature_and_draws_when_a_shrunken_one_dies()
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "The Scorpion God", "{3}{B}{R}");
        var (mine, foe, bare) = (Mine(game), Foe(game, 1, 1), Foe(game, name: "Bare"));
        Pay(game, it, "{1}{B}{R}");
        Assert.Equal((Zone.Graveyard, 1, "Bare,Foe,Mine"), (In(game, foe), Drawn(game), Offer(game)));
        Dies(game, bare);
        Assert.Equal(1, Drawn(game));
        Pay(game, it, "{1}{B}{R}");
        Assert.Equal(("1/1", 1), (PT(game, mine), Drawn(game)));
        Pay(game, it, "{1}{B}{R}");
        Assert.Equal((Zone.Graveyard, 2), (In(game, mine), Drawn(game)));
    }

    [Fact]
    public void The_Scorpion_God_draws_for_its_own_death_and_comes_back_to_its_owners_hand_at_the_end_step()
    {
        var game = Start();
        var it = Put(game, "The Scorpion God");
        Count(game, it, "-1/-1", 2);
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Drawn(game)));
        Begin(game, Step.End);
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Theory]
    [InlineData("Wolf", true)]
    [InlineData("Werewolf", true)]
    [InlineData("Bear", false)]
    public void Wolfkin_Outcast_costs_less_beside_a_Wolf_or_Werewolf(string type, bool less)
    {
        var game = Start();
        Mine(game, type: type);
        Foe(game, type: "Wolf");
        var it = Held(game, "Wolfkin Outcast // Wedding Crasher");
        Assert.Equal((less, false), (Castable(game, it, "{3}{G}"), Castable(game, it, "{2}{G}")));
    }

    [Fact]
    public void Wolfkin_Outcast_turns_with_the_night_and_Wedding_Crasher_draws_for_the_pack()
    {
        var game = Start();
        var it = Play(game, "Wolfkin Outcast // Wedding Crasher", "{5}{G}");
        Assert.Equal("5/4 Green Creature Human Werewolf", Looks(game, it));
        var (wolf, other, bear, foe) = (Mine(game, type: "Wolf"), Mine(game, type: "Werewolf"), Mine(game), Foe(game, type: "Wolf"));
        Dies(game, wolf);
        Dawn(game, P1);
        Assert.Equal(("5/4", 0), (PT(game, it), Drawn(game)));
        Dawn(game, P0);
        Assert.Equal("6/5 Green Creature Werewolf", Looks(game, it));
        Dies(game, bear);
        Dies(game, foe);
        Assert.Equal(0, Drawn(game));
        Dies(game, other);
        Assert.Equal(1, Drawn(game));
        Spell(game, "{1}");
        Spell(game, "{1}");
        Dawn(game, P1);
        Assert.Equal("5/4", PT(game, it));
        game.SetDayNight("Night");
        Settle(game);
        Assert.Equal("6/5", PT(game, it));
        Dies(game, it);
        Assert.Equal(2, Drawn(game));
    }

    [Fact]
    public void Rite_of_Harmony_draws_for_each_creature_or_enchantment_of_yours_this_turn_and_flashes_back()
    {
        var game = Start();
        Mine(game);
        var it = Play(game, "Rite of Harmony", "{G}{W}");
        Assert.Equal(0, Drawn(game));
        Mine(game);
        Settle(game);
        Assert.Equal(1, Drawn(game));
        Charm(game);
        Settle(game);
        Assert.Equal(2, Drawn(game));
        Stone(game);
        Foe(game);
        Settle(game);
        Assert.Equal(2, Drawn(game));
        Come(game, Body("Both") with { Types = ["Enchantment", "Creature"] });
        Assert.Equal(3, Drawn(game));
        Turn(game, P0);
        Come(game, Bear);
        Assert.Equal(3, Drawn(game));
        foreach (var less in TooLittle("{2}{G}{W}")) Assert.False(For(game, it, less));
        As(game, it, "{2}{G}{W}", "with flashback");
        Come(game, Bear);
        Assert.Equal((Zone.Exile, 4), (In(game, it), Drawn(game)));
    }

    [Fact]
    public void Caretakers_Talent_draws_once_a_turn_for_tokens_and_rises_to_copy_and_to_strengthen_them()
    {
        var game = Start(new Do("Soldier"));
        var it = Play(game, "Caretaker's Talent", "{2}{W}");
        Mine(game);
        Settle(game);
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal(0, Drawn(game));
        Cast(game, "Raise the Alarm");
        Assert.Equal((1, 2), (Drawn(game), Tokens(game).Count));
        Cast(game, "Raise the Alarm");
        Assert.Equal((1, 4), (Drawn(game), Tokens(game).Count));
        Turn(game, P0);
        Assert.False(Offered(game, it, "{3}{W}", "level 3"));
        Pay(game, it, "{W}", "level 2");
        Assert.Equal((2, 5, "1/1"), (Drawn(game), Tokens(game).Count, PT(game, Tokens(game)[0].Id)));
        Assert.False(Offered(game, it, "{W}", "level 2"));
        Pay(game, it, "{3}{W}", "level 3");
        Assert.Equal((5, "3/3", "1/1"), (Tokens(game).Count, PT(game, Tokens(game)[0].Id), PT(game, Tokens(game, P1)[0].Id)));
        Assert.Equal("2/2", PT(game, game.State.Battlefield.First(x => x.Card.Name == "Mine").Id));
        Cast(game, "Raise the Alarm");
        Assert.Equal(2, Drawn(game));
    }

    [Fact]
    public void Losheel_shields_attacking_artifact_creatures_alone()
    {
        var game = Start();
        Play(game, "Losheel, Clockwork Scholar", "{2}{W}");
        var (golem, mine) = (Put(game, Golem(), P0), Mine(game));
        var (first, second) = (Foe(game, 5, 5, "First"), Foe(game, 5, 5, "Second"));
        Fight(game, [golem, mine], (first, golem), (second, mine));
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, 2), (In(game, golem), In(game, mine), Damage(game, first)));
        Hit(game, first, golem, 1);
        Assert.Equal(1, Damage(game, golem));
        game.Emit(new Untapped(golem));
        Turn(game, P1);
        Fight(game, [first], (golem, first));
        Assert.Equal(Zone.Graveyard, In(game, golem));
    }

    [Fact]
    public void Losheel_draws_once_a_turn_as_artifact_creatures_of_yours_enter()
    {
        var game = Start();
        Put(game, "Losheel, Clockwork Scholar");
        Put(game, Golem(), P1);
        Put(game, Gear, P0);
        Mine(game);
        Settle(game);
        Assert.Equal(0, Drawn(game));
        As(game, Golem(), "{2}");
        Assert.Equal(1, Drawn(game));
        As(game, Golem(), "{2}");
        Assert.Equal(1, Drawn(game));
        Turn(game, P1);
        Come(game, Golem());
        Assert.Equal(2, Drawn(game));
    }

    [Fact]
    public void Tocasias_Welcome_draws_once_a_turn_for_creatures_of_mana_value_three_or_less()
    {
        var game = Start();
        Play(game, "Tocasia's Welcome", "{2}{W}");
        Mine(game, cost: "{3}{G}");
        Foe(game);
        Stone(game);
        Settle(game);
        Assert.Equal(0, Drawn(game));
        Come(game, Body("Three", cost: "{2}{G}"));
        Assert.Equal(1, Drawn(game));
        Come(game, Bear);
        Assert.Equal(1, Drawn(game));
        Turn(game, P0);
        Cast(game, "Raise the Alarm");
        Assert.Equal(2, Drawn(game));
    }

    [Fact]
    public void Gladewalker_Ritualist_draws_for_each_other_one_of_its_name()
    {
        var game = Start();
        var it = Play(game, "Gladewalker Ritualist", "{2}{G}");
        Assert.True(Has(game, it, "Changeling"));
        Come(game, Bear);
        Come(game, Named("Gladewalker Ritualist"), P1);
        Assert.Equal(0, Drawn(game));
        Play(game, "Gladewalker Ritualist", "{2}{G}");
        Assert.Equal(1, Drawn(game));
        Play(game, "Gladewalker Ritualist", "{2}{G}");
        Assert.Equal(3, Drawn(game));
    }

    [Fact]
    public void Gladewalker_Ritualists_that_enter_together_see_each_other()
    {
        var game = Start();
        Grave(game, "Gladewalker Ritualist");
        Grave(game, "Gladewalker Ritualist");
        Cast(game, "Living Death");
        Assert.Equal((2, 2), (On(game, "Gladewalker Ritualist"), Drawn(game)));
    }

    [Fact]
    public void Kadena_makes_the_first_face_down_spell_of_a_turn_cheaper_and_draws_for_each()
    {
        var game = Start();
        Play(game, "Kadena, Slinking Sorcerer", "{1}{B}{G}{U}");
        Mine(game);
        Settle(game);
        Assert.Equal(0, Drawn(game));
        As(game, "Battering Craghorn", "", "face down");
        Assert.Equal(1, Drawn(game));
        var second = Held(game, "Battering Craghorn");
        Assert.False(For(game, second, "{2}", "face down"));
        As(game, second, "{3}", "face down");
        Assert.Equal((2, "2/2"), (Drawn(game), PT(game, second)));
        Turn(game, P1);
        As(game, "Battering Craghorn", "{3}", "face down", P1);
        Assert.Equal((2, 0), (Drawn(game), Drawn(game, P1)));
        Turn(game, P0);
        Assert.True(For(game, Held(game, "Battering Craghorn"), "", "face down"));
    }

    [Fact]
    public void Outcaster_Trailblazer_adds_a_mana_and_draws_for_another_of_power_four()
    {
        var game = Start(new Do(says: "Blue"));
        Play(game, "Outcaster Trailblazer", "{2}{G}");
        Assert.Equal((1, 1, 0), (game.P0().Pool.Total, game.P0().Pool.Colored.GetValueOrDefault(Color.Blue), Drawn(game)));
        Come(game, Body("Three", 3, 5));
        Come(game, Body("Theirs", 5, 5), P1);
        Assert.Equal(0, Drawn(game));
        Come(game, Body("Four", 4, 1));
        Assert.Equal(1, Drawn(game));
        Put(game, "Glorious Anthem");
        Come(game, Body("Three", 3, 5));
        Assert.Equal(2, Drawn(game));
    }

    [Fact]
    public void Outcaster_Trailblazer_is_plotted_and_cast_for_nothing_on_a_later_turn()
    {
        var game = Start();
        var it = Way(game, "Outcaster Trailblazer", "{2}{G}", "plot");
        Assert.Equal((Zone.Exile, false), (In(game, it), For(game, it, "", "plotted")));
        Turn(game, P0);
        As(game, it, "", "plotted", left: 0);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Ashioks_Reaper_draws_as_an_enchantment_you_control_goes_to_a_graveyard()
    {
        var game = Start();
        Play(game, "Ashiok's Reaper", "{3}{B}");
        Dies(game, Charm(game, P1));
        Dies(game, Stone(game));
        Bounce(game, Charm(game));
        Settle(game);
        Assert.Equal(0, Drawn(game));
        Dies(game, Charm(game));
        Assert.Equal(1, Drawn(game));
        var lent = Charm(game, P1);
        Taken(game, lent, P0);
        Dies(game, lent);
        Assert.Equal(2, Drawn(game));
        game.Discard(P0, Held(game, Trick(type: "Enchantment")));
        Settle(game);
        Assert.Equal(2, Drawn(game));
    }

    [Fact]
    public void Femeref_Enchantress_draws_for_any_enchantment_that_goes_from_the_battlefield_to_a_graveyard()
    {
        var game = Start();
        var it = Play(game, "Femeref Enchantress", "{G}{W}");
        Dies(game, Charm(game));
        Dies(game, Charm(game, P1));
        Assert.Equal((2, 0), (Drawn(game), Drawn(game, P1)));
        Dies(game, Stone(game));
        game.Discard(P0, Held(game, Trick(type: "Enchantment")));
        Assert.Equal(2, Drawn(game));
        Wear(game, "Holy Strength", it);
        Cast(game, "Day of Judgment");
        Assert.Equal((Zone.Graveyard, 0, 2), (In(game, it), On(game, "Holy Strength"), Drawn(game)));
    }

    [Fact]
    public void Secret_Plans_toughens_the_hidden_and_draws_as_yours_are_turned_up()
    {
        var game = Start();
        Play(game, "Secret Plans", "{G}{U}");
        var (it, hurt) = (As(game, "Battering Craghorn", "{3}", "face down"), As(game, "Battering Craghorn", "{3}", "face down"));
        Turn(game, P1);
        var theirs = As(game, "Battering Craghorn", "{3}", "face down", P1);
        Turn(game, P0);
        Assert.Equal("2/3; 2/2; 2/2", Is(game, it, theirs, Mine(game)));
        Unmask(game, it, "{1}{R}{R}");
        Assert.Equal(("3/1 First Strike", 1), (Is(game, it).Replace("FirstStrike", "First Strike"), Drawn(game)));
        game.Emit(new TurnedFace(theirs, false));
        Settle(game);
        Assert.Equal(1, Drawn(game));
        Hit(game, it, hurt, 2);
        Assert.Equal(Zone.Battlefield, In(game, hurt));
        Unmask(game, hurt, "{1}{R}{R}");
        Assert.Equal((Zone.Graveyard, 2), (In(game, hurt), Drawn(game)));
    }

    [Fact]
    public void Kishla_Skimmer_draws_once_as_cards_leave_your_graveyard_in_your_turn()
    {
        var game = Start();
        var it = Play(game, "Kishla Skimmer", "{G}{U}");
        Assert.Equal("2/2 Flying", Is(game, it));
        var (a, b, c, theirs) = (Grave(game, Bear), Grave(game, Bear), Grave(game, Bear), Grave(game, Bear, P1));
        void Leave(ObjectId id)
        {
            game.MoveToZone(id, Zone.Exile);
            Settle(game);
        }
        Leave(theirs);
        Assert.Equal(0, Drawn(game));
        Leave(a);
        Assert.Equal(1, Drawn(game));
        Leave(b);
        Assert.Equal(1, Drawn(game));
        Turn(game, P1);
        Leave(c);
        Assert.Equal(1, Drawn(game));
    }

    [Fact]
    public void Dour_Port_Mage_returns_another_creature_and_draws_as_one_leaves_without_dying()
    {
        var game = Start();
        var it = Play(game, "Dour Port-Mage", "{1}{U}");
        var (mine, foe) = (Mine(game), Foe(game));
        Dies(game, Mine(game, name: "Doomed"));
        Bounce(game, foe);
        Bounce(game, Stone(game));
        Settle(game);
        Assert.Equal(0, Drawn(game));
        Foe(game);
        Pay(game, it, "{1}{U}{T}");
        Assert.Equal((Zone.Hand, 1, "Mine"), (In(game, mine), Drawn(game), Offer(game)));
        Bounce(game, it);
        Settle(game);
        Assert.Equal(1, Drawn(game));
    }

    [Fact]
    public void Dour_Port_Mage_leaving_with_others_draws_one_card()
    {
        var game = Start();
        Put(game, "Dour Port-Mage");
        Mine(game);
        Mine(game);
        Cast(game, "Evacuation");
        Assert.Equal((1, 4), (Drawn(game), Hand(game)));
    }

    [Fact]
    public void Dreamtail_Heron_draws_each_time_it_mutates()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Mine(game, type: "Human", name: "Man");
        Foe(game);
        Way(game, "Dreamtail Heron", "{3}{U}", "with mutate");
        Assert.Equal((1, mine), (Drawn(game), Of(game).Asked.OfType<ChooseTargets>().First().Candidates.Single().Object));
        var merged = game.State.Battlefield.Single(x => x.Controller == P0 && x.Card.Name != "Man").Id;
        Assert.Equal("3/4 Flying", Is(game, merged));
        var plain = Play(game, "Dreamtail Heron", "{4}{U}");
        Assert.Equal(("3/4 Flying", 1), (Is(game, plain), Drawn(game)));
    }

    [Theory]
    [InlineData(true, 1, "Battlefield,Graveyard")]
    [InlineData(false, 0, "Graveyard,Battlefield")]
    public void The_Gitrog_Monster_wants_a_land_each_upkeep_and_draws_for_it(bool yes, int drawn, string zones)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "The Gitrog Monster", "{3}{B}{G}");
        Assert.Equal("6/6 Deathtouch", Is(game, it));
        var land = Put(game, "Forest");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Battlefield,Battlefield", Zones(game, it, land));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((drawn, zones), (Drawn(game), Zones(game, it, land)));
    }

    [Fact]
    public void The_Gitrog_Monster_draws_once_for_lands_milled_together_and_lets_two_be_played()
    {
        var game = Start(new Do("P0"));
        Put(game, "The Gitrog Monster");
        Cast(game, "Tome Scour");
        Assert.Equal((1, 6), (Drawn(game), Buried(game)));
        game.Discard(P0, Held(game, "Forest"));
        Settle(game);
        Assert.Equal(2, Drawn(game));
        Dies(game, Put(game, "Forest", P1));
        Dies(game, Mine(game));
        Assert.Equal(2, Drawn(game));
        PlayLand(game, "Forest");
        PlayLand(game, "Forest");
        Assert.False(CanCast(game, Held(game, "Forest")));
    }

    [Fact]
    public void Four_Knocks_draws_in_three_main_phases_and_vanishes()
    {
        var game = Start();
        var it = Play(game, "Four Knocks", "{2}{W}");
        Assert.Equal(4, Counters(game, it, "time"));
        foreach (var (time, drawn) in new[] { (3, 1), (2, 2), (1, 3) })
        {
            Turn(game, P1, Step.Upkeep, Step.Main1);
            Turn(game, P0, Step.Upkeep, Step.Main1, Step.Main2);
            Assert.Equal((time, drawn), (Counters(game, it, "time"), Drawn(game)));
        }
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal((Zone.Graveyard, 3), (In(game, it), Drawn(game)));
    }

    [Fact]
    public void Everett_K_Ross_draws_when_two_attack_you()
    {
        var game = Start();
        var it = Play(game, "Everett K. Ross, Hapless Attaché", "{2}{W}");
        ObjectId[] foes = [Foe(game), Foe(game), Foe(game)];
        var jace = Put(game, "Jace Beleren");
        Assert.Equal("1/3", Is(game, it));
        void Raid(params TargetRef[] at)
        {
            Turn(game, P1);
            game.Emit(new StepBegan(Step.DeclareAttackers, P1));
            game.Emit(new AttackersDeclared(P1, [.. foes.Take(at.Length)], foes.Take(at.Length).Select((x, i) => (x, i)).ToImmutableDictionary(x => x.x, x => at[x.i])));
            Settle(game);
        }
        Raid(TargetRef.Of(P0));
        Raid(TargetRef.Of(P0), TargetRef.Of(jace));
        Assert.Equal(0, Drawn(game));
        Raid(TargetRef.Of(P0), TargetRef.Of(P0), TargetRef.Of(P0));
        Assert.Equal(1, Drawn(game));
        Turn(game, P0);
        Declare(game, it, Mine(game));
        Assert.Equal(1, Drawn(game));
    }

    [Theory]
    [InlineData("Flying", "Flying", 1)]
    [InlineData("Flying", "", 1)]
    [InlineData("", "", 0)]
    public void Tide_Skimmer_draws_as_two_flyers_attack(string first, string second, int drawn)
    {
        var game = Start();
        var it = Play(game, "Tide Skimmer", "{3}{U}");
        Assert.Equal("2/3 Flying", Is(game, it));
        Declare(game, it, Mine(game, keywords: first), Mine(game, keywords: second));
        Assert.Equal(drawn, Drawn(game));
    }

    [Theory]
    [InlineData("+1/+1", 1)]
    [InlineData("charge", 1)]
    [InlineData("", 0)]
    public void Metropolis_Angel_draws_once_as_creatures_with_counters_attack(string kind, int drawn)
    {
        var game = Start();
        var it = Play(game, "Metropolis Angel", "{2}{W}{U}");
        Assert.Equal("3/1 Flying", Is(game, it));
        var (a, b, home) = (Mine(game), Mine(game), Mine(game));
        Count(game, home, "+1/+1", 1);
        if (kind != "") foreach (var id in new[] { a, b }) Count(game, id, kind, 2);
        Declare(game, a, b, it);
        Assert.Equal(drawn, Drawn(game));
    }

    [Fact]
    public void Bard_strengthens_the_others_and_draws_whenever_you_attack()
    {
        var game = Start();
        var it = Play(game, "Bard, Heir of Girion", "{2}{W}{U}");
        var (a, b, foe) = (Mine(game), Mine(game), Foe(game));
        Assert.Equal("4/4 Reach,Vigilance; 3/3; 2/2", Is(game, it, a, foe));
        Declare(game, a, b);
        Assert.Equal(1, Drawn(game));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal(1, Drawn(game));
    }

    [Fact]
    public void Faerie_Mastermind_draws_with_an_opponents_second_card_and_lets_each_draw()
    {
        var game = Start();
        Draws(game, 1, P1);
        var it = Play(game, "Faerie Mastermind", "{1}{U}");
        Assert.Equal("2/1 Flash,Flying", Is(game, it));
        Draws(game, 1, P1);
        Assert.Equal(1, Drawn(game));
        Draws(game, 1, P1);
        Draws(game, 2);
        Assert.Equal(3, Drawn(game));
        Turn(game, P1);
        Draws(game, 1, P1);
        Pay(game, it, "{3}{U}");
        Assert.Equal((5, 5), (Drawn(game), Drawn(game, P1)));
    }

    [Fact]
    public void King_TChalla_draws_with_any_players_second_card_and_turns_into_the_Panther()
    {
        var game = Start();
        var it = Play(game, "King T'Challa // Black Panther, Hope Enduring", "{1}{W}{U}");
        Assert.Equal("3/2 Flash", Is(game, it));
        Draws(game, 1);
        Assert.Equal(1, Drawn(game));
        Draws(game, 1);
        Assert.Equal(3, Drawn(game));
        Draws(game, 1, P1);
        Assert.Equal(3, Drawn(game));
        Draws(game, 2, P1);
        Assert.Equal(4, Drawn(game));
        OnlyAsASorcery(game, it, "{4}{W}{U}");
        Pay(game, it, "{4}{W}{U}");
        Assert.Equal("3/3 White Blue Creature Hero Human Warrior", Looks(game, it));
        Draws(game, 2);
        Assert.Equal(6, Drawn(game));
    }

    [Fact]
    public void Black_Panther_is_cast_from_the_back_shrugs_off_damage_and_draws_with_each_blow()
    {
        var game = Start();
        var it = Back(game, "King T'Challa // Black Panther, Hope Enduring", "{4}{W}{U}");
        Assert.Equal("3/3 DoubleStrike,Flash", Is(game, it));
        Hit(game, Foe(game), it, 9);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Damage(game, it)));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(0, Drawn(game));
        Fight(game, [it]);
        Assert.Equal((2, 13), (Drawn(game), Life(game, P1)));
    }

    [Fact]
    public void Bloombrute_draws_for_the_first_life_gained_each_turn_and_lends_trample_and_lifelink()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Bloombrute", "{2}{G}{W}");
        Gain(game, 3, P1);
        Gain(game, -3);
        Assert.Equal(0, Drawn(game));
        Gain(game, 1);
        Gain(game, 1);
        Assert.Equal(1, Drawn(game));
        Turn(game, P1);
        Gain(game, 1);
        Assert.Equal(2, Drawn(game));
        Turn(game, P0);
        var mine = Mine(game);
        Pay(game, it, "{4}{G}{W}");
        Assert.Equal("2/2 Lifelink,Trample", Is(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Theory]
    [InlineData("Opt", false, 2)]
    [InlineData("Curate", false, 2)]
    [InlineData("Think Twice", false, 1)]
    [InlineData("Opt", true, 0)]
    public void Matoya_draws_after_you_scry_or_surveil(string spell, bool theirs, int drawn)
    {
        var game = Start();
        Play(game, "Matoya, Archon Elder", "{2}{U}");
        Cast(game, spell, theirs ? P1 : P0);
        Assert.Equal(drawn, Drawn(game));
    }

    [Theory]
    [InlineData("", "Instant", 0, true, 1)]
    [InlineData("{1}", "Instant", 0, true, 0)]
    [InlineData("{1}", "Instant", 1, true, 1)]
    [InlineData("", "Creature", 1, true, 0)]
    [InlineData("", "Instant", 0, false, 0)]
    public void Pollywog_Prodigy_draws_for_an_opponents_cheap_noncreature_spell(string cost, string type, int counters, bool theirs, int drawn)
    {
        var game = Start();
        var it = Play(game, "Pollywog Prodigy", "{1}{U}");
        Count(game, it, "+1/+1", counters);
        if (theirs) Turn(game, P1);
        Spell(game, cost, type, theirs ? P1 : P0);
        Assert.Equal(drawn, Drawn(game));
    }

    [Fact]
    public void Pollywog_Prodigy_evolves_beside_a_greater_creature()
    {
        var game = Start();
        var it = Play(game, "Pollywog Prodigy", "{1}{U}");
        Come(game, Body("Same", 1, 3));
        Come(game, Body("Theirs", 5, 5), P1);
        Assert.Equal("1/3", PT(game, it));
        Come(game, Body("Stronger", 2, 1));
        Assert.Equal("2/4", PT(game, it));
    }

    [Fact]
    public void Niv_Mizzet_burns_for_each_card_drawn_and_draws_for_every_instant_or_sorcery()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Niv-Mizzet, Parun", "{U}{U}{U}{R}{R}{R}", settle: false);
        Cast(game, "Counterspell", P1);
        Settle(game);
        Assert.Equal((Zone.Battlefield, "5/5 Flying"), (In(game, it), Is(game, it)));
        game.Draw(P0, 2);
        Settle(game);
        Assert.Equal((2, 18), (Drawn(game), Life(game, P1)));
        Draws(game, 1, P1);
        Spell(game, "{1}", "Creature");
        Assert.Equal((2, 18), (Drawn(game), Life(game, P1)));
        var spell = Spell(game, "{1}", "Sorcery", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        ResolveTop(game);
        Assert.Equal((3, 17, Zone.Stack), (Drawn(game), Life(game, P1), In(game, spell)));
        Settle(game);
        Spell(game, "{1}", "Instant", P1);
        Assert.Equal((4, 16), (Drawn(game), Life(game, P1)));
    }

    [Fact]
    public void Song_of_Creation_draws_two_for_each_spell_lets_two_lands_be_played_and_empties_the_hand()
    {
        var game = Start();
        Play(game, "Song of Creation", "{1}{G}{U}{R}");
        Assert.Equal(0, Drawn(game));
        Spell(game, "{1}", "Creature");
        Assert.Equal(2, Drawn(game));
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Junk(game, P1);
        Go(game, Step.End);
        Assert.Equal((2, 2), (Drawn(game), Hand(game)));
        Turn(game, P0);
        PlayLand(game, "Forest");
        PlayLand(game, "Forest");
        Assert.False(CanCast(game, Held(game, "Forest")));
        Go(game, Step.End);
        Assert.Equal((0, 1), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Valeria_Richards_cheapens_noncreature_spells_and_draws_for_the_first_of_each_turn()
    {
        var game = Start();
        Spell(game, "{1}");
        Play(game, "Valeria Richards, Precocious", "{3}{U}");
        As(game, Trick("{2}"), "{1}");
        Assert.Equal(0, Drawn(game));
        Turn(game, P0);
        Assert.False(For(game, Held(game, Body("Beast", cost: "{2}")), "{1}"));
        Spell(game, "{1}", "Creature");
        Assert.Equal(0, Drawn(game));
        As(game, Trick("{1}{R}"), "{R}");
        As(game, Trick("{1}{R}"), "{R}");
        Assert.Equal(1, Drawn(game));
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal(1, Drawn(game));
    }

    [Theory]
    [InlineData("Creature", false, 0)]
    [InlineData("Artifact", false, 1)]
    [InlineData("Sorcery", false, 1)]
    [InlineData("Instant", true, 0)]
    public void Whirlwind_of_Thought_draws_for_each_noncreature_spell_of_yours(string type, bool theirs, int each)
    {
        var game = Start();
        Play(game, "Whirlwind of Thought", "{1}{U}{R}{W}");
        Spell(game, "{1}", type, theirs ? P1 : P0);
        Spell(game, "{1}", type, theirs ? P1 : P0);
        Assert.Equal(2 * each, Drawn(game));
    }

    [Fact]
    public void Grakk_the_Pacifist_stays_out_of_combat_and_draws_once_a_turn_for_auras_on_enemies()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Grakk the Pacifist", "{1}{W}");
        var foe = Foe(game);
        Assert.Equal(("4/3", ""), (PT(game, it), Declare(game, it)));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (it, foe)));
        Turn(game, P0);
        Cast(game, "Giant Growth");
        Assert.Equal(0, Drawn(game));
        var aura = Cast(game, "Pacifism", settle: false);
        Before(game, () => Assert.Equal(Zone.Stack, In(game, aura)));
        Assert.Equal(1, Drawn(game));
        Cast(game, "Pacifism");
        Assert.Equal(1, Drawn(game));
    }

    [Fact]
    public void Grakk_the_Pacifist_draws_nothing_for_an_aura_on_your_own()
    {
        var game = Start(new Do("Mine"));
        Put(game, "Grakk the Pacifist");
        Mine(game);
        Cast(game, "Holy Strength");
        Assert.Equal(0, Drawn(game));
    }

    [Theory]
    [InlineData("counter", 1)]
    [InlineData("your aura", 1)]
    [InlineData("equipment", 1)]
    [InlineData("their aura", 0)]
    [InlineData("nothing", 0)]
    [InlineData("foe", 0)]
    public void Pearl_Ear_draws_for_an_aura_cast_on_a_modified_permanent_of_yours(string how, int drawn)
    {
        var game = Start(new Do("Aim"));
        Play(game, "Pearl-Ear, Imperial Advisor", "{1}{W}{W}");
        var it = how == "foe" ? Foe(game, name: "Aim") : Mine(game, name: "Aim");
        if (how is "counter" or "foe") Count(game, it, "stun", 1);
        if (how.Contains("aura")) Wear(game, "Holy Strength", it, how == "your aura" ? P0 : P1);
        if (how == "equipment") Wear(game, "Leonin Scimitar", it);
        Cast(game, "Holy Strength");
        Assert.Equal(drawn, Drawn(game));
    }

    [Fact]
    public void Pearl_Ear_has_lifelink_and_makes_enchantments_cheaper_by_your_auras()
    {
        var game = Start();
        var it = Play(game, "Pearl-Ear, Imperial Advisor", "{1}{W}{W}");
        Assert.Equal("3/4 Lifelink", Is(game, it));
        Wear(game, "Holy Strength", it);
        Wear(game, "Pacifism", Foe(game));
        Wear(game, "Holy Strength", it, P1);
        var (charm, stone) = (Held(game, Trick("{3}{W}", "Enchantment")), Held(game, Trick("{3}{W}", "Artifact")));
        Assert.Equal((true, false, false), (For(game, charm, "{1}{W}"), For(game, charm, "{W}"), For(game, stone, "{1}{W}")));
    }

    [Fact]
    public void Secrets_of_the_Dead_draws_as_you_cast_from_your_graveyard()
    {
        var game = Start();
        Play(game, "Secrets of the Dead", "{2}{U}");
        Cast(game, "Think Twice");
        Assert.Equal(1, Drawn(game));
        As(game, Grave(game, "Think Twice"), "{2}{U}", "with flashback");
        Assert.Equal(3, Drawn(game));
        Turn(game, P1);
        As(game, Grave(game, "Think Twice", P1), "{2}{U}", "with flashback", P1);
        Assert.Equal(3, Drawn(game));
    }

    [Theory]
    [InlineData("{3}{R}", 1)]
    [InlineData("{2}{R}", 0)]
    public void Tanufel_Rimespeaker_draws_for_spells_of_mana_value_four(string mana, int drawn)
    {
        var game = Start(new Do("P1"));
        Play(game, "Tanufel Rimespeaker", "{3}{U}");
        As(game, "Blaze", mana);
        Assert.Equal(drawn, Drawn(game));
        Spell(game, mana, "Creature");
        Assert.Equal(2 * drawn, Drawn(game));
        Turn(game, P1);
        Spell(game, "{6}", by: P1);
        Assert.Equal(2 * drawn, Drawn(game));
    }

    [Fact]
    public void Season_of_Growth_scries_for_each_creature_and_draws_for_a_spell_aimed_at_yours()
    {
        var game = Start(new Do("Mine|Two"));
        Play(game, "Season of Growth", "{1}{G}");
        Foe(game);
        Settle(game);
        Assert.Equal("", Scried(game));
        Mine(game);
        Mine(game, name: "Two");
        Settle(game);
        Assert.Equal("1,1", Scried(game));
        Cast(game, "Symbiosis");
        Assert.Equal(1, Drawn(game));
        Cast(game, "Giant Growth", P1);
        Assert.Equal(1, Drawn(game));
    }

    [Fact]
    public void Season_of_Growth_draws_nothing_for_a_spell_aimed_at_a_foe()
    {
        var game = Start(new Do("Foe"));
        Put(game, "Season of Growth");
        Foe(game);
        Cast(game, "Giant Growth");
        Assert.Equal(0, Drawn(game));
    }

    [Theory]
    [InlineData("Gnarlback Rhino", false, 1)]
    [InlineData("Mine", false, 0)]
    [InlineData("Gnarlback Rhino", true, 0)]
    public void Gnarlback_Rhino_draws_as_you_aim_a_spell_at_it(string aim, bool theirs, int drawn)
    {
        var game = Start(new Do(aim), new Do(aim));
        var it = Play(game, "Gnarlback Rhino", "{2}{G}{G}");
        Mine(game);
        Assert.Equal("4/4 Trample", Is(game, it));
        Cast(game, "Giant Growth", theirs ? P1 : P0);
        Assert.Equal(drawn, Drawn(game));
    }

    [Fact]
    public void Super_Intelligence_lets_the_creatures_controller_draw_in_their_upkeep()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Super Intelligence", "{U}");
        Assert.Equal(foe, game.State.Object(it).AttachedTo);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((0, 0), (Drawn(game), Drawn(game, P1)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((0, 1), (Drawn(game), Drawn(game, P1)));
    }

    [Fact]
    public void Horn_of_Greed_gives_a_card_to_whoever_plays_a_land()
    {
        var game = Start();
        Play(game, "Horn of Greed", "{3}");
        Put(game, "Forest");
        Settle(game);
        Assert.Equal(0, Drawn(game));
        PlayLand(game, "Forest");
        Assert.Equal((1, 0), (Drawn(game), Drawn(game, P1)));
        Turn(game, P1);
        var land = Held(game, "Plains", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<PlayLand>().First(x => x.Card == land), P1);
        Settle(game);
        Assert.Equal((1, 1), (Drawn(game), Drawn(game, P1)));
    }

    [Fact]
    public void Forced_Fruition_drowns_an_opponent_who_casts()
    {
        var game = Start();
        Play(game, "Forced Fruition", "{4}{U}{U}");
        Spell(game, "{1}");
        Assert.Equal((0, 0), (Drawn(game), Drawn(game, P1)));
        Spell(game, "{1}", by: P1);
        Assert.Equal((0, 7), (Drawn(game), Drawn(game, P1)));
    }

    [Fact]
    public void Farsight_Adept_gives_a_card_to_you_and_to_an_opponent()
    {
        var game = Start();
        Play(game, "Farsight Adept", "{2}{W}");
        Assert.Equal((1, 1, "P1"), (Drawn(game), Drawn(game, P1), Offer(game)));
    }

    [Fact]
    public void Flumph_gives_both_players_a_card_each_time_it_is_hurt()
    {
        var game = Start();
        var it = Play(game, "Flumph", "{1}{W}");
        Assert.Equal(("0/4 Defender,Flying", ""), (Is(game, it), Declare(game, it)));
        var foe = Foe(game);
        Hit(game, foe, it, 2);
        Assert.Equal((1, 1), (Drawn(game), Drawn(game, P1)));
        Hit(game, foe, it, 2);
        Assert.Equal((2, 2, Zone.Graveyard), (Drawn(game), Drawn(game, P1), In(game, it)));
    }

    [Fact]
    public void Black_Widow_gives_both_players_two_cards_when_she_hits_an_opponent()
    {
        var game = Start();
        var it = Play(game, "Black Widow, Intel Expert", "{2}{W}");
        Assert.Equal("3/3 FirstStrike", Is(game, it));
        Hit(game, it, P1, 1, combat: false);
        Hit(game, it, Foe(game), 1);
        Assert.Equal((0, 0), (Drawn(game), Drawn(game, P1)));
        Fight(game, [it]);
        Assert.Equal((2, 2, 16), (Drawn(game), Drawn(game, P1), Life(game, P1)));
    }

    [Theory]
    [InlineData("Bear", "{4}")]
    [InlineData("Wizard", "{1}")]
    [InlineData("Shaman", "{1}")]
    [InlineData("Warlock", "{1}")]
    public void Robe_of_the_Archmagi_draws_as_many_cards_as_damage_was_dealt(string type, string equip)
    {
        var game = Start();
        var it = Play(game, "Robe of the Archmagi", "{2}{U}");
        var mine = Mine(game, 3, 3, type: type);
        Pay(game, it, equip);
        Assert.Equal(mine, game.State.Object(it).AttachedTo);
        Hit(game, mine, P1, 2, combat: false);
        Assert.Equal(0, Drawn(game));
        Fight(game, [mine]);
        Assert.Equal((3, 0, 15), (Drawn(game), Drawn(game, P1), Life(game, P1)));
    }

    [Fact]
    public void Body_of_Knowledge_is_as_big_as_the_hand_which_grows_with_each_wound()
    {
        var game = Start();
        for (var i = 0; i < 5; i++) Junk(game);
        var it = Play(game, "Body of Knowledge", "{3}{U}{U}");
        Junk(game, P1);
        Assert.Equal("5/5", PT(game, it));
        Hit(game, Foe(game), it, 4);
        Assert.Equal((4, "9/9", 0), (Drawn(game), PT(game, it), Drawn(game, P1)));
        Turn(game, P1);
        Assert.Equal(9, Hand(game));
        Hit(game, Foe(game), it, 10);
        Assert.Equal((Zone.Graveyard, 14), (In(game, it), Drawn(game)));
    }

    [Fact]
    public void Torgal_strengthens_the_first_Human_of_each_turn_by_your_hounds()
    {
        var game = Start();
        As(game, Body("Early", 1, 1, "Human"), "{1}{G}");
        var it = Play(game, "Torgal, A Fine Hound", "{1}{G}");
        Assert.Equal("WUBRG", string.Concat("WUBRG".Where(x => TapsFor(game, it).Contains(x))));
        Assert.Equal("1/1", PT(game, As(game, Body("Man", 1, 1, "Human"), "{1}{G}")));
        Turn(game, P0);
        Mine(game, type: "Dog");
        Mine(game, type: "Dog Wolf");
        Foe(game, type: "Wolf");
        Assert.Equal("1/1", PT(game, As(game, Body("Bear", 1, 1), "{1}{G}")));
        Assert.Equal("4/4", PT(game, As(game, Body("Man", 1, 1, "Human"), "{1}{G}")));
        Assert.Equal("1/1", PT(game, As(game, Body("Man", 1, 1, "Human"), "{1}{G}")));
    }

    [Theory]
    [InlineData("", "P1,P0")]
    [InlineData("Plains", "P0,-")]
    [InlineData("Island", "-,P1")]
    public void Vedalken_Plotter_swaps_two_lands_or_none(string gone, string holders)
    {
        var game = Start();
        ObjectId[] lands = [Put(game, "Island"), Put(game, "Plains", P1)];
        Tire(game, lands);
        Play(game, "Vedalken Plotter", "{2}{U}", settle: false);
        ResolveTop(game);
        Before(game, () => { if (gone != "") Bounce(game, lands[gone == "Plains" ? 1 : 0]); });
        Assert.Equal(holders, string.Join(",", lands.Select(x => In(game, x) == Zone.Battlefield ? $"P{game.State.Object(x).Controller.Value}" : "-")));
    }

    static bool Known(Game game, ObjectId id, PlayerId? to = null) => game.State.Object(id).IsKnownTo(to ?? P0);

    /// <summary>The names of all cards in exile, whoever owns them.</summary>
    static string Exiles(Game game) => string.Join(",", new[] { P0, P1 }.SelectMany(x => game.State.Player(x).ZoneList(Zone.Exile)).Select(x => game.State.Object(x).Card.Name).Order());

    /// <summary>What is on the battlefield under this player's control, by name.</summary>
    static string Field(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    /// <summary>Taps a land by hand for the mana wanted and says what is in the pool then, "GGR".</summary>
    static string Tapping(Game game, ObjectId land, PlayerId? by = null, Color? color = null)
    {
        var who = by ?? P0;
        game.TapsForManaByHand = [who];
        game.Emit(new Untapped(land));
        Pool(game, "", who);
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<TapForMana>().First(x => x.Source == land && (color is null || x.Color == color)), who);
        Settle(game);
        game.TapsForManaByHand = [];
        var pool = game.State.Player(who).Pool;
        return string.Concat(pool.Colored.SelectMany(x => Enumerable.Repeat(ManaCost.Symbol(x.Key), x.Value)).Concat(Enumerable.Repeat("C", pool.Colorless)).Order());
    }

    static CardDefinition Cart => Golem("Cart", 3, 3) with { Subtypes = ["Vehicle"] };

    [Fact]
    public void Moonring_Mirror_mirrors_each_draw_and_trades_hands()
    {
        var game = Start();
        var it = Play(game, "Moonring Mirror", "{5}");
        Junk(game, name: "Old");
        Junk(game, P1);
        var cards = Deck(game, "Ox:3 Elk:3 Emu:3 Ape:3");
        Draws(game, 1);
        Draws(game, 1, P1);
        Assert.Equal(("Old,Ox", "Elk", true), (HandOf(game), Exiles(game), game.State.Object(cards[1]).FaceDown));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Old,Ox", HandOf(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("Elk", "Old,Ox", true), (HandOf(game), Exiles(game), game.State.Object(cards[0]).FaceDown));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("Old,Ox", "Elk"), (HandOf(game), Exiles(game)));
    }

    [Theory]
    [InlineData(true, "Elk", "")]
    [InlineData(false, "", "Elk")]
    public void Moonring_Mirror_may_trade_an_empty_hand(bool yes, string hand, string exile)
    {
        var game = Start(new Do(yes: yes));
        Put(game, "Moonring Mirror");
        Deck(game, "Ox:3 Elk:3");
        Draws(game, 1);
        game.Discard(P0, game.P0().Hand[0]);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((hand, exile), (HandOf(game), Exiles(game)));
    }

    [Fact]
    public void Connecting_the_Dots_hides_a_card_for_each_attacker_and_gives_them_all()
    {
        var game = Start();
        var it = Play(game, "Connecting the Dots", "{1}{R}");
        var cards = Deck(game, "Ox:3 Elk:3 Emu:3");
        var foe = Foe(game);
        Declare(game, Mine(game), Mine(game));
        Assert.Equal(("Elk,Ox", true, false), (Exiles(game), game.State.Object(cards[0]).FaceDown, Known(game, cards[0])));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("Elk,Ox", Exiles(game));
        Turn(game, P0);
        Junk(game);
        Pay(game, it, "{1}{R}");
        Assert.Equal(("Elk,Ox", "", "Connecting the Dots,Junk"), (HandOf(game), Exiles(game), GraveOf(game)));
    }

    [Fact]
    public void Connecting_the_Dots_can_be_cashed_in_with_an_empty_hand()
    {
        var game = Start();
        var it = Put(game, "Connecting the Dots");
        Deck(game, "Ox:3");
        Declare(game, Mine(game));
        Pay(game, it, "{1}{R}");
        Assert.Equal("Ox", HandOf(game));
    }

    [Fact]
    public void Petradon_swallows_two_lands_until_it_leaves_and_breathes_fire()
    {
        var game = Start(new Do("Plains|Swamp"));
        var (lent, swamp, forest) = (Put(game, "Plains", P1), Put(game, "Swamp"), Put(game, "Forest"));
        Tire(game, lent, swamp, forest);
        Taken(game, lent, P0);
        Foe(game);
        var it = Play(game, "Petradon", "{6}{R}{R}");
        Assert.Equal(("Plains,Swamp", "Forest,Plains,Swamp"), (Exiles(game), Offer(game)));
        Pay(game, it, "{R}");
        Pay(game, it, "{R}");
        Assert.Equal("7/6", PT(game, it));
        Turn(game, P1);
        Assert.Equal("5/6", PT(game, it));
        Dies(game, it);
        Assert.Equal(("", "Forest,Swamp", "Foe,Plains"), (Exiles(game), Field(game), Field(game, P1)));
    }

    [Theory]
    [InlineData("Petradon", "{6}{R}{R}", "Moor,Moor")]
    [InlineData("Slithery Stalker", "{1}{B}{B}", "Foe")]
    [InlineData("Worldgorger Dragon", "{3}{R}{R}{R}", "Mine,Moor")]
    [InlineData("Wormfang Newt", "{1}{U}", "Moor")]
    [InlineData("Faceless Butcher", "{2}{B}{B}", "Foe")]
    [InlineData("Faceless Devourer", "{2}{B}", "Foe")]
    [InlineData("Wormfang Behemoth", "{3}{U}{U}", "Junk")]
    public void What_left_before_it_exiled_gives_nothing_back(string card, string mana, string exiled)
    {
        var game = Start(new Do("Foe|Moor"));
        Foe(game, keywords: "Shadow");
        Mine(game);
        Put(game, Thing("Moor", "", "Land"), P0);
        Put(game, Thing("Moor", "", "Land"), P1);
        Junk(game);
        var it = Play(game, card, mana, settle: false);
        ResolveTop(game);
        Before(game, () => game.MoveToZone(it, Zone.Graveyard));
        Assert.Equal((Zone.Graveyard, exiled), (In(game, it), Exiles(game)));
    }

    [Theory]
    [InlineData("Buried in the Garden", "{2}{G}{W}")]
    [InlineData("Crack in Time", "{3}{W}")]
    [InlineData("Portable Hole", "{W}")]
    [InlineData("Earth Kingdom Jailer", "{2}{W}")]
    [InlineData("Consulate Crackdown", "{3}{W}{W}")]
    [InlineData("All-Fates Stalker", "{3}{W}")]
    [InlineData("Temporary Lockdown", "{1}{W}{W}")]
    [InlineData("Aligned Hedron Network", "{4}")]
    [InlineData("Banishment", "{3}{W}")]
    [InlineData("Lumbering Battlement", "{4}{W}")]
    [InlineData("Idol of Endurance", "{2}{W}")]
    public void What_left_before_it_would_exile_until_then_exiles_nothing(string card, string mana)
    {
        var game = Start(new Do("Foe|Mine|Moor"));
        Put(game, Golem("Foe", 5, 5, card == "Earth Kingdom Jailer" ? "{3}" : "{2}"), P1);
        Mine(game);
        Put(game, Thing("Moor", "", "Land"), P0);
        Grave(game, Bear);
        var it = Play(game, card, mana, settle: false);
        ResolveTop(game);
        Before(game, () => game.MoveToZone(it, Zone.Graveyard));
        Assert.Equal((Zone.Graveyard, "", "Mine,Moor", "Foe"), (In(game, it), Exiles(game), Field(game), Field(game, P1)));
    }

    [Theory]
    [InlineData("Theirs|Charm", false, "Charm,Theirs")]
    [InlineData("nothing", true, "")]
    public void Angel_of_the_Ruins_exiles_up_to_two_artifacts_or_enchantments(string wants, bool few, string exiled)
    {
        var game = Start(new Do(wants, few: few));
        Charm(game);
        Stone(game, P1, "Theirs");
        Stone(game, P1, "Third");
        Foe(game);
        var it = Play(game, "Angel of the Ruins", "{5}{W}{W}");
        Assert.Equal(("5/7 Flying", exiled, "Angel of the Ruins,Charm,Theirs,Third"), (Is(game, it), Exiles(game), string.Join(",", Offer(game)?.Split(',') ?? [])));
    }

    [Fact]
    public void Angel_of_the_Ruins_is_cycled_for_a_Plains()
    {
        var game = Start();
        Top(game, "Plains");
        Top(game, "Forest");
        var it = Held(game, "Angel of the Ruins");
        Pay(game, it, "{2}", "cycling");
        Assert.Equal((Zone.Graveyard, "Plains", 0), (In(game, it), HandOf(game), Drawn(game)));
    }

    [Fact]
    public void Resounding_Silence_exiles_an_attacker()
    {
        var game = Start();
        var (foe, home) = (Foe(game), Foe(game, name: "Home"));
        Turn(game, P1);
        Declare(game, foe);
        var it = Play(game, "Resounding Silence", "{3}{W}");
        Assert.Equal((Zone.Exile, Zone.Battlefield, Zone.Graveyard, "Foe"), (In(game, foe), In(game, home), In(game, it), Offer(game)));
    }

    [Theory]
    [InlineData(3, "Foe,Foe")]
    [InlineData(1, "Foe")]
    [InlineData(0, "")]
    public void Resounding_Silence_cycled_exiles_up_to_two_attackers_and_draws(int attackers, string exiled)
    {
        var game = Start();
        ObjectId[] foes = [.. Enumerable.Range(0, attackers).Select(_ => Foe(game))];
        Foe(game, name: "Home");
        Turn(game, P1);
        if (attackers > 0) Declare(game, foes);
        var it = Held(game, "Resounding Silence");
        Pay(game, it, "{5}{G}{W}{U}", "cycling", settle: false);
        game.CheckStateAndTriggers();
        if (attackers > 0) ResolveTop(game);
        Assert.Equal((exiled, 0), (Exiles(game), Drawn(game)));
        Settle(game);
        Assert.Equal((Zone.Graveyard, exiled, 1), (In(game, it), Exiles(game), Drawn(game)));
    }

    [Fact]
    public void Circu_exiles_for_blue_and_for_black_and_forbids_those_names_to_opponents()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Circu, Dimir Lobotomist", "{2}{U}{B}");
        Deck(game, "Ox:1 Elk:1 Emu:1 Ape:1", P1);
        Spell(game, "{U}");
        Assert.Equal("Ox", Exiles(game));
        Spell(game, "{B}");
        Assert.Equal("Elk,Ox", Exiles(game));
        Spell(game, "{R}");
        Assert.Equal("Elk,Ox", Exiles(game));
        Spell(game, "{U}{B}");
        Assert.Equal("Ape,Elk,Emu,Ox", Exiles(game));
        Turn(game, P1);
        Spell(game, "{U}", by: P1);
        Assert.Equal("Ape,Elk,Emu,Ox", Exiles(game));
        var (ox, gnu) = (Held(game, Creature("Ox", cost: "{1}"), P1), Held(game, Creature("Gnu", cost: "{1}"), P1));
        Assert.Equal((false, true), (For(game, ox, "{1}", by: P1), For(game, gnu, "{1}", by: P1)));
        Turn(game, P0);
        Assert.True(For(game, Held(game, Creature("Ox", cost: "{1}")), "{1}"));
        Dies(game, it);
        Turn(game, P1);
        Assert.True(For(game, ox, "{1}", by: P1));
    }

    [Fact]
    public void Steward_of_the_Harvest_lends_the_abilities_of_lands_in_exile_to_your_creatures()
    {
        var game = Start(new Do("Ghost Quarter|Island|Forest|Target"));
        foreach (var land in new[] { "Ghost Quarter", "Island", "Forest", "Swamp" }) Grave(game, land);
        Grave(game, Bear);
        Grave(game, "Mountain", P1);
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Steward of the Harvest", "{3}{G}");
        Assert.Equal(("Forest,Ghost Quarter,Island", "Forest,Ghost Quarter,Island,Swamp"), (Exiles(game), Offer(game)));
        Assert.Equal(("CGU", "CGU", ""), (Mix(game, mine), Mix(game, it), Mix(game, foe)));
        var target = Put(game, Thing("Target", "", "Land"), P1);
        Pay(game, mine, "{T}", "destroy");
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, Zone.Battlefield), (In(game, mine), In(game, target), In(game, it)));
        mine = Mine(game);
        Dies(game, it);
        Assert.Equal("", Mix(game, mine));
    }

    /// <summary>The symbols of mana a permanent can be tapped for, each once.</summary>
    static string Mix(Game game, ObjectId id) => string.Concat(TapsFor(game, id).Distinct().Order());

    [Fact]
    public void Protector_of_the_Wastes_exiles_one_of_each_player_as_it_enters_and_as_it_turns_monstrous()
    {
        var game = Start();
        ObjectId[] all = [Charm(game), Stone(game), Charm(game, P1), Stone(game, P1), Foe(game)];
        int Gone(PlayerId of) => all.Count(x => In(game, x) == Zone.Exile && game.State.Object(x).Owner == of);
        var it = Play(game, "Protector of the Wastes", "{4}{W}{W}");
        Assert.Equal(("5/5 Flying", 1, 1), (Is(game, it), Gone(P0), Gone(P1)));
        Pay(game, it, "{4}{W}");
        Assert.Equal(("8/8", 2, 2), (PT(game, it), Gone(P0), Gone(P1)));
        Stone(game, P1);
        Pay(game, it, "{4}{W}");
        Assert.Equal(("8/8", "Stone"), (PT(game, it), Field(game, P1).Replace("Foe,", "")));
    }

    [Fact]
    public void Protector_of_the_Wastes_takes_only_one_of_two_that_an_opponent_controls()
    {
        var game = Start();
        Stone(game, P1);
        Charm(game, P1);
        Play(game, "Protector of the Wastes", "{4}{W}{W}");
        Assert.Single(game.State.Battlefield, x => x.Controller == P1);
    }

    [Fact]
    public void Lord_Skitter_calls_rats_that_cannot_block_and_each_gnaws_at_an_opponents_graveyard()
    {
        var game = Start();
        var it = Play(game, "Lord Skitter, Sewer King", "{2}{B}");
        Grave(game, Bear);
        var (ox, elk) = (Grave(game, Creature("Ox"), P1), Grave(game, Creature("Elk"), P1));
        Come(game, Bear);
        Come(game, Body("Theirs", type: "Rat"), P1);
        Assert.Equal("", Exiles(game));
        Go(game, Step.BeginCombat);
        Assert.Equal(("1/1 Black Creature Rat", 1, "Elk,Ox"), (Made(game), Exiles(game).Split(',').Length, Offer(game)));
        Come(game, Body("Cousin", type: "Rat"));
        Assert.Equal("Elk,Ox", Exiles(game));
        Turn(game, P1, Step.BeginCombat);
        Assert.Single(Tokens(game));
        var foe = Foe(game);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (Tokens(game)[0].Id, foe)));
        Assert.Equal("Battlefield,Exile,Exile", Zones(game, it, ox, elk));
    }

    [Theory]
    [InlineData("Mine", false, "Mine")]
    [InlineData("Theirs", false, "Theirs")]
    [InlineData("nothing", true, "")]
    public void Afterthought_Sentry_flies_for_two_and_exiles_a_card_from_any_graveyard_as_it_attacks(string wants, bool few, string exiled)
    {
        var game = Start(new Do(wants, few: few));
        Grave(game, Creature("Mine"));
        Grave(game, Creature("Theirs"), P1);
        var it = Play(game, "Afterthought Sentry", "{2}");
        Assert.Equal("2/2", Is(game, it));
        Pay(game, it, "{2}");
        Assert.Equal("2/2 Flying", Is(game, it));
        Declare(game, it);
        Assert.Equal((exiled, "Mine,Theirs"), (Exiles(game), Offer(game)));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, it));
    }

    [Theory]
    [InlineData("Theirs", false, "Theirs")]
    [InlineData("nothing", true, "")]
    public void Ambush_Wolf_jumps_in_and_exiles_up_to_one_card_from_a_graveyard(string wants, bool few, string exiled)
    {
        var game = Start(new Do(wants, few: few));
        Grave(game, Trick(name: "Mine"));
        Grave(game, Creature("Theirs"), P1);
        Turn(game, P1, Step.Upkeep);
        var it = Play(game, "Ambush Wolf", "{2}{G}");
        Assert.Equal(("4/2 Flash", exiled, "Mine,Theirs"), (Is(game, it), Exiles(game), Offer(game)));
    }

    [Fact]
    public void Idol_of_Endurance_keeps_small_creatures_and_lets_one_be_cast_for_nothing()
    {
        var game = Start();
        var (ox, elk) = (Grave(game, Creature("Ox", cost: "{2}{G}")), Grave(game, Creature("Elk", cost: "{2}{G}")));
        Grave(game, Creature("Big", cost: "{3}{G}"));
        Grave(game, Trick(name: "Rune"));
        Grave(game, Creature("Theirs"), P1);
        var it = Play(game, "Idol of Endurance", "{2}{W}");
        Assert.Equal(("Elk,Ox", false), (Exiles(game), For(game, ox, "")));
        Pay(game, it, "{1}{W}{T}");
        Assert.Equal((true, true), (For(game, ox, ""), For(game, elk, "")));
        As(game, ox, "");
        Assert.Equal((Zone.Battlefield, false), (In(game, ox), For(game, elk, "")));
        Turn(game, P1);
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Pay(game, it, "{1}{W}{T}");
        Turn(game, P0);
        Assert.False(For(game, elk, ""));
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, ""), (In(game, elk), In(game, ox), Exiles(game)));
    }

    [Fact]
    public void Wormfang_Behemoth_swallows_your_hand_until_it_leaves()
    {
        var game = Start();
        Junk(game, name: "A");
        Junk(game, name: "B");
        Junk(game, P1);
        var it = Play(game, "Wormfang Behemoth", "{3}{U}{U}");
        Assert.Equal(("", "A,B", 1), (HandOf(game), Exiles(game), Hand(game, P1)));
        Junk(game, name: "C");
        Dies(game, it);
        Assert.Equal(("A,B,C", ""), (HandOf(game), Exiles(game)));
    }

    [Fact]
    public void Leveler_exiles_your_library_and_the_next_draw_loses()
    {
        var game = Start();
        var it = Play(game, "Leveler", "{5}");
        Assert.Equal(("10/10", 0, 40, 40, false), (PT(game, it), Library(game), Library(game, P1), game.P0().ZoneList(Zone.Exile).Count, game.Log.OfType<PlayerLost>().Any()));
        Draws(game, 1);
        Assert.Equal(P0, game.Log.OfType<PlayerLost>().Single().Player);
    }

    [Fact]
    public void Lumbering_Battlement_grows_by_the_creatures_it_shelters()
    {
        var game = Start(new Do("A|B"));
        ObjectId[] all = [Mine(game, name: "A"), Mine(game, name: "B"), Mine(game, name: "C")];
        Foe(game);
        Cast(game, "Raise the Alarm");
        var it = Play(game, "Lumbering Battlement", "{4}{W}");
        Assert.Equal(("8/9 Vigilance", "A,B", "A,B,C"), (Is(game, it), Exiles(game), Offer(game)));
        game.MoveToZone(all[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal("6/7", PT(game, it));
        Bounce(game, it);
        Settle(game);
        Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, all));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Buried_in_the_Garden_hides_a_permanent_and_lets_the_land_bear_more(bool own)
    {
        var game = Start(new Do("Moor|Foe", says: "Red"), new Do(says: "Red"));
        var land = Put(game, Cards.Basic("Forest") with { Name = "Moor" }, own ? P0 : P1);
        Tire(game, land);
        Mine(game);
        var foe = Foe(game);
        Stone(game, P1);
        var it = Play(game, "Buried in the Garden", "{2}{G}{W}");
        Assert.Equal(("Foe", "Foe,Stone", land), (Exiles(game), Offer(game), game.State.Object(it).AttachedTo));
        Assert.Equal("GR", Tapping(game, land, own ? P0 : P1));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, "G"), (In(game, foe), Tapping(game, land, own ? P0 : P1)));
    }

    [Fact]
    public void Crack_in_Time_takes_a_creature_at_once_and_in_each_first_main_phase_till_it_closes()
    {
        var game = Start(new Do("A|B|C|D"));
        Mine(game);
        Stone(game, P1);
        ObjectId[] foes = [Foe(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C"), Foe(game, name: "D")];
        var it = Play(game, "Crack in Time", "{3}{W}");
        Assert.Equal((3, "A", "A,B,C,D"), (Counters(game, it, "time"), Exiles(game), Offer(game)));
        Turn(game, P1, Step.Upkeep, Step.Main1);
        Assert.Equal((3, "A"), (Counters(game, it, "time"), Exiles(game)));
        Turn(game, P0, Step.Upkeep, Step.Main1, Step.Main2);
        Assert.Equal((2, "A,B"), (Counters(game, it, "time"), Exiles(game)));
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal((1, "A,B,C"), (Counters(game, it, "time"), Exiles(game)));
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal((Zone.Graveyard, "", "A,B,C,D,Stone"), (In(game, it), Exiles(game), Field(game, P1)));
    }

    [Fact]
    public void Portable_Hole_hides_a_small_thing_of_an_opponent_until_it_leaves()
    {
        var game = Start(new Do("Foe"));
        Mine(game);
        Put(game, "Plains", P1);
        Foe(game, name: "Three", cost: "{2}{G}");
        Stone(game, P1);
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Portable Hole", "{W}");
        Assert.Equal((Zone.Exile, "Foe,Stone"), (In(game, foe), Offer(game)));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, "2/2"), (In(game, foe), PT(game, foe)));
    }

    [Theory]
    [InlineData("Foe", false, "Foe")]
    [InlineData("nothing", true, "")]
    public void Earth_Kingdom_Jailer_locks_up_something_dear_of_an_opponent(string wants, bool few, string exiled)
    {
        var game = Start(new Do(wants, few: few));
        Mine(game, cost: "{2}{G}");
        Foe(game, name: "Two");
        Foe(game, cost: "{2}{G}");
        Charm(game, P1, cost: "{2}{W}");
        Put(game, Thing("Engine", "{5}", "Artifact"), P1);
        Put(game, "Jace Beleren", P1);
        var it = Play(game, "Earth Kingdom Jailer", "{2}{W}");
        Assert.Equal(("3/3", exiled, "Charm,Engine,Foe"), (PT(game, it), Exiles(game), Offer(game)));
        Dies(game, it);
        Assert.Equal(("", 1), (Exiles(game), On(game, "Foe", P1)));
    }

    [Fact]
    public void Baffling_End_trades_a_small_creature_for_a_Dinosaur_once_it_leaves()
    {
        var game = Start();
        Mine(game);
        Foe(game, name: "Four", cost: "{3}{G}");
        var foe = Foe(game, cost: "{2}{G}");
        var it = Play(game, "Baffling End", "{1}{W}");
        Assert.Equal((Zone.Exile, "Foe", ""), (In(game, foe), Offer(game), Made(game, P1)));
        Dies(game, it);
        Assert.Equal((Zone.Exile, "3/3 Green Creature Dinosaur", ""), (In(game, foe), Made(game, P1), Made(game)));
        Assert.True(Has(game, Tokens(game, P1)[0].Id, "Trample"));
    }

    [Theory]
    [InlineData("{1}{G}", true)]
    [InlineData("{1}{W}", true)]
    [InlineData("{1}{B}", false)]
    public void Slithery_Stalker_swallows_a_green_or_white_creature_until_it_leaves(string cost, bool caught)
    {
        var game = Start();
        Mine(game);
        Charm(game, P1);
        var foe = Foe(game, cost: cost);
        var it = Play(game, "Slithery Stalker", "{1}{B}{B}");
        Assert.Equal(caught ? Zone.Exile : Zone.Battlefield, In(game, foe));
        Dies(game, it);
        Assert.Equal("Charm,Foe", Field(game, P1));
    }

    [Theory]
    [InlineData("Swamp", "")]
    [InlineData("Plains", "Foe")]
    public void Slithery_Stalker_walks_through_swamps(string land, string blocked)
    {
        var game = Start();
        var it = Put(game, "Slithery Stalker");
        var foe = Foe(game, cost: "{B}");
        Put(game, land, P1);
        Declare(game, it);
        Assert.Equal(blocked, Blocks(game, (foe, it)));
    }

    [Fact]
    public void Worldgorger_Dragon_devours_all_you_have_until_it_leaves()
    {
        var game = Start();
        var lent = Foe(game, name: "Lent");
        Taken(game, lent, P0);
        Mine(game);
        Tire(game, Put(game, "Mountain"));
        Foe(game);
        var it = Play(game, "Worldgorger Dragon", "{3}{R}{R}{R}");
        Assert.Equal(("7/7 Flying,Trample", "Lent,Mine,Mountain", "Worldgorger Dragon", "Foe"), (Is(game, it), Exiles(game), Field(game), Field(game, P1)));
        Dies(game, it);
        Assert.Equal(("", "Mine,Mountain", "Foe,Lent"), (Exiles(game), Field(game), Field(game, P1)));
    }

    [Fact]
    public void Wormfang_Newt_swallows_a_land_of_yours_until_it_leaves()
    {
        var game = Start(new Do("Swamp"));
        Tire(game, Put(game, "Island"), Put(game, "Swamp"));
        Put(game, "Plains", P1);
        var it = Play(game, "Wormfang Newt", "{1}{U}");
        Assert.Equal(("Swamp", "Plains", "Island,Swamp"), (Exiles(game), Field(game, P1), Offer(game)));
        Bounce(game, it);
        Settle(game);
        Assert.Equal(("", "Island,Swamp"), (Exiles(game), Field(game)));
    }

    [Fact]
    public void Consulate_Crackdown_takes_all_artifacts_of_an_opponent_until_it_leaves()
    {
        var game = Start();
        Stone(game);
        Stone(game, P1);
        Put(game, Golem(), P1);
        Foe(game);
        var it = Play(game, "Consulate Crackdown", "{3}{W}{W}");
        Assert.Equal(("Golem,Stone", "Foe", "Consulate Crackdown,Stone"), (Exiles(game), Field(game, P1), Field(game)));
        Dies(game, it);
        Assert.Equal(("", "Foe,Golem,Stone"), (Exiles(game), Field(game, P1)));
    }

    [Fact]
    public void Faceless_Butcher_swallows_another_creature_until_it_leaves_your_own_if_need_be()
    {
        var game = Start();
        var mine = Mine(game);
        var it = Play(game, "Faceless Butcher", "{2}{B}{B}");
        Assert.Equal((Zone.Exile, "Mine"), (In(game, mine), Offer(game)));
        Dies(game, it);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        var lent = Foe(game, name: "Lent");
        Taken(game, lent, P0);
        Dies(game, mine);
        it = Play(game, "Faceless Butcher", "{2}{B}{B}");
        Assert.Equal(Zone.Exile, In(game, lent));
        Dies(game, it);
        Assert.Equal("Lent", Field(game, P1));
    }

    [Fact]
    public void Kalemnes_Captain_turns_monstrous_and_exiles_all_artifacts_and_enchantments()
    {
        var game = Start();
        Mine(game);
        Stone(game);
        Charm(game);
        Charm(game, P1);
        Put(game, Golem(), P1);
        var it = Play(game, "Kalemne's Captain", "{3}{W}{W}");
        Assert.Equal(("5/5 Vigilance", ""), (Is(game, it), Exiles(game)));
        Pay(game, it, "{5}{W}{W}");
        Assert.Equal(("8/8", "Charm,Charm,Golem,Stone", "Kalemne's Captain,Mine"), (PT(game, it), Exiles(game), Field(game)));
        Stone(game);
        Pay(game, it, "{5}{W}{W}");
        Assert.Equal(("8/8", 1), (PT(game, it), On(game, "Stone")));
    }

    [Fact]
    public void False_Prophet_takes_all_creatures_along()
    {
        var game = Start();
        var it = Play(game, "False Prophet", "{2}{W}{W}");
        Mine(game);
        Foe(game);
        Stone(game);
        Grave(game, Creature("Dead"));
        Dies(game, it);
        Assert.Equal(("Foe,Mine", "Stone", "Dead,False Prophet"), (Exiles(game), Field(game), GraveOf(game)));
    }

    [Fact]
    public void Ashen_Rider_exiles_a_permanent_as_it_comes_and_another_as_it_dies()
    {
        var game = Start(new Do("Plains|Foe"));
        Put(game, "Plains", P1);
        Foe(game);
        var it = Play(game, "Ashen Rider", "{4}{W}{W}{B}{B}");
        Assert.Equal(("5/5 Flying", "Plains"), (Is(game, it), Exiles(game)));
        Dies(game, it);
        Assert.Equal("Foe,Plains", Exiles(game));
    }

    [Fact]
    public void Ashen_Rider_exiles_nothing_as_it_is_returned_to_the_hand()
    {
        var game = Start();
        var it = Put(game, "Ashen Rider");
        Settle(game);
        Foe(game);
        Bounce(game, it);
        Settle(game);
        Assert.Equal("Foe", Field(game, P1));
    }

    [Fact]
    public void Archon_of_Justice_exiles_any_permanent_as_it_dies()
    {
        var game = Start(new Do("Plains"));
        var it = Play(game, "Archon of Justice", "{3}{W}{W}");
        Put(game, "Plains", P1);
        Foe(game);
        Assert.Equal("4/4 Flying", Is(game, it));
        Dies(game, it);
        Assert.Equal(("Plains", Zone.Graveyard, "Foe,Plains"), (Exiles(game), In(game, it), Offer(game)));
    }

    [Fact]
    public void Constable_of_the_Realm_wins_renown_and_takes_something_with_each_growth()
    {
        var game = Start(new Do("A|B"));
        var it = Play(game, "Constable of the Realm", "{4}{W}");
        ObjectId[] foes = [Foe(game, name: "A"), Stone(game, P1, "B"), Put(game, "Plains", P1)];
        Mine(game);
        Count(game, it, "charge", 1);
        Assert.Equal("", Exiles(game));
        Fight(game, [it]);
        Assert.Equal((2, "A", "A,B,Mine"), (Counters(game, it), Exiles(game), Offer(game)));
        Fight(game, [it]);
        Assert.Equal((2, "A"), (Counters(game, it), Exiles(game)));
        Count(game, it, "+1/+1", 1);
        Assert.Equal("A,B", Exiles(game));
        Dies(game, it);
        Assert.Equal("Battlefield,Battlefield,Battlefield", Zones(game, foes));
    }

    [Fact]
    public void Constable_of_the_Realm_gone_in_response_takes_nothing()
    {
        var game = Start();
        var it = Put(game, "Constable of the Realm");
        Foe(game);
        game.Emit(new CountersChanged(it, "+1/+1", 1));
        Before(game, () => Bounce(game, it));
        Assert.Equal("Foe", Field(game, P1));
    }

    [Fact]
    public void All_Fates_Stalker_takes_a_creature_that_is_no_Assassin_until_it_leaves()
    {
        var game = Start(new Do("Foe"));
        Mine(game);
        var foe = Foe(game);
        Foe(game, name: "Killer", type: "Human Assassin");
        var it = Play(game, "All-Fates Stalker", "{3}{W}");
        Assert.Equal((Zone.Exile, "Foe,Mine"), (In(game, foe), Offer(game)));
        Go(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Dies(game, it);
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Fact]
    public void All_Fates_Stalker_warps_in_for_a_turn_and_is_cast_from_exile_later()
    {
        var game = Start();
        var foe = Foe(game);
        var it = Way(game, "All-Fates Stalker", "{1}{W}", "with warp");
        Assert.Equal((Zone.Battlefield, Zone.Exile), (In(game, it), In(game, foe)));
        Go(game, Step.End);
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, it), In(game, foe)));
        Turn(game, P0);
        Assert.False(For(game, it, "{1}{W}"));
        As(game, it, "{3}{W}");
        Assert.Equal((Zone.Battlefield, Zone.Exile), (In(game, it), In(game, foe)));
    }

    [Fact]
    public void Temporary_Lockdown_hides_all_small_permanents_until_it_leaves()
    {
        var game = Start();
        Mine(game);
        Stone(game);
        Charm(game, P1);
        Put(game, "Plains", P1);
        Foe(game, cost: "{2}{G}", name: "Three");
        Cast(game, "Raise the Alarm", P1);
        var it = Play(game, "Temporary Lockdown", "{1}{W}{W}");
        Assert.Equal(("Temporary Lockdown", "Plains,Three", "Charm,Mine,Stone"), (Field(game), Field(game, P1), Exiles(game)));
        Dies(game, it);
        Assert.Equal(("Mine,Stone", "Charm,Plains,Three", ""), (Field(game), Field(game, P1), Exiles(game)));
    }

    [Fact]
    public void Caught_in_the_Brights_holds_a_creature_until_your_Vehicle_runs_it_over()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Caught in the Brights", "{2}{W}");
        var mine = Mine(game);
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (foe, mine)));
        var theirs = Put(game, Cart, P1);
        Turn(game, P1);
        Assert.Equal("Cart", Declare(game, foe, theirs));
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Turn(game, P0);
        Declare(game, Put(game, Cart, P0));
        Assert.Equal((Zone.Exile, Zone.Graveyard), (In(game, foe), In(game, it)));
    }

    [Fact]
    public void Caught_in_the_Brights_exiles_even_if_it_is_gone_by_then()
    {
        var game = Start();
        var foe = Foe(game);
        var it = Wear(game, "Caught in the Brights", foe);
        var cart = Put(game, Cart, P0);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [cart], new Dictionary<ObjectId, TargetRef> { [cart] = TargetRef.Of(P1) }.ToImmutableDictionary()));
        Before(game, () => Bounce(game, it));
        Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Fact]
    public void Devout_Lightcaster_exiles_a_black_permanent_and_is_safe_from_black()
    {
        var game = Start(new Do("Night"), new Do("Devout Lightcaster|Foe"));
        Foe(game);
        Charm(game, P1, "Night", "{B}");
        var it = Play(game, "Devout Lightcaster", "{W}{W}{W}");
        Assert.Equal(("Night", "Night"), (Exiles(game), Offer(game)));
        Hit(game, Foe(game, 5, 5, cost: "{B}"), it, 5);
        Assert.Equal(Zone.Battlefield, In(game, it));
        var own = Charm(game, name: "Own", cost: "{B}");
        Dies(game, game.State.Battlefield.Last(x => x.Controller == P1).Id);
        Play(game, "Devout Lightcaster", "{W}{W}{W}");
        Assert.Equal(Zone.Exile, In(game, own));
    }

    [Theory]
    [InlineData("Foe", false, "Foe")]
    [InlineData("nothing", true, "")]
    public void Atraxi_Warden_exiles_up_to_one_tapped_creature(string wants, bool few, string exiled)
    {
        var game = Start(new Do(wants, few: few));
        Tire(game, Foe(game), Mine(game), Stone(game, P1));
        Foe(game, name: "Alert");
        var it = Play(game, "Atraxi Warden", "{4}{W}{W}");
        Assert.Equal(("6/6 Flying", exiled, "Foe,Mine"), (Is(game, it), Exiles(game), Offer(game)));
    }

    [Fact]
    public void Atraxi_Warden_is_suspended_for_five_turns()
    {
        var game = Start();
        var it = Way(game, "Atraxi Warden", "{1}{W}", "suspend");
        Assert.Equal((Zone.Exile, 5), (In(game, it), Counters(game, it, "time")));
        Tire(game, Foe(game));
        for (var left = 4; left > 0; left--)
        {
            Turn(game, P1, Step.Upkeep);
            Turn(game, P0, Step.Upkeep);
            Assert.Equal((Zone.Exile, left), (In(game, it), Counters(game, it, "time")));
        }
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, true, ""), (In(game, it), Has(game, it, "Haste"), Field(game, P1)));
    }

    [Fact]
    public void Underworld_Sentinel_gathers_the_dead_as_it_attacks_and_frees_them_as_it_dies()
    {
        var game = Start(new Do("Ox|Elk"));
        var it = Play(game, "Underworld Sentinel", "{3}{B}{B}");
        Grave(game, Creature("Ox"));
        Grave(game, Creature("Elk"));
        Grave(game, Trick(name: "Rune"));
        Grave(game, Creature("Theirs"), P1);
        Put(game, Creature("Elsewhere"), P0, Zone.Exile);
        Fight(game, [it]);
        Assert.Equal(("Elsewhere,Ox", "Elk,Ox"), (Exiles(game), Offer(game)));
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal("Elk,Elsewhere,Ox", Exiles(game));
        Dies(game, it);
        Assert.Equal(("Elk,Ox", "Elsewhere"), (Field(game), Exiles(game)));
    }

    [Fact]
    public void Underworld_Sentinel_returned_to_the_hand_keeps_what_it_gathered()
    {
        var game = Start();
        var it = Put(game, "Underworld Sentinel");
        Grave(game, Creature("Ox"));
        Declare(game, it);
        Bounce(game, it);
        Settle(game);
        Assert.Equal("Ox", Exiles(game));
    }

    [Fact]
    public void Aligned_Hedron_Network_binds_all_great_creatures_until_it_leaves()
    {
        var game = Start();
        Mine(game, 5, 1, "Five");
        Mine(game, 4, 9, "Four");
        Foe(game, 4, 4, "Grown");
        Count(game, game.State.Battlefield.First(x => x.Card.Name == "Grown").Id, "+1/+1", 1);
        Foe(game, 9, 9);
        var it = Play(game, "Aligned Hedron Network", "{4}");
        Assert.Equal(("Five,Foe,Grown", "Aligned Hedron Network,Four", ""), (Exiles(game), Field(game), Field(game, P1)));
        Dies(game, it);
        Assert.Equal(("", "Five,Four", "Foe,Grown"), (Exiles(game), Field(game), Field(game, P1)));
    }

    [Fact]
    public void Faceless_Devourer_swallows_another_shadow_until_it_leaves_and_meets_only_shadows()
    {
        var game = Start();
        Mine(game);
        var (foe, shade) = (Foe(game), Foe(game, name: "Shade", keywords: "Shadow"));
        var it = Play(game, "Faceless Devourer", "{2}{B}");
        Assert.Equal(("2/1 Shadow", "Shade", "Shade"), (Is(game, it), Exiles(game), Offer(game)));
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Dies(game, it);
        Assert.Equal(Zone.Battlefield, In(game, shade));
    }

    [Fact]
    public void Wall_of_Nets_catches_what_it_blocked_until_it_leaves()
    {
        var game = Start();
        var it = Play(game, "Wall of Nets", "{1}{W}{W}");
        Assert.Equal(("0/7 Defender", ""), (Is(game, it), Declare(game, it)));
        var (foe, free) = (Foe(game), Foe(game, name: "Free"));
        Turn(game, P1);
        Fight(game, [foe, free], (it, foe));
        Assert.Equal(("Foe", "Free", 18), (Exiles(game), Field(game, P1), Life(game)));
        Dies(game, it);
        Assert.Equal(("", "Foe,Free"), (Exiles(game), Field(game, P1)));
    }

    [Fact]
    public void Wall_of_Nets_that_died_in_the_fight_catches_nothing()
    {
        var game = Start();
        var it = Put(game, "Wall of Nets");
        var foe = Foe(game, 9, 9);
        Turn(game, P1);
        Fight(game, [foe], (it, foe));
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, it), In(game, foe)));
    }

    [Theory]
    [InlineData("attacks")]
    [InlineData("blocks")]
    public void Sigrid_jumps_in_and_takes_a_creature_out_of_combat_until_she_leaves(string how)
    {
        var game = Start(new Do("Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        Foe(game, name: "Home");
        if (how == "attacks") Turn(game, P1);
        Declare(game, how == "attacks" ? foe : mine);
        if (how == "blocks") Blocks(game, (foe, mine));
        var it = Play(game, "Sigrid, God-Favored", "{1}{W}{W}");
        Assert.Equal((Zone.Exile, how == "attacks" ? "Foe" : "Foe,Mine"), (In(game, foe), Offer(game)));
        Assert.Equal((true, true), (Has(game, it, "Flash"), Has(game, it, "FirstStrike")));
        Dies(game, it);
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Fact]
    public void Sigrid_fears_no_God()
    {
        var game = Start();
        var it = Put(game, "Sigrid, God-Favored");
        Hit(game, Foe(game, 9, 9, type: "God"), it, 9);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Hit(game, Foe(game, 9, 9), it, 9);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Disruptor Wanderglyph", "{4}", "3/4")]
    [InlineData("Leonin of the Lost Pride", "{1}{W}", "3/1")]
    [InlineData("Disposal Mummy", "{2}{W}", "2/3")]
    public void A_card_goes_from_an_opponents_graveyard_as_it_attacks_or_dies_or_enters(string card, string mana, string size)
    {
        var game = Start(new Do("Ox"));
        Grave(game, Creature("Mine"));
        Grave(game, Creature("Ox"), P1);
        Grave(game, Trick(name: "Rune"), P1);
        var it = Play(game, card, mana);
        Assert.Equal((size, card == "Disposal Mummy" ? "Ox" : ""), (Is(game, it), Exiles(game)));
        if (card == "Disruptor Wanderglyph") Declare(game, it);
        if (card == "Leonin of the Lost Pride") Dies(game, it);
        Assert.Equal(("Ox", "Ox,Rune"), (Exiles(game), Offer(game)));
    }

    [Fact]
    public void General_Kudro_leads_Humans_who_rob_graves_and_die_for_him()
    {
        var game = Start(new Do("A|B|Foe|Man"));
        ObjectId[] dead = [Grave(game, Creature("A"), P1), Grave(game, Creature("B"), P1), Grave(game, Creature("C"), P1)];
        Grave(game, Creature("Own"));
        var it = Play(game, "General Kudro of Drannith", "{1}{W}{B}");
        Assert.Equal(("A", "A,B,C"), (Exiles(game), Offer(game)));
        Come(game, Bear);
        Come(game, Body("Theirs", type: "Human"), P1);
        Assert.Equal("A", Exiles(game));
        var foe = Foe(game, 4, 4);
        Foe(game, 3, 9, "Weak");
        Assert.False(Offered(game, it, "{2}"));
        var man = Come(game, Body("Man", type: "Human"));
        Assert.Equal(("A,B", "3/3", "3/3"), (Exiles(game), PT(game, man), PT(game, it)));
        Pay(game, it, "{2}");
        Assert.Equal("Graveyard,Graveyard,Graveyard", Zones(game, it, man, foe));
        Assert.Contains(Of(game).Asked.OfType<ChooseTargets>(), x => x.Candidates.Count == 1 && x.Candidates[0].Object == foe);
    }

    [Theory]
    [InlineData("Mine", "Mine")]
    [InlineData("Theirs", "Theirs")]
    public void Ashnods_Harvester_exiles_a_card_from_a_graveyard_as_it_attacks(string wants, string exiled)
    {
        var game = Start(new Do(wants));
        Grave(game, Trick(name: "Mine"));
        Grave(game, Creature("Theirs"), P1);
        var it = Play(game, "Ashnod's Harvester", "{2}");
        Declare(game, it);
        Assert.Equal(("3/1", exiled, "Mine,Theirs"), (Is(game, it), Exiles(game), Offer(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ashnods_Harvester_is_unearthed_for_a_turn(bool dies)
    {
        var game = Start();
        var it = Grave(game, "Ashnod's Harvester");
        OnlyAsASorcery(game, it, "{1}{B}");
        Pay(game, it, "{1}{B}");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Has(game, it, "Haste")));
        if (dies) Dies(game, it); else Go(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData("{2}{B}", null)]
    [InlineData("{B}", "with evoke")]
    public void Offalsnout_exiles_a_card_from_a_graveyard_as_it_leaves(string mana, string way)
    {
        var game = Start(new Do("Theirs"));
        Grave(game, Creature("Theirs"), P1);
        Turn(game, P1);
        var it = way is null ? Play(game, "Offalsnout", mana) : Way(game, "Offalsnout", mana, way);
        if (way is null)
        {
            Assert.Equal(("2/2 Flash", ""), (Is(game, it), Exiles(game)));
            Dies(game, it);
        }
        Assert.Equal((Zone.Graveyard, "Theirs", "Offalsnout,Theirs"), (In(game, it), Exiles(game), Offer(game)));
    }

    [Fact]
    public void Crystallization_holds_a_creature_and_shatters_it_when_it_is_targeted()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Crystallization", "{G}{W}");
        Assert.Equal(Zone.Battlefield, In(game, foe));
        var mine = Mine(game);
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (foe, mine)));
        Turn(game, P1);
        Assert.Equal("", Declare(game, foe));
        var growth = Cast(game, "Giant Growth", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((Zone.Exile, Zone.Graveyard, Zone.Stack), (In(game, foe), In(game, it), In(game, growth)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Crystallization_is_set_off_by_an_ability_too_and_works_even_when_gone(bool gone)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Crystallization", "{U}{W}");
        var embrose = Put(game, "Shaile, Dean of Radiance // Embrose, Dean of Shadow");
        game.Emit(new Transformed(embrose));
        Pay(game, embrose, "{T}", settle: false);
        Before(game, () => { if (gone) Bounce(game, it); });
        Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Theory]
    [InlineData(true, Zone.Exile)]
    [InlineData(false, Zone.Battlefield)]
    public void Eternal_Scourge_flees_from_an_opponents_spell_and_is_cast_from_exile(bool theirs, Zone zone)
    {
        var game = Start(new Do("Eternal Scourge"), new Do("Eternal Scourge"));
        var it = Play(game, "Eternal Scourge", "{3}");
        Assert.Equal("3/3", Is(game, it));
        Cast(game, "Giant Growth", theirs ? P1 : P0);
        Assert.Equal(zone, In(game, it));
        if (!theirs) return;
        Assert.False(For(game, it, "{2}"));
        As(game, it, "{3}");
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Cyclopean_Mummy_is_exiled_when_it_dies_but_not_when_discarded()
    {
        var game = Start();
        var it = Play(game, "Cyclopean Mummy", "{1}{B}");
        var held = Held(game, "Cyclopean Mummy");
        game.Discard(P0, held);
        Settle(game);
        Assert.Equal((Zone.Graveyard, "2/1"), (In(game, held), Is(game, it)));
        game.MoveToZone(it, Zone.Graveyard);
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Graveyard, In(game, it));
        Settle(game);
        Assert.Equal((Zone.Exile, Zone.Graveyard), (In(game, it), In(game, held)));
    }

    [Fact]
    public void Banishment_takes_all_of_a_name_that_opponents_control_until_it_leaves()
    {
        var game = Start(new Do("Foe"));
        Mine(game, name: "Foe");
        Foe(game);
        Foe(game);
        Foe(game, name: "Other");
        Put(game, Thing("Foe", "", "Land"), P1);
        Turn(game, P1, Step.Upkeep);
        var it = Play(game, "Banishment", "{3}{W}");
        Assert.Equal(("Foe,Foe", "Foe,Other", "Banishment,Foe"), (Exiles(game), Field(game, P1), Field(game)));
        Dies(game, it);
        Assert.Equal(("", "Foe,Foe,Foe,Other"), (Exiles(game), Field(game, P1)));
    }

    [Theory]
    [InlineData(false, 3, 2)]
    [InlineData(true, 0, 0)]
    public void Yoshimaru_sets_another_creature_on_a_foe(bool few, int mineHurt, int foeHurt)
    {
        var game = Start(new Do(few ? "Mine" : "Mine|Foe", few: few));
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 3, 9));
        var it = Play(game, "Yoshimaru, Scrappy Stray", "{1}{G}");
        Assert.Equal(("1/1", mineHurt, foeHurt, 0), (Is(game, it), Damage(game, mine), Damage(game, foe), Damage(game, it)));
        Assert.Equal("Mine", string.Join(",", Of(game).Asked.OfType<ChooseTargets>().First().Candidates.Select(x => Name(game.State, x))));
        Pay(game, it, "{6}");
        Assert.Equal(("3/10", "Foe,Mine"), (PT(game, mine), Offer(game)));
    }

    [Theory]
    [InlineData(false, 3, 2)]
    [InlineData(true, 0, 0)]
    public void Warbriar_Blessing_toughens_a_creature_that_fights_at_once(bool few, int mineHurt, int foeHurt)
    {
        var game = Start(new Do(few ? "Mine" : "Mine|Foe", few: few));
        var (mine, foe) = (Mine(game), Foe(game, 3, 9));
        Play(game, "Warbriar Blessing", "{1}{G}");
        Assert.Equal(("2/4", mineHurt, foeHurt, "Mine"), (PT(game, mine), Damage(game, mine), Damage(game, foe), string.Join(",", Of(game).Asked.OfType<ChooseTargets>().First().Candidates.Select(x => Name(game.State, x)))));
    }

    [Theory]
    [InlineData("Creature", "4/4", 0, 0, 0)]
    [InlineData("Land", "3/3", 1, 0, 0)]
    [InlineData("Land Creature", "4/4", 1, 0, 0)]
    [InlineData("Instant", "3/3", 0, 3, 2)]
    public void Surly_Badgersaur_answers_each_kind_of_card_discarded(string types, string size, int treasures, int foeHurt, int hurt)
    {
        var game = Start();
        var it = Play(game, "Surly Badgersaur", "{3}{R}");
        var foe = Foe(game, 2, 9);
        game.Discard(P1, Held(game, Trick(type: types.Split(' ')[0]), P1));
        Settle(game);
        Assert.Equal(("3/3", 0, 0), (PT(game, it), Tokens(game).Count, Damage(game, foe)));
        game.Discard(P0, Held(game, Thing("Card", "", types.Split(' '))));
        Settle(game);
        Assert.Equal((size, treasures, foeHurt, hurt), (PT(game, it), On(game, "Treasure"), Damage(game, foe), Damage(game, it)));
    }

    [Fact]
    public void Gargos_makes_Hydras_cheap_and_fights_for_each_creature_of_yours_a_spell_aims_at()
    {
        var game = Start(new Do("Mine|Two|Foe"), new Do("Mine"));
        var it = Play(game, "Gargos, Vicious Watcher", "{3}{G}{G}{G}");
        Assert.Equal("8/7 Vigilance", Is(game, it));
        var (hydra, bear) = (Held(game, Body("Hydra", type: "Hydra", cost: "{5}{G}{G}")), Held(game, Body("Big", cost: "{5}{G}{G}")));
        Assert.Equal((true, false, false), (For(game, hydra, "{1}{G}{G}"), For(game, hydra, "{G}{G}"), For(game, bear, "{5}{G}")));
        Mine(game);
        Mine(game, name: "Two");
        var foe = Foe(game, 1, 99);
        Cast(game, "Symbiosis");
        Assert.Equal((16, 2), (Damage(game, foe), Damage(game, it)));
        Cast(game, "Giant Growth", P1);
        Assert.Equal((24, 3), (Damage(game, foe), Damage(game, it)));
        var embrose = Put(game, "Shaile, Dean of Radiance // Embrose, Dean of Shadow");
        game.Emit(new Transformed(embrose));
        Use(game, embrose);
        Assert.Equal(24, Damage(game, foe));
    }

    [Fact]
    public void Thorn_Mammoth_fights_as_it_and_each_creature_of_yours_enters()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 1, 99);
        Mine(game);
        var it = Play(game, "Thorn Mammoth", "{5}{G}{G}");
        Assert.Equal(("6/6 Trample", 6, 1, "Foe"), (Is(game, it), Damage(game, foe), Damage(game, it), Offer(game)));
        var mine = Come(game, Bear);
        Assert.Equal((12, 2, 0), (Damage(game, foe), Damage(game, it), Damage(game, mine)));
        Come(game, Bear, P1);
        Come(game, Gear);
        Assert.Equal(12, Damage(game, foe));
    }

    [Fact]
    public void Thorn_Mammoth_may_leave_it_at_that()
    {
        var game = Start(new Do(few: true));
        var foe = Foe(game, 1, 99);
        Play(game, "Thorn Mammoth", "{5}{G}{G}");
        Assert.Equal(0, Damage(game, foe));
    }

    [Theory]
    [InlineData(false, 4, 3)]
    [InlineData(true, 0, 0)]
    public void Mind_Meanderer_fights_as_it_enters_and_is_vigilant_beside_a_Jace(bool few, int foeHurt, int hurt)
    {
        var game = Start(new Do(few: few));
        Mine(game);
        var foe = Foe(game, 3, 9);
        var it = Play(game, "Mind Meanderer", "{3}{G}{U}{U}");
        Assert.Equal(("4/4 Flying", foeHurt, hurt, "Foe"), (Is(game, it), Damage(game, foe), Damage(game, it), Offer(game)));
        Put(game, "Jace Beleren", P1);
        Assert.False(Has(game, it, "Vigilance"));
        Put(game, "Jace Beleren");
        Assert.True(Has(game, it, "Vigilance"));
    }

    [Fact]
    public void Markov_Enforcer_fights_as_Vampires_enter_and_draws_blood_from_those_it_hurt()
    {
        var game = Start(new Do("Foe|Junk"));
        var foe = Foe(game, 1, 9);
        Mine(game, name: "Own");
        var it = Play(game, "Markov Enforcer", "{4}{R}{R}");
        Assert.Equal(("6/6", 6, 1, "Foe"), (Is(game, it), Damage(game, foe), Damage(game, it), Offer(game)));
        Come(game, Bear);
        Dies(game, Foe(game, name: "Unhurt"));
        Assert.Equal((6, 0), (Damage(game, foe), Tokens(game).Count));
        Come(game, Body("Bat", type: "Vampire"));
        Assert.Equal((Zone.Graveyard, "Colorless Artifact Blood"), (In(game, foe), Made(game)));
        var late = Foe(game, 1, 9, "Late");
        Hit(game, it, late, 1);
        Turn(game, P1);
        Dies(game, late);
        Assert.Single(Tokens(game));
        var junk = Junk(game);
        Pay(game, Tokens(game)[0].Id, "{1}{T}");
        Assert.Equal((Zone.Graveyard, 1, 0), (In(game, junk), Drawn(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Setzer_gambles_with_the_Blackjack(bool won, int treasures)
    {
        var game = Start();
        var it = Play(game, "Setzer, Wandering Gambler", "{1}{B}{R}");
        var ship = Tokens(game).Single();
        Assert.Equal(("Colorless Artifact Vehicle", "The Blackjack", true, true), (Looks(game, ship.Id), ship.Card.Name, ship.Card.Supertypes.Contains("Legendary"), Has(game, ship.Id, "Flying")));
        Foe(game);
        Hit(game, it, P1, 1);
        Assert.Equal(0, Flips(game));
        game.Emit(new SummoningSicknessCleared(P0));
        Pay(game, ship.Id, "", "crew");
        Assert.Equal(("3/3 Colorless Artifact Creature Vehicle", true), (Looks(game, ship.Id), Tapped(game, it)));
        Toss(game, won);
        Fight(game, [ship.Id]);
        Assert.Equal((treasures, 16, 1), (On(game, "Treasure"), Life(game, P1), Flips(game)));
        Assert.All(Tokens(game).Where(x => x.Card.Name == "Treasure"), x => Assert.True(x.Tapped));
    }

    [Fact]
    public void Karn_is_as_great_as_your_dearest_artifact_and_gives_lasting_mana_for_artifacts()
    {
        var game = Start();
        var it = Play(game, "Karn, Legacy Reforged", "{5}");
        Assert.Equal("5/5", PT(game, it));
        Put(game, Thing("Engine", "{7}", "Artifact"), P0);
        Put(game, Thing("Theirs", "{9}", "Artifact"), P1);
        Stone(game);
        Assert.Equal("7/7", PT(game, it));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Mana(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(3, Mana(game));
        foreach (var step in new[] { Step.Draw, Step.Main1, Step.BeginCombat, Step.Main2 }) Go(game, step);
        Assert.Equal(3, Mana(game));
        var (golem, bear) = (Held(game, Golem()), Held(game, Creature("Ox", cost: "{2}")));
        game.Emit(new PriorityGiven(P0));
        var offered = game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).ToList();
        Assert.Equal((true, false), (offered.Contains(golem), offered.Contains(bear)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Mana(game));
    }

    /// <summary>All the mana in the pool, that with strings attached too.</summary>
    static int Mana(Game game, PlayerId? of = null) => game.State.Player(of ?? P0) is var who ? who.Pool.Total + who.RestrictedList.Sum(x => x.Amount) : 0;

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void Crescent_Island_Temple_houses_a_Monk_for_each_Shrine(bool another, int monks)
    {
        var game = Start();
        if (another) Put(game, "Honden of Cleansing Fire");
        Put(game, "Honden of Cleansing Fire", P1);
        Play(game, "Crescent Island Temple", "{3}{R}");
        Assert.Equal(string.Join(", ", Enumerable.Repeat("1/1 Red Creature Monk", monks)), Made(game));
        Charm(game);
        Put(game, "Honden of Seeing Winds", P1);
        Settle(game);
        Assert.Equal(monks, Tokens(game).Count);
        Enter(game, "Honden of Life's Web");
        Assert.Equal(monks + 1, Tokens(game).Count);
        Spell(game, "{1}");
        Assert.Equal("2/2", PT(game, Tokens(game)[0].Id));
        Spell(game, "{1}", "Creature");
        Assert.Equal("2/2", PT(game, Tokens(game)[0].Id));
    }

    [Fact]
    public void Cadira_calls_a_Rabbit_for_each_token_when_she_hits_a_player()
    {
        var game = Start();
        var it = Play(game, "Cadira, Caller of the Small", "{1}{G}{W}");
        Assert.Equal("3/3 Trample", Is(game, it));
        Hit(game, it, P1, 3);
        Assert.Empty(Tokens(game));
        Cast(game, "Raise the Alarm");
        Cast(game, "Raise the Alarm", P1);
        Hit(game, it, P1, 3, combat: false);
        Assert.Equal(2, Tokens(game).Count);
        Fight(game, [it]);
        Assert.Equal("1/1 White Creature Rabbit, 1/1 White Creature Rabbit, 1/1 White Creature Soldier, 1/1 White Creature Soldier", Made(game));
    }

    [Fact]
    public void Black_Market_Tycoon_makes_Treasures_that_burn_you()
    {
        var game = Start();
        var it = Play(game, "Black Market Tycoon", "{R}{G}");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(20, Life(game));
        Pay(game, it, "{T}");
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}");
        Put(game, "Black Market Tycoon", P1);
        Use(game, game.State.Battlefield.Last(x => x.Controller == P1).Id, by: P1);
        Assert.Equal((2, 1), (On(game, "Treasure"), On(game, "Treasure", P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((16, 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Honden_of_Nights_Reach_robs_an_opponent_of_a_card_for_each_Shrine(int shrines)
    {
        var game = Start();
        Play(game, "Honden of Night's Reach", "{3}{B}");
        if (shrines > 1) foreach (var other in new[] { "Honden of Cleansing Fire", "Honden of Life's Web" }) Put(game, other);
        Put(game, "Honden of Cleansing Fire", P1);
        for (var i = 0; i < 4; i++) Junk(game, P1);
        Junk(game);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(4, Hand(game, P1));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((4 - shrines, 1), (Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Honden_of_Seeing_Winds_draws_for_each_Shrine(int shrines)
    {
        var game = Start();
        Play(game, "Honden of Seeing Winds", "{4}{U}");
        if (shrines > 1) Put(game, "Honden of Cleansing Fire");
        Put(game, "Honden of Cleansing Fire", P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Drawn(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((shrines, 0), (Drawn(game), Drawn(game, P1)));
    }

    [Fact]
    public void Memnarch_the_Warden_brings_two_Myr_and_draws_for_each_artifact_as_it_attacks()
    {
        var game = Start();
        var it = Play(game, "Memnarch, the Warden", "{10}");
        Assert.Equal(("8/9 Indestructible", "1/1 Colorless Artifact Creature Myr, 1/1 Colorless Artifact Creature Myr"), (Is(game, it), Made(game)));
        Stone(game, P1);
        Charm(game);
        Declare(game, it);
        Assert.Equal(3, Drawn(game));
    }

    [Fact]
    public void Earthshaker_Dreadmaw_draws_for_each_other_Dinosaur()
    {
        var game = Start();
        Mine(game, type: "Dinosaur");
        Mine(game, type: "Dinosaur");
        Mine(game);
        Foe(game, type: "Dinosaur");
        var it = Play(game, "Earthshaker Dreadmaw", "{4}{G}{G}");
        Assert.Equal(("6/6 Trample", 2), (Is(game, it), Drawn(game)));
    }

    [Theory]
    [InlineData("{1}{R}{R}{R}", 2, "6/6")]
    [InlineData("{1}{G}{G}{G}", 0, "4/4")]
    public void Rubblebelt_Raiders_grow_with_the_raid(string mana, int others, string size)
    {
        var game = Start();
        var it = Play(game, "Rubblebelt Raiders", mana);
        Mine(game, name: "Home");
        Declare(game, [it, .. Enumerable.Range(0, others).Select(_ => Mine(game))]);
        Assert.Equal(size, PT(game, it));
    }

    [Fact]
    public void Honored_Dreyleader_grows_with_Squirrels_and_Food()
    {
        var game = Start();
        CardDefinition food = Thing("Pie", "{1}", "Artifact") with { Subtypes = ["Food"] }, both = Golem("Nut") with { Subtypes = ["Food", "Squirrel"] };
        Put(game, food, P0);
        Put(game, both, P0);
        Mine(game, type: "Squirrel");
        Mine(game);
        Put(game, food, P1);
        var it = Play(game, "Honored Dreyleader", "{2}{G}");
        Assert.Equal("4/4 Trample", Is(game, it));
        Come(game, both);
        Assert.Equal("5/5", PT(game, it));
        Come(game, food);
        Come(game, Body("Kit", type: "Squirrel"));
        Assert.Equal("7/7", PT(game, it));
        Come(game, food, P1);
        Come(game, Bear);
        Assert.Equal("7/7", PT(game, it));
    }

    [Theory]
    [InlineData(7, 0, "Green Enchantment")]
    [InlineData(6, 3, "2/3 Green Creature Monk Snake")]
    public void Sasaya_flips_with_seven_lands_in_hand(int lands, int others, string looks)
    {
        var game = Start();
        var it = Play(game, "Sasaya, Orochi Ascendant // Sasaya's Essence", "{1}{G}{G}");
        for (var i = 0; i < lands; i++) Held(game, "Forest");
        for (var i = 0; i < others; i++) Junk(game);
        Pay(game, it);
        Assert.Equal((looks, lands + others), (Looks(game, it), Hand(game)));
    }

    [Fact]
    public void Sasayas_Essence_multiplies_the_mana_of_lands_of_one_name()
    {
        var game = Start(new Do(says: "White"));
        var it = Put(game, "Sasaya, Orochi Ascendant // Sasaya's Essence");
        for (var i = 0; i < 7; i++) Held(game, "Forest");
        Pay(game, it);
        Lands(game, "Forest", 4);
        Lands(game, "Forest", 2, P1);
        var brush = Put(game, "Brushland");
        var forest = game.State.Battlefield.First(x => x.Card.Name == "Forest" && x.Controller == P0).Id;
        Assert.Equal(("GGGG", "W"), (Tapping(game, forest), Tapping(game, brush, color: Color.White)));
        Lands(game, "Brushland", 1);
        Assert.Equal("WW", Tapping(game, brush, color: Color.White));
        var theirs = game.State.Battlefield.First(x => x.Card.Name == "Forest" && x.Controller == P1).Id;
        Assert.Equal("G", Tapping(game, theirs, P1));
    }

    [Fact]
    public void Giant_Man_gives_green_mana_for_each_strong_creature()
    {
        var game = Start();
        var it = Play(game, "Giant-Man, Gargantuan Genius", "{3}{G}{G}");
        Assert.Equal("6/6 Reach", Is(game, it));
        Mine(game, 4, 1);
        Mine(game, 3, 9);
        Foe(game, 9, 9);
        Pool(game, "");
        Turn(game, P1);
        Settle(game);
        Assert.Equal(0, Mana(game));
        Turn(game, P0);
        Settle(game);
        Assert.Equal((2, 2), (Mana(game), game.P0().Pool.Colored.GetValueOrDefault(Color.Green)));
        Go(game, Step.Main2);
        Assert.Equal(0, Mana(game));
    }

    [Fact]
    public void Hollowhenge_Overlord_breeds_a_Wolf_for_each_Wolf_or_Werewolf()
    {
        var game = Start();
        Turn(game, P1);
        var it = Play(game, "Hollowhenge Overlord", "{4}{G}{G}");
        Assert.Equal("4/4 Flash", Is(game, it));
        Mine(game, type: "Wolf Werewolf");
        Mine(game);
        Foe(game, type: "Wolf");
        Turn(game, P1, Step.Upkeep);
        Assert.Empty(Tokens(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("2/2 Green Creature Wolf, 2/2 Green Creature Wolf", Made(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(6, Tokens(game).Count);
    }

    [Fact]
    public void Armorcraft_Judge_draws_for_each_creature_with_a_counter()
    {
        var game = Start();
        foreach (var id in new[] { Mine(game), Mine(game), Foe(game) }) Count(game, id, "+1/+1", 3);
        Count(game, Mine(game), "charge", 1);
        Count(game, Stone(game), "+1/+1", 1);
        var it = Play(game, "Armorcraft Judge", "{3}{G}");
        Assert.Equal(("3/3", 2), (PT(game, it), Drawn(game)));
    }

    [Fact]
    public void Pygmy_Kavu_draws_for_each_black_creature_of_an_opponent()
    {
        var game = Start();
        Foe(game, cost: "{B}");
        Foe(game, cost: "{U}{B}");
        Foe(game);
        Mine(game, cost: "{B}");
        Charm(game, P1, cost: "{B}");
        var it = Play(game, "Pygmy Kavu", "{3}{G}");
        Assert.Equal(("1/2", 2), (PT(game, it), Drawn(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Elvish_Guidance_adds_mana_for_every_Elf(bool own)
    {
        var game = Start(new Do("Moor"));
        var land = Put(game, Cards.Basic("Swamp") with { Name = "Moor" }, own ? P0 : P1);
        Tire(game, land);
        Play(game, "Elvish Guidance", "{2}{G}");
        Assert.Equal("B", Tapping(game, land, own ? P0 : P1));
        Mine(game, type: "Elf");
        Foe(game, type: "Elf");
        Mine(game);
        Assert.Equal("BGG", Tapping(game, land, own ? P0 : P1));
    }

    [Fact]
    public void Chief_Jim_Hopper_investigates_for_each_nontoken_attacker()
    {
        var game = Start();
        var it = Play(game, "Chief Jim Hopper", "{2}{R}{W}");
        Mine(game, name: "Home");
        Cast(game, "Raise the Alarm");
        game.Emit(new SummoningSicknessCleared(P0));
        var foe = Foe(game);
        Declare(game, it, Mine(game), Tokens(game)[0].Id);
        Assert.Equal((2, "4/4 Menace"), (On(game, "Clue"), Is(game, it)));
        Assert.Equal("", Blocks(game, (foe, it)));
    }

    [Theory]
    [InlineData("Ox", false, "Ox")]
    [InlineData("nothing", true, "")]
    public void Sepulchral_Primordial_may_raise_a_creature_of_an_opponent(string wants, bool few, string raised)
    {
        var game = Start(new Do(wants, few: few));
        Grave(game, Creature("Ox"), P1);
        Grave(game, Creature("Elk"), P1);
        Grave(game, Trick(name: "Rune"), P1);
        Grave(game, Creature("Own"));
        var it = Play(game, "Sepulchral Primordial", "{5}{B}{B}");
        Assert.Equal(("5/4 Intimidate", raised, "Elk,Ox"), (Is(game, it), Field(game).Replace("Sepulchral Primordial", "").Trim(','), Offer(game)));
    }

    [Fact]
    public void Tasha_exiles_an_instant_or_sorcery_of_an_opponent_with_a_page_counter()
    {
        var game = Start(new Do("Rune|Own"));
        var rune = Grave(game, Trick(name: "Rune"), P1);
        Grave(game, Creature("Ox"), P1);
        Grave(game, Trick(name: "Own"));
        var it = Play(game, "Tasha, the Witch Queen", "{3}{U}{B}");
        Use(game, it, "for each opponent");
        Assert.Equal((Zone.Exile, 1, 1, "Rune"), (In(game, rune), Counters(game, rune, "page"), Drawn(game), Offer(game)));
    }

    [Fact]
    public void Herigast_may_exile_an_empty_hand_for_three_cards()
    {
        var game = Start();
        Cast(game, "Herigast, Erupting Nullkite");
        Assert.Equal(3, Drawn(game));
    }

    [Fact]
    public void Sepulchral_Primordial_is_blocked_only_by_black_or_artifact_creatures()
    {
        var game = Start();
        var it = Put(game, "Sepulchral Primordial");
        Settle(game);
        var (foe, night) = (Foe(game), Foe(game, name: "Night", cost: "{B}"));
        Declare(game, it);
        Assert.Equal("Night", Blocks(game, (foe, it), (night, it)));
    }

    static int Flips(Game game) => game.Log.OfType<MTGEngine.Core.ChoiceMade>().Count(x => x.Prompt == "flip");

    [Theory]
    [InlineData("Bruce Banner // The Incredible Hulk", "{2}{R}{R}{G}{G}", "The Incredible Hulk")]
    [InlineData("Tony Stark // The Invincible Iron Man", "{4}{U}{R}", "The Invincible Iron Man")]
    [InlineData("Norman Osborn // Green Goblin", "{1}{U}{B}{R}", "Green Goblin")]
    [InlineData("Peter Parker // Amazing Spider-Man", "{1}{G}{W}{U}", "Amazing Spider-Man")]
    public void A_hero_may_be_cast_as_either_face_and_turns_over(string card, string mana, string back)
    {
        var game = Start();
        var hero = Back(game, card, mana);
        Assert.Equal((Zone.Battlefield, back), (In(game, hero), game.State.Object(hero).Card.Name));
        game.MoveToZone(hero, Zone.Exile);
        var plain = Put(game, card);
        Pay(game, plain, mana, "transform");
        Assert.Equal(back, game.State.Object(plain).Card.Name);
    }

    [Fact]
    public void Moonmist_turns_a_Human_dean_over_too()
    {
        var game = Start();
        var dean = Back(game, "Plargg, Dean of Chaos // Augusta, Dean of Order", "{2}{W}");
        Assert.Contains("Human", Looks(game, dean));
        Cast(game, "Moonmist");
        Assert.Contains("Orc", Looks(game, dean));
    }
}
