using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 124: cards with an ability no other card has, rooms and other long texts.</summary>
public sealed class Parcel124Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        public readonly Dictionary<string, string> Picks = [];

        public Func<GameState, Decision, DecisionResponse> Says;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (Says?.Invoke(state, decision) is { } said) return said;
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

    /// <summary>From now on this is the answer to prompts with that part.</summary>
    static void Say(Game game, string part, string pick, PlayerId? who = null) => Of(game, who).Picks[part] = pick;

    /// <summary>The names offered by the last choice of objects or players whose prompt has this part.</summary>
    static string Offer(Game game, string part = "", PlayerId? who = null) =>
        Of(game, who).Asked.OfType<ChooseTargets>().LastOrDefault(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase)) is { } asked ? string.Join(",", asked.Candidates.Select(x => Name(game.State, x)).Order()) : null;

    static int Times(Game game, string part, PlayerId? who = null) => Of(game, who).Asked.Count(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase));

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

    static string Bottoms(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.TakeLast(count).Select(x => game.State.Object(x).Card.Name).Order());

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

    /// <summary>How many cards were looked at by each scry (or surveil) so far.</summary>
    static string Scried(Game game, PlayerId? of = null, bool surveil = false) =>
        string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == (of ?? P0)).Select(x => x.Top.Count + x.Bottom.Count));

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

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

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Mayhem" or "Mutate" or "Backup" or "Suspend" or "Nightbound" or "Daybound" or "Kicker" or "Devour" or "Undying" or "Melee" or "Equip" or "Ward" or "Improvise" or "Convoke" or "Delve" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle")).Order());

    /// <summary>"4/4 Flying,Trample": size and every keyword but those that say how it is cast or cycled.</summary>
    static string Is(Game game, params ObjectId[] ids) => string.Join("; ", ids.Select(x => $"{PT(game, x)} {Kw(game, x)}".Trim()));

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "U"));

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

    /// <summary>"2-1": the cards this player has drawn and discarded so far.</summary>
    static string Flow(Game game, PlayerId? of = null)
    {
        var who = of ?? P0;
        return $"{game.Log.OfType<Drew>().Count(x => x.Player == who && x.Card is not null)}-{game.Log.OfType<Discarded>().Count(x => x.Player == who)}";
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

    static CardDefinition Golem(string name = "Golem", int power = 2, int toughness = 2, string cost = "{2}") => Body(name, power, toughness, "Golem", cost) with { Types = ["Artifact", "Creature"] };

    /// <summary>Taps or uses it for mana with an empty pool: the symbols it made.</summary>
    static string Makes(Game game, ObjectId source)
    {
        Pool(game, "");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).First(x => x is TapForMana tap && tap.Source == source || x is ActivateAbility use && use.Source == source), P0);
        game.TapsForManaByHand = [];
        var pool = game.P0().Pool;
        return string.Concat(Colors.All.Select(x => new string(ManaCost.Symbol(x)[0], pool.Colored.GetValueOrDefault(x)))) + new string('C', pool.Total - Colors.All.Sum(x => pool.Colored.GetValueOrDefault(x)));
    }

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    /// <summary>A player takes a whole turn as the engine plays it, attacking with these (again, in each combat there is). The number of combats.</summary>
    static int Plays(Game game, PlayerId player, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var who in new[] { P0, P1 }) (Of(game, who).Rest.Attacking, Of(game, who).Rest.Blocking) = (attackers, blocks);
        game.PlayTurn(player);
        return game.StepsBegunThisTurn(Step.BeginCombat);
    }

    /// <summary>The colored and colorless mana in the pool now, as symbols.</summary>
    static string Pooled(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        return string.Concat(Colors.All.Select(x => new string(ManaCost.Symbol(x)[0], pool.Colored.GetValueOrDefault(x)))) + new string('C', pool.Total - Colors.All.Sum(x => pool.Colored.GetValueOrDefault(x)));
    }

    static ObjectId Token(Game game, PlayerId? of = null, string name = "Tok", string cost = "", int power = 1, int toughness = 1) => Put(game, Body(name, power, toughness, "Goblin", cost) with { IsToken = true }, of ?? P0);

    /// <summary>The names of a player's permanents.</summary>
    static string Board(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    static string ExileOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Exile.Select(x => game.State.Object(x).Card.Name).Order());

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0) && x.EffectOf is not null);

    /// <summary>The last defense counter is gone: the siege is defeated.</summary>
    static void Defeat(Game game, ObjectId siege) => Count(game, siege, "defense", -Counters(game, siege, "defense"));

    /// <summary>What is on the stack once all that triggered has been put there.</summary>
    static int Waiting(Game game)
    {
        game.CheckStateAndTriggers();
        return game.State.Stack.Count;
    }

    static string Topmost(Game game, PlayerId? of = null) => game.State.Object(game.State.Player(of ?? P0).Library[0]).Card.Name;

    /// <summary>The names every choice of objects has offered so far, one list a choice.</summary>
    static List<string> Offers(Game game, PlayerId? who = null) => [.. Of(game, who).Asked.OfType<ChooseTargets>().Select(x => string.Join(",", x.Candidates.Select(y => Name(game.State, y)).Order()))];

    static CardDefinition Legend(string name, string cost, int power = 2, int toughness = 2, string type = "Bear") => Body(name, power, toughness, type, cost) with { Supertypes = ["Legendary"] };

    /// <summary>Opens a locked door of a room for exactly this mana.</summary>
    static void Unlock(Game game, ObjectId room, string mana)
    {
        bool Open(string pool)
        {
            Pool(game, pool);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<UnlockDoor>().Any(x => x.Room == room);
        }
        foreach (var less in TooLittle(mana)) Assert.False(Open(less), $"opens for {less}");
        Assert.True(Open(mana), "can't be unlocked");
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().Single(x => x.Room == room), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
    }

    /// <summary>The next roll of a die with so many sides shows this number.</summary>
    static void Roll(Game game, int number, int sides)
    {
        while (game.Rng.Copy().Next(1, sides + 1) != number) game.Rng.Next(1, sides + 1);
    }

    [Theory]
    [InlineData(true, "20:15")]
    [InlineData(false, "20:17")]
    public void Donna_Noble_passes_on_damage_to_her_and_to_the_creature_she_is_paired_with(bool pair, string lives)
    {
        var game = Start(new Do("Mine|P1", yes: pair));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        var it = Play(game, "Donna Noble", "{3}{R}");
        Hit(game, foe, it, 3);
        Hit(game, foe, mine, 2);
        Hit(game, foe, other, 1);
        Hit(game, it, foe, 1);
        Assert.Equal((lives, "Battlefield,Graveyard"), (Lives(game), Zones(game, it, mine)));
        Hit(game, foe, it, 1);
        Assert.Equal((Life(game, P1), Zone.Graveyard), (pair ? 14 : 16, In(game, it)));
    }

    [Fact]
    public void Restricted_Office_destroys_the_strong_as_it_opens_and_Lecture_Hall_then_guards_your_other_permanents()
    {
        var game = Start();
        var (big, small, foe, weak) = (Mine(game, 3, 1), Mine(game, 2, 5, "Small"), Foe(game, 4, 4), Foe(game, 2, 2, "Weak"));
        var it = Play(game, "Restricted Office // Lecture Hall", "{2}{W}{W}");
        Assert.Equal("Graveyard,Battlefield,Graveyard,Battlefield", Zones(game, big, small, foe, weak));
        var late = Foe(game, 5, 5, "Late");
        Assert.False(Has(game, small, "Hexproof"));
        Unlock(game, it, "{5}{U}{U}");
        Assert.Equal((true, false, false, Zone.Battlefield), (Has(game, small, "Hexproof"), Has(game, it, "Hexproof"), Has(game, late, "Hexproof"), In(game, late)));
        Turn(game, P1);
        Of(game, P1).Picks["target"] = "Small|Late";
        Cast(game, "Shock", P1);
        Assert.Equal((0, 2), (Damage(game, small), Damage(game, late)));
    }

    [Fact]
    public void Lecture_Hall_cast_first_destroys_nothing_until_Restricted_Office_is_unlocked()
    {
        var game = Start();
        var (big, foe) = (Mine(game, 3, 1), Foe(game, 4, 4));
        var it = Back(game, "Restricted Office // Lecture Hall", "{5}{U}{U}");
        Assert.Equal(("Battlefield,Battlefield", true), (Zones(game, big, foe), Has(game, big, "Hexproof")));
        Unlock(game, it, "{2}{W}{W}");
        Assert.Equal("Graveyard,Graveyard", Zones(game, big, foe));
    }

    [Theory]
    [InlineData("3", false, 0)]
    [InlineData("3 4", false, 1)]
    [InlineData("4 5", false, 1)]
    [InlineData("4", true, 0)]
    public void Bitter_Work_draws_once_for_an_attack_on_a_player_with_a_creature_of_power_4(string powers, bool walker, int drawn)
    {
        var game = Start();
        Play(game, "Bitter Work", "{1}{R}{G}");
        var mine = powers.Split(' ').Select(x => Mine(game, int.Parse(x), 4)).ToArray();
        if (walker)
        {
            var jace = Put(game, Thing("Walker", "{3}", "Planeswalker"), P1);
            Count(game, jace, "loyalty", 9);
            Of(game).Says = (_, x) => x is ChooseAttackers all ? new DecisionResponse(Attacks: [.. all.LegalAttacks.Where(y => y.Defender.Object == jace)]) : null;
        }
        Declare(game, mine);
        Assert.Equal((mine.Length, drawn), (game.State.Battlefield.Count(x => x.Attacking), Hand(game)));
    }

    [Fact]
    public void Bitter_Work_bends_the_earth_once_and_in_your_turn_only()
    {
        var game = Start(new Do("Island"));
        var (it, land) = (Put(game, "Bitter Work"), Put(game, "Island"));
        Turn(game, P1);
        Assert.False(Offered(game, it, "{4}"));
        Turn(game, P0);
        Tire(game, land);
        Pay(game, it, "{4}", "earthbend");
        Assert.Equal(("4/4 Colorless Creature Land Island", true, 4, "U"), (Looks(game, land), Has(game, land, "Haste"), Counters(game, land), TapsFor(game, land)));
        Turn(game, P0);
        Assert.False(Offered(game, it, "{4}"));
        game.Emit(new Untapped(land));
        Dies(game, land);
        Assert.Equal((1, "T", false), (On(game, "Island"), Turned(game, game.State.Battlefield.Single(x => x.Card.Name == "Island").Id), Now(game, game.State.Battlefield.Single(x => x.Card.Name == "Island").Id).IsCreature));
    }

    [Fact]
    public void Share_the_Spoils_lets_each_player_play_one_exiled_card_in_their_turn_for_any_mana_and_replaces_it()
    {
        var game = Start();
        var mine = new[] { Creature("Elk", cost: "{2}{G}"), Cards.Basic("Forest"), Creature("Ox") }.Select(x => Top(game, x)).ToArray();
        var theirs = new[] { Creature("Cow", cost: "{1}{W}"), Creature("Yak", cost: "{1}{W}"), Trick("{U}", "Instant", "Rune") }.Select(x => Top(game, x, P1)).ToArray();
        var it = Play(game, "Share the Spoils", "{1}{R}");
        Assert.Equal(("Ox", "Rune"), (ExileOf(game), ExileOf(game, P1)));
        Assert.Equal((false, true, true), (For(game, mine[2], "{R}"), For(game, mine[2], "{R}{R}"), For(game, theirs[2], "{B}")));
        As(game, mine[2], "{R}{R}");
        Assert.Equal(("Battlefield", "Forest", "Rune"), (Zones(game, mine[2]), ExileOf(game), ExileOf(game, P1)));
        Assert.Equal((false, false), (For(game, theirs[2], "{U}"), CanCast(game, mine[1])));
        Turn(game, P1);
        Assert.Equal((false, true), (For(game, theirs[2], "{U}"), For(game, theirs[2], "{R}", by: P1)));
        As(game, theirs[2], "{R}", by: P1);
        Assert.Equal((Zone.Graveyard, "Forest", "Yak"), (In(game, theirs[2]), ExileOf(game), ExileOf(game, P1)));
        Turn(game, P0);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == mine[1]), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, "Elk", false), (In(game, mine[1]), ExileOf(game), CanCast(game, mine[0])));
        Dies(game, it);
        Turn(game, P0);
        Assert.False(CanCast(game, mine[0]));
    }

    [Fact]
    public void Savior_of_Ollenbock_exiles_from_battlefield_and_graveyard_as_it_trains_until_it_leaves()
    {
        var game = Start(new Do("Foe|Dead"));
        var (big, small, foe, dead) = (Mine(game, 3, 3), Mine(game, 1, 1, "Small"), Foe(game), Grave(game, Creature("Dead"), P1));
        var it = Play(game, "Savior of Ollenbock", "{1}{W}{W}");
        Grave(game, "Forest", P1);
        Fight(game, [it, small]);
        Assert.Equal((0, "Battlefield,Graveyard"), (Counters(game, it), Zones(game, foe, dead)));
        Turn(game, P0, Step.Untap);
        Fight(game, [it, big]);
        Assert.Equal((1, "Exile,Graveyard", "Dead,Foe,Mine,Small"), (Counters(game, it), Zones(game, foe, dead), Offer(game)));
        Turn(game, P0, Step.Untap);
        Fight(game, [it, big]);
        Assert.Equal((2, "Exile,Exile"), (Counters(game, it), Zones(game, foe, dead)));
        Dies(game, it);
        Assert.Equal(("Battlefield,Battlefield", P1, P1), (Zones(game, foe, dead), Whose(game, foe), Whose(game, dead)));
    }

    [Theory]
    [InlineData("Foe", 3)]
    [InlineData("none", 0)]
    public void Tri_Sentinel_shoots_up_to_one_creature_of_the_opponent_when_cast_and_when_unearthed(string wants, int damage)
    {
        var game = Start(new Do(wants, few: true));
        var (foe, other, mine) = (Foe(game, 1, 9), Foe(game, 1, 9, "Other"), Mine(game, 1, 9));
        if (wants == "none") Of(game).Picks["target"] = "";
        var it = Play(game, "Tri-Sentinel, Act of Vengeance", "{7}");
        Assert.Equal(($"{damage},0,0", "Foe,Other"), (string.Join(",", new[] { foe, other, mine }.Select(x => Damage(game, x))), Offer(game)));
        Assert.Equal("Flying,Menace,Trample", All(game, it, "Flying", "Menace", "Trample"));
        Dies(game, it);
        Pay(game, it, "{7}", "unearth");
        Assert.Equal((2 * damage, true), (Damage(game, foe), Has(game, it, "Haste")));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData("Foe", "TUU")]
    [InlineData("", "UUU")]
    public void Hammers_of_Moradin_taps_up_to_one_creature_of_the_defending_player(string wants, string turned)
    {
        var game = Start();
        var (foe, other, mine) = (Foe(game), Foe(game, name: "Other"), Mine(game));
        Say(game, "target", wants);
        var it = Play(game, "Hammers of Moradin", "{2}{W}");
        Declare(game, it);
        Assert.Equal((turned, "Foe,Other", ""), (Turned(game, foe, other, mine), Offer(game), Made(game)));
        Assert.Equal(wants == "" ? "Foe" : "", Blocks(game, (foe, it)));
    }

    [Fact]
    public void Lonis_Genetics_Expert_investigates_once_for_each_counter_it_gets()
    {
        var game = Start(new Do("Ally"));
        var it = As(game, "Lonis, Genetics Expert", "{1}{G}{U}");
        Come(game, Body("Tiny", 1, 1));
        Assert.Equal((0, 0), (Counters(game, it), Tokens(game).Count));
        var ally = Come(game, Body("Ally", 2, 2));
        Assert.Equal((1, 1), (Counters(game, it), On(game, "Clue")));
        Count(game, it, "+1/+1", 3);
        Assert.Equal(4, On(game, "Clue"));
        Count(game, it, "charge", 2);
        Count(game, ally, "+1/+1", 2);
        Assert.Equal(4, On(game, "Clue"));
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal((3, 1, 3, 4, "Ally,Tiny"), (On(game, "Clue"), Hand(game), Counters(game, ally), Counters(game, it), Offer(game)));
    }

    [Theory]
    [InlineData(3, "5/7 CumulativeUpkeep,Flying", 3)]
    [InlineData(2, "gone", 0)]
    public void Herald_of_Leshrac_takes_a_land_for_each_age_counter_and_gives_them_back(int lands, string at, int held)
    {
        var game = Start();
        for (var i = 0; i < lands; i++) Put(game, "Island", P1);
        Tire(game, Put(game, "Forest"));
        var it = Play(game, "Herald of Leshrac", "{6}{B}");
        Assert.Equal("2/4 CumulativeUpkeep,Flying", Is(game, it));
        Begin(game, Step.Upkeep);
        Assert.Equal(("3/5 CumulativeUpkeep,Flying", 1, lands - 1), (Is(game, it), On(game, "Island"), On(game, "Island", P1)));
        Begin(game, Step.Upkeep);
        Assert.Equal((at, held), (In(game, it) == Zone.Battlefield ? Is(game, it) : "gone", On(game, "Island")));
        if (held > 0) Dies(game, it);
        Assert.Equal((0, lands, 1), (On(game, "Island"), On(game, "Island", P1), On(game, "Forest")));
    }

    [Theory]
    [InlineData("Dead", 24)]
    [InlineData("Mine", 22)]
    public void Jade_Seedstones_strengthens_three_times_and_Jadeheart_Attendant_heals_for_what_was_exiled(string material, int life)
    {
        var game = Start();
        var (mine, also) = (Mine(game), Mine(game, name: "Also"));
        var it = Play(game, "Jade Seedstones // Jadeheart Attendant", "{3}{G}");
        Assert.Equal((3, true), (Counters(game, mine) + Counters(game, also), Counters(game, mine) > 0 && Counters(game, also) > 0));
        var dead = Grave(game, Creature("Dead", cost: "{3}{G}"));
        Say(game, "", material);
        Pay(game, it, "{5}{G}{G}", "craft");
        Assert.Equal((life, "7/7 Green Artifact Creature Golem", Zone.Exile), (Life(game), Looks(game, it), In(game, material == "Dead" ? dead : mine)));
    }

    [Fact]
    public void Underwater_Tunnel_surveils_2_and_Slimy_Aquarium_manifests_dread_with_a_counter()
    {
        var game = Start(new Do("Elk"));
        Deck(game, "Ox:2 Elk:3 Forest");
        var it = Play(game, "Underwater Tunnel // Slimy Aquarium", "{U}");
        Assert.Equal(("2", ""), (Scried(game, surveil: true), Made(game)));
        var (ox, elk) = (Top(game, Creature("Ox")), Top(game, Creature("Elk")));
        Unlock(game, it, "{3}{U}");
        Assert.Equal(("3/3 Colorless Creature", true, 1, Zone.Graveyard, "2"), (Looks(game, elk), game.State.Object(elk).FaceDown, Counters(game, elk), In(game, ox), Scried(game, surveil: true)));
    }

    [Fact]
    public void Lazotep_Sliver_amasses_for_each_nontoken_sliver_that_dies_and_afflicts_who_blocks_slivers()
    {
        var game = Start();
        var (foe, mine, token, bear) = (Foe(game), Mine(game, type: "Sliver"), Put(game, Body("Tok", type: "Sliver") with { IsToken = true }, P0), Mine(game, name: "Bear"));
        var theirs = Foe(game, name: "Theirs", type: "Sliver");
        var it = Play(game, "Lazotep Sliver", "{3}{B}");
        Fight(game, [mine, bear], (foe, bear));
        Assert.Equal(18, Life(game, P1));
        Turn(game, P0, Step.Untap);
        foe = Foe(game, 0, 1);
        Fight(game, [mine], (foe, mine));
        Assert.Equal((16, ""), (Life(game, P1), string.Join(",", Made(game).Split(", ").Where(x => x.Contains("Army")))));
        foreach (var id in new[] { token, theirs, Mine(game, name: "Bear") }) Dies(game, id);
        Assert.Empty(Tokens(game));
        Dies(game, mine);
        Assert.Equal("2/2 Black Creature Army Sliver", Made(game));
        Dies(game, it);
        Assert.Equal("4/4 Black Creature Army Sliver", Made(game));
    }

    [Fact]
    public void Lazotep_Sliver_makes_an_army_of_another_kind_a_sliver_too()
    {
        var game = Start();
        var army = Put(game, Body("Horde", 1, 1, "Zombie Army") with { IsToken = true }, P0);
        Dies(game, Put(game, "Lazotep Sliver"));
        Assert.Equal(("3/3 Green Creature Army Sliver Zombie", 1), (Looks(game, army), Tokens(game).Count));
    }

    [Fact]
    public void Ticket_Booth_manifests_dread_and_Tunnel_of_Hate_gives_an_attacker_double_strike()
    {
        var game = Start(new Do("Elk|Mine"));
        var mine = Mine(game);
        var (ox, elk) = (Top(game, Creature("Ox")), Top(game, Creature("Elk")));
        var it = Play(game, "Ticket Booth // Tunnel of Hate", "{2}{R}");
        Assert.Equal(("2/2 Colorless Creature", true, Zone.Graveyard), (Looks(game, elk), game.State.Object(elk).FaceDown, In(game, ox)));
        Unlock(game, it, "{4}{R}{R}");
        Fight(game, [mine]);
        Assert.Equal((16, true), (Life(game, P1), Has(game, mine, "DoubleStrike")));
        Turn(game, P1);
        Assert.False(Has(game, mine, "DoubleStrike"));
    }

    [Fact]
    public void Dennick_Pious_Apprentice_keeps_cards_in_graveyards_from_being_targets()
    {
        var game = Start();
        var dead = Grave(game, Creature("Dead"));
        var raise = Held(game, "Raise Dead");
        Assert.True(Castable(game, raise, "{B}"));
        var it = Play(game, "Dennick, Pious Apprentice // Dennick, Pious Apparition", "{W}{U}");
        Assert.Equal((false, true, "2/3"), (Castable(game, raise, "{B}"), Has(game, it, "Lifelink"), PT(game, it)));
        Grave(game, Creature("Fallen"), P1);
        Assert.False(Castable(game, Held(game, "Raise Dead", P1), "{B}", P1));
        Dies(game, it);
        Assert.True(Castable(game, raise, "{B}"));
        Assert.Equal(Zone.Graveyard, In(game, dead));
    }

    [Fact]
    public void Dennick_Pious_Apparition_investigates_once_a_turn_for_creature_cards_put_into_graveyards()
    {
        var game = Start();
        var it = Grave(game, "Dennick, Pious Apprentice // Dennick, Pious Apparition");
        Assert.False(For(game, it, "{1}{W}{U}", "with disturb"));
        As(game, it, "{2}{W}{U}", "with disturb");
        Assert.Equal(("3/2 White Blue Creature Soldier Spirit", true), (Looks(game, it), Has(game, it, "Flying")));
        Dies(game, Token(game));
        Grave(game, "Forest");
        Settle(game);
        Assert.Equal(0, On(game, "Clue"));
        Grave(game, Creature("Ox"), P1);
        Settle(game);
        Assert.Equal(1, On(game, "Clue"));
        Dies(game, Mine(game));
        Assert.Equal(1, On(game, "Clue"));
        Turn(game, P1);
        Dies(game, Foe(game));
        Assert.Equal(2, On(game, "Clue"));
        Turn(game, P0);
        Dies(game, it);
        Assert.Equal((Zone.Exile, 2), (In(game, it), On(game, "Clue")));
    }

    [Fact]
    public void Fall_of_Cair_Andros_amasses_orcs_for_excess_damage_outside_combat_to_their_creatures()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine, blocker, wall) = (Foe(game), Mine(game, 5, 5), Foe(game, 1, 1, "Blocker"), Foe(game, 1, 9, "Wall"));
        var it = Play(game, "Fall of Cair Andros", "{2}{R}");
        Fight(game, [mine], (blocker, mine));
        Hit(game, wall, mine, 9);
        Hit(game, mine, wall, 7);
        Assert.Equal(("Graveyard,Graveyard,Battlefield", ""), (Zones(game, blocker, mine, wall), Made(game)));
        Pay(game, it, "{7}{R}", "7 damage");
        Assert.Equal((Zone.Graveyard, "5/5 Black Creature Army Orc"), (In(game, foe), Made(game)));
        Hit(game, it, wall, 3);
        Assert.Equal("6/6 Black Creature Army Orc", Made(game));
    }

    [Fact]
    public void The_Mycotyrant_makes_a_fungus_for_each_time_you_descended()
    {
        var game = Start();
        var it = Play(game, "The Mycotyrant", "{1}{B}{G}");
        Assert.Equal("1/1 Trample", Is(game, it));
        Mine(game, type: "Saproling Fungus");
        Mine(game, name: "Bear");
        Foe(game, type: "Fungus");
        Assert.Equal("2/2", PT(game, it));
        Begin(game, Step.End);
        Assert.Equal("", Made(game));
        Turn(game, P0);
        Grave(game, Creature("Ox"));
        Grave(game, "Forest");
        Grave(game, Trick());
        Dies(game, Token(game));
        Dies(game, Foe(game));
        Begin(game, Step.End);
        Assert.Equal(("1/1 Black Creature Fungus, 1/1 Black Creature Fungus", "4/4"), (Made(game), PT(game, it)));
        Turn(game, P1);
        Grave(game, Creature("Ox"));
        Begin(game, Step.End, P1);
        Assert.Equal(2, Tokens(game).Count);
        Turn(game, P1);
        var foe = Foe(game);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (Tokens(game)[0].Id, foe)));
    }

    [Theory]
    [InlineData(7, 23, 3)]
    [InlineData(4, 20, 0)]
    [InlineData(2, 20, 0)]
    public void The_Archimandrite_gains_life_for_a_full_hand_and_so_strengthens_advisors_artificers_and_monks(int cards, int life, int more)
    {
        var game = Start();
        var it = Play(game, "The Archimandrite", "{2}{U}{R}{W}");
        ObjectId[] all = [it, Mine(game, type: "Monk"), Mine(game, type: "Artificer"), Mine(game), Foe(game, type: "Monk")];
        for (var i = 0; i < cards; i++) Junk(game);
        Begin(game, Step.Upkeep);
        var vigilant = more > 0 ? " Vigilance" : "";
        Assert.Equal((life, $"{more}/5{vigilant}; {2 + more}/2{vigilant}; {2 + more}/2{vigilant}; 2/2; 2/2"), (Life(game), Is(game, all)));
        Turn(game, P1);
        Assert.Equal("0/5; 2/2; 2/2; 2/2; 2/2", Is(game, all));
        Turn(game, P0);
        Pay(game, it, "", "draw a card");
        Assert.Equal((cards + 1, "TTTUU"), (Hand(game), Turned(game, all)));
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Mogiss_Marauder_frightens_as_many_as_your_devotion_to_black()
    {
        var game = Start(new Do("A|B|C|D"));
        ObjectId[] all = [.. "ABCD".Select(x => Mine(game, name: x.ToString()))];
        Charm(game, cost: "{B}{B}");
        Charm(game, P1, cost: "{B}{B}");
        Play(game, "Mogis's Marauder", "{2}{B}");
        Assert.Equal("2/2 Haste,Intimidate; 2/2 Haste,Intimidate; 2/2 Haste,Intimidate; 2/2", string.Join("; ", all.Select(x => string.Join(" ", PT(game, x), string.Join(",", Now(game, x).Keywords.Order())).Trim())));
        Assert.Equal((0, 3), (Of(game).Asked.OfType<ChooseTargets>().Last().Min, Of(game).Asked.OfType<ChooseTargets>().Last().Max));
        Turn(game, P1);
        Assert.Equal("2/2; 2/2; 2/2; 2/2", Is(game, all));
    }

    [Theory]
    [InlineData(2, 3, 1)]
    [InlineData(2, 4, 2)]
    [InlineData(14, 11, 1)]
    [InlineData(14, 12, 2)]
    public void Sword_of_Hours_doubles_the_counters_if_the_die_shows_more_than_the_damage_or_12(int power, int roll, int counters)
    {
        var game = Start();
        var mine = Mine(game, power, 20);
        var it = Play(game, "Sword of Hours", "{2}");
        Pay(game, it, "{2}", "equip");
        Declare(game, mine);
        Assert.Equal(1, Counters(game, mine));
        Blocks(game);
        Roll(game, roll, 12);
        Strike(game);
        Assert.Equal((20 - power - 1, counters), (Life(game, P1), Counters(game, mine)));
    }

    [Fact]
    public void Smoky_Lounge_pays_for_rooms_and_doors_and_Misty_Salon_counts_the_open_doors()
    {
        var game = Start();
        var it = Play(game, "Smoky Lounge // Misty Salon", "{2}{R}");
        var (booth, trick) = (Held(game, "Ticket Booth // Tunnel of Hate"), Held(game, Trick("{R}")));
        bool Can(ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);
        int Bound() => game.P0().RestrictedList.Sum(x => x.Amount);
        Turn(game, P0);
        Settle(game);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal((2, false, false), (Bound(), Can(trick), Can(booth)));
        game.Emit(new ManaAdded(P0, null, 2));
        Assert.Equal((false, true), (Can(trick), Can(booth)));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == booth && x.Alternative == -1), P0);
        Settle(game);
        game.Emit(new PoolEmptied(P0));
        Begin(game, Step.Main2);
        Assert.Equal(0, Bound());
        Turn(game, P1);
        Settle(game);
        Assert.Equal(0, Bound());
        Turn(game, P0);
        Settle(game);
        game.Emit(new ManaAdded(P0, null, 4));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().Single(x => x.Room == booth), P0);
        Settle(game);
        Assert.Equal(0, Bound());
        Put(game, "Ticket Booth // Tunnel of Hate", P1);
        Unlock(game, it, "{3}{U}");
        Assert.Contains("4/4 Blue Creature Spirit", Made(game));
        Assert.True(Has(game, Tokens(game).Single(x => x.Card.Subtypes.Contains("Spirit")).Id, "Flying"));
    }

    [Fact]
    public void Corruption_of_Towashi_draws_once_a_turn_for_what_transforms_or_enters_transformed()
    {
        var game = Start();
        Play(game, "Corruption of Towashi", "{4}{U}");
        var egg = Tokens(game).Single().Id;
        Assert.Equal((4, 0), (Counters(game, egg), Hand(game)));
        Say(game, "draw", "no");
        Pay(game, egg, "{2}");
        Assert.Equal(("4/4 Colorless Artifact Creature Phyrexian", 0), (Looks(game, egg), Hand(game)));
        Say(game, "draw", "yes");
        As(game, Grave(game, "Dennick, Pious Apprentice // Dennick, Pious Apparition"), "{2}{W}{U}", "with disturb");
        Assert.Equal(1, Hand(game));
        game.Emit(new PriorityGiven(P0));
        As(game, Grave(game, "Baithook Angler // Hook-Haunt Drifter"), "{1}{U}", "with disturb");
        Assert.Equal(1, Hand(game));
        Turn(game, P0);
        As(game, Grave(game, "Baithook Angler // Hook-Haunt Drifter"), "{1}{U}", "with disturb");
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData(true, 22, 23)]
    [InlineData(false, 20, 21)]
    public void Earth_Kingdom_General_heals_for_the_counters_you_put_once_a_turn(bool first, int then, int later)
    {
        var game = Start(new Do("Island"));
        var (land, foe) = (Put(game, "Island"), Foe(game));
        Tire(game, land);
        Say(game, "life", first ? "yes" : "no");
        Play(game, "Earth Kingdom General", "{3}{G}");
        Assert.Equal((then, 2, "2/2 Colorless Creature Land Island"), (Life(game), Counters(game, land), Looks(game, land)));
        Say(game, "life", "yes");
        Say(game, "target", "Foe");
        Cast(game, "Battlegrowth");
        Assert.Equal((first ? 22 : 21, 1), (Life(game), Counters(game, foe)));
        if (!first) return;
        Turn(game, P1);
        Cast(game, "Battlegrowth", P1);
        Assert.Equal(22, Life(game));
        Cast(game, "Battlegrowth");
        Assert.Equal(later, Life(game));
    }

    [Fact]
    public void Impulsivity_casts_an_instant_from_any_graveyard_for_nothing_and_exiles_it()
    {
        var game = Start(new Do("Lightning Bolt|Shock|P1"));
        var (bolt, shock) = (Grave(game, "Lightning Bolt", P1), Grave(game, "Shock"));
        Grave(game, Creature("Dead"));
        var it = Play(game, "Impulsivity", "{6}{R}");
        Assert.Equal(("20:17", "Exile,Graveyard", "7/5"), (Lives(game), Zones(game, bolt, shock), PT(game, it)));
        Dies(game, it);
        Pay(game, it, "{7}{R}{R}", "encore");
        var token = Tokens(game).Single().Id;
        Assert.Equal(("20:15", "Exile,Exile", "7/5 Encore,Haste"), (Lives(game), Zones(game, shock, it), Is(game, token)));
        All(game);
        Fight(game, []);
        Assert.Equal("20:8", Lives(game));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Impulsivity_may_leave_the_card_where_it_is()
    {
        var game = Start(new Do(yes: false));
        var bolt = Grave(game, "Lightning Bolt", P1);
        Play(game, "Impulsivity", "{6}{R}");
        Assert.Equal(("20:20", Zone.Graveyard), (Lives(game), In(game, bolt)));
    }

    [Theory]
    [InlineData(true, false, 20, "TT", "CC")]
    [InlineData(false, false, 18, "UU", "")]
    [InlineData(true, true, 20, "UU", "")]
    public void Pygmy_Hippo_unblocked_drains_the_lands_of_the_defending_player_for_your_next_main_phase(bool yes, bool blocked, int life, string turned, string pool)
    {
        var game = Start(new Do(yes: yes));
        ObjectId[] lands = [Put(game, "Plains", P1), Put(game, "Island", P1)];
        var (mine, foe) = (Put(game, "Plains"), Foe(game, 0, 4));
        var it = Play(game, "Pygmy Hippo", "{G}{U}");
        Declare(game, it);
        Blocks(game, blocked ? [(foe, it)] : []);
        Assert.Equal((turned, "U", 0), (Turned(game, lands), Turned(game, mine), game.State.Player(P1).Pool.Total));
        Strike(game);
        Assert.Equal((life, ""), (Life(game, P1), Pooled(game)));
        Begin(game, Step.Main2);
        Assert.Equal(pool, Pooled(game));
        Turn(game, P0);
        Begin(game, Step.Main1);
        Assert.Equal("", Pooled(game));
    }

    [Fact]
    public void Hibernations_End_fetches_a_creature_for_its_age_each_time_its_upkeep_is_paid()
    {
        var game = Start();
        var (ox, elk, rune) = (Top(game, Creature("Ox", cost: "{G}")), Top(game, Creature("Elk", cost: "{1}{G}")), Top(game, Trick("{1}")));
        var it = Play(game, "Hibernation's End", "{4}{G}");
        ObjectId[] lands = [Put(game, "Forest"), Put(game, "Forest")];
        Begin(game, Step.Upkeep);
        Assert.Equal(("Battlefield,Library,Library", "Ox", true), (Zones(game, ox, elk, rune), Offer(game), Shuffled(game)));
        foreach (var land in lands) game.Emit(new Untapped(land));
        Begin(game, Step.Upkeep);
        Assert.Equal(("Battlefield,Battlefield", 2, "TT"), (Zones(game, ox, elk), Counters(game, it, "age"), Turned(game, lands)));
        Top(game, Creature("Yak", cost: "{2}{G}"));
        game.Emit(new Untapped(lands[0]));
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, 0), (In(game, it), On(game, "Yak")));
    }

    [Theory]
    [InlineData(true, true, 13, "P1")]
    [InlineData(true, false, 18, "P0")]
    [InlineData(false, true, 18, "P0")]
    public void Tahngarth_First_Mate_tapped_may_join_an_attack_on_you_until_the_end_of_combat(bool tapped, bool yes, int life, string holder)
    {
        var game = Start(new Do(yes: yes));
        var foe = Foe(game);
        var it = Play(game, "Tahngarth, First Mate", "{2}{R}{G}");
        Turn(game, P1);
        if (tapped) Tire(game, it);
        Declare(game, foe);
        Assert.Equal(holder == "P1" ? "Foe,Tahngarth, First Mate" : "Foe", Declared(game));
        Assert.Equal(holder, "P" + Whose(game, it).Value);
        Blocks(game);
        Strike(game);
        Begin(game, Step.Main2, P1);
        Assert.Equal((life, P0), (Life(game), Whose(game, it)));
    }

    static string Declared(Game game) => string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name).Order());

    [Fact]
    public void Tahngarth_First_Mate_cant_be_blocked_by_two()
    {
        var game = Start();
        var (foe, two) = (Foe(game), Foe(game, name: "Two"));
        var it = Put(game, "Tahngarth, First Mate");
        Declare(game, it);
        Blocks(game, (foe, it), (two, it));
        Assert.Equal(1, game.State.Battlefield.Count(x => x.Blocking is not null));
    }

    [Fact]
    public void Turf_War_hands_a_contested_land_to_who_deals_combat_damage()
    {
        var game = Start(new Do("Island|Swamp"), new Do("Island"));
        var (island, swamp, other) = (Put(game, "Island"), Put(game, "Swamp", P1), Put(game, "Mountain", P1));
        Tire(game, island);
        Play(game, "Turf War", "{4}{R}");
        Assert.Equal("1,1,0", Counted(game, "contested", island, swamp, other));
        Tire(game, swamp, other, island);
        var (mine, foe) = (Mine(game), Foe(game));
        Fight(game, [mine]);
        Assert.Equal((P0, P1, "UT"), (Whose(game, swamp), Whose(game, other), Turned(game, swamp, other)));
        Turn(game, P0, Step.Untap);
        Fight(game, [mine]);
        Assert.Equal(P1, Whose(game, other));
        Turn(game, P1);
        Tire(game, swamp, island);
        Fight(game, [foe]);
        Assert.Equal((P1, P0, "UT"), (Whose(game, island), Whose(game, swamp), Turned(game, island, swamp)));
    }

    [Theory]
    [InlineData("hit", "Battlefield")]
    [InlineData("miss", "Library")]
    [InlineData("later", "Library")]
    [InlineData("graveyard", "Library")]
    public void Yidris_gives_cascade_to_what_you_cast_from_your_hand_in_the_turn_it_hit(string how, string ox)
    {
        var game = Start();
        var it = Play(game, "Yidris, Maelstrom Wielder", "{U}{B}{R}{G}");
        Assert.Equal("5/4 Trample", Is(game, it));
        var cards = Deck(game, "Forest Yak:4 Ox:2 Elk:1");
        if (how != "miss") Fight(game, [it]);
        if (how == "later") Turn(game, P0);
        else Go(game, Step.Main2);
        if (how == "graveyard") As(game, Grave(game, "Think Twice"), "{2}{U}", "with flashback");
        else Spell(game, "{3}", "Sorcery");
        Assert.Equal((ox, how == "graveyard" ? "Hand" : "Library"), (Zones(game, cards[2]), Zones(game, cards[0])));
        if (how != "hit") return;
        Assert.Equal(("Elk", "Forest,Yak"), (Topmost(game), Bottoms(game, 2)));
    }

    [Fact]
    public void Sphinx_of_Forgotten_Lore_lends_flashback_for_the_cards_own_cost_until_end_of_turn()
    {
        var game = Start(new Do("Rune"));
        Turn(game, P1);
        var it = Play(game, "Sphinx of Forgotten Lore", "{2}{U}{U}");
        Assert.Equal("3/3 Flash,Flying", Is(game, it));
        Turn(game, P0);
        var (rune, other) = (Grave(game, Trick("{1}{U}", name: "Rune")), Grave(game, Trick("{1}{U}", name: "Other")));
        Grave(game, Trick("{U}", name: "Theirs"), P1);
        Grave(game, Creature("Dead"));
        Fight(game, [it]);
        Assert.Equal("Other,Rune", Offer(game));
        Go(game, Step.Main2);
        Assert.Equal((true, false, false), (For(game, rune, "{1}{U}", "with flashback"), For(game, rune, "{U}", "with flashback"), For(game, other, "{1}{U}")));
        As(game, rune, "{1}{U}", "with flashback");
        Assert.Equal(Zone.Exile, In(game, rune));
        rune = Grave(game, Trick("{1}{U}", name: "Rune"));
        Turn(game, P0, Step.Untap);
        Fight(game, [it]);
        Turn(game, P0);
        Assert.False(For(game, rune, "{1}{U}"));
    }

    [Fact]
    public void Icatian_Skirmishers_give_first_strike_to_all_that_are_banded_with_them()
    {
        var game = Start(new Do("Icatian Skirmishers|Mine"));
        var (mine, other, foe) = (Mine(game, 3, 1), Mine(game, 2, 1, "Other"), Foe(game));
        var it = Play(game, "Icatian Skirmishers", "{3}{W}");
        Assert.Equal("1/1 Banding,FirstStrike", Is(game, it));
        Declare(game, it, mine, other);
        Assert.Equal((true, false), (Has(game, mine, "FirstStrike"), Has(game, other, "FirstStrike")));
        Blocks(game, (foe, it));
        Strike(game);
        Assert.Equal(("Battlefield,Battlefield,Battlefield,Graveyard", 18), (Zones(game, it, mine, other, foe), Life(game, P1)));
        Turn(game, P1);
        Assert.False(Has(game, mine, "FirstStrike"));
    }

    [Theory]
    [InlineData("Mine|Foe", "1,1,0")]
    [InlineData("Mine", "1,0,0")]
    [InlineData("", "0,0,0")]
    public void Grand_Entryway_makes_a_glimmer_and_Elegant_Rotunda_strengthens_up_to_two(string wants, string counters)
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game), Mine(game, name: "Other")];
        Say(game, "target", wants);
        var it = Play(game, "Grand Entryway // Elegant Rotunda", "{1}{W}");
        Assert.Equal(("1/1 White Creature Enchantment Glimmer", "0,0,0"), (Made(game), Counted(game, "+1/+1", all)));
        Unlock(game, it, "{2}{W}");
        Assert.Equal((1, counters, "Foe,Glimmer,Mine,Other"), (Tokens(game).Count, Counted(game, "+1/+1", all), Offer(game)));
    }

    [Fact]
    public void Aegis_of_the_Legion_shields_the_creature_its_wearer_mentors()
    {
        var game = Start(new Do("Mine"));
        var (mine, small, big) = (Mine(game), Mine(game, name: "Small"), Mine(game, 3, 3, "Big"));
        var it = Play(game, "Aegis of the Legion", "{R}{W}");
        Pay(game, it, "{3}", "equip");
        Assert.Equal("3/3 Mentor", Is(game, mine));
        Declare(game, mine, small, big);
        Assert.Equal(("Small", "1,0,0", "1,0,0"), (Offer(game), Counted(game, "+1/+1", small, big, mine), Counted(game, "shield", small, big, mine)));
        Hit(game, big, small, 9);
        Assert.Equal((0, 0, Zone.Battlefield), (Damage(game, small), Counters(game, small, "shield"), In(game, small)));
    }

    [Fact]
    public void Aegis_of_the_Legion_gone_before_the_mentoring_shields_nobody()
    {
        var game = Start();
        var (mine, small) = (Mine(game), Mine(game, 1, 1, "Small"));
        var it = Wear(game, "Aegis of the Legion", mine);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [mine, small], new[] { mine, small }.ToImmutableDictionary(x => x, _ => TargetRef.Of(P1))));
        Before(game, () => game.MoveToZone(it, Zone.Hand));
        Assert.Equal((1, 0), (Counters(game, small), Counters(game, small, "shield")));
    }

    [Fact]
    public void Hero_of_Bretagard_grows_for_cards_exiled_from_your_hand_and_permanents_you_exile()
    {
        var game = Start(new Do("Foe"), new Do("Mine"));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Hero of Bretagard", "{2}{W}");
        As(game, "Behold the Multiverse", "{2}", "foretell");
        Assert.Equal(1, Counters(game, it));
        Cast(game, "Swords to Plowshares");
        Assert.Equal((2, Zone.Exile), (Counters(game, it), In(game, foe)));
        Cast(game, "Swords to Plowshares", P1);
        game.MoveToZone(Junk(game, P1), Zone.Exile);
        game.MoveToZone(Grave(game, Trick()), Zone.Exile);
        Settle(game);
        Assert.Equal((2, Zone.Exile), (Counters(game, it), In(game, mine)));
        Turn(game, P1);
        Declare(game, Foe(game), Foe(game));
        Say(game, "", "P1");
        Cast(game, "Settle the Wreckage");
        Assert.Equal((4, "5/5", "5/5 White Creature Human Warrior"), (Counters(game, it), PT(game, it), Looks(game, it)));
        Count(game, it, "charge", 1);
        Assert.Equal(("5/5 White Creature Angel Human Warrior", "Flying"), (Looks(game, it), All(game, it, "Flying", "Indestructible")));
        Count(game, it, "+1/+1", 5);
        Assert.Equal(("10/10 White Creature Angel God Human Warrior", "Flying,Indestructible"), (Looks(game, it), All(game, it, "Flying", "Indestructible")));
    }

    [Fact]
    public void Amy_Pond_finds_Rory_and_hurries_a_suspended_card_of_yours_by_the_damage()
    {
        var game = Start(new Do("P0|Ancestral Vision"));
        var rory = Top(game, "Rory Williams");
        Deck(game, "Forest Forest");
        var mine = As(game, "Ancestral Vision", "{U}", "suspend");
        Turn(game, P1);
        var other = As(game, "Ancestral Vision", "{U}", "suspend", P1);
        Turn(game, P0);
        var exiled = Put(game, Trick(name: "Other"), P0, Zone.Exile);
        var it = Play(game, "Amy Pond", "{2}{R}");
        Assert.Equal((Zone.Hand, true, "4,4"), (In(game, rory), Shuffled(game), Counted(game, "time", mine, other)));
        Count(game, it, "+1/+1", 1);
        Fight(game, [it]);
        Assert.Equal(("1,4", 1), (Counted(game, "time", mine, other), Hand(game)));
        Turn(game, P0, Step.Untap);
        Fight(game, [it]);
        Assert.Equal(("Graveyard,Exile,Exile", 4), (Zones(game, mine, other, exiled), Hand(game)));
    }

    [Theory]
    [InlineData("Electrolyze", "hand", "Exile")]
    [InlineData("Shock", "hand", "Graveyard")]
    [InlineData("Electrolyze", "countered", "Graveyard")]
    public void Lilah_plots_a_multicolored_spell_from_your_hand_that_resolves(string card, string how, string zone)
    {
        var game = Start(new Do("P1"), new Do(card));
        var it = Play(game, "Lilah, Undefeated Slickshot", "{1}{U}{R}");
        var cost = card == "Shock" ? "{R}" : "{1}{U}{R}";
        var spell = Held(game, card);
        As(game, spell, cost, settle: false);
        if (how == "countered")
        {
            while (game.State.Stack.Count > 1) ResolveTop(game);
            Cast(game, "Counterspell", P1, settle: false);
        }
        Settle(game);
        Assert.Equal((zone, how == "countered" ? 20 : 18, "4/4"), (Zones(game, spell), Life(game, P1), PT(game, it)));
        if (zone != "Exile") return;
        Assert.False(For(game, spell, ""));
        Turn(game, P0);
        Begin(game, Step.Upkeep);
        Assert.False(For(game, spell, ""));
        Begin(game, Step.Main1);
        As(game, spell, "");
        Assert.Equal((Zone.Graveyard, 16), (In(game, spell), Life(game, P1)));
    }

    [Theory]
    [InlineData(5, 1, true, "20:18")]
    [InlineData(5, 1, false, "18:20")]
    [InlineData(1, 5, true, "18:20")]
    [InlineData(3, 3, true, "18:20")]
    public void Psychic_Battle_lets_who_reveals_the_most_change_the_target(int mine, int theirs, bool change, string lives)
    {
        var game = Start(new Do(change ? "P1" : "P0"), new Do("P0"));
        Play(game, "Psychic Battle", "{3}{U}{U}");
        Top(game, Creature("Ox", cost: $"{{{mine}}}"));
        Top(game, Creature("Elk", cost: $"{{{theirs}}}"), P1);
        Cast(game, "Shock", P1);
        Assert.Equal((lives, 1, 1), (Lives(game), game.Log.OfType<Revealed>().Count(x => x.Objects.Any(y => game.State.Object(y).Owner == P0)), game.Log.OfType<Revealed>().Count(x => x.Objects.Any(y => game.State.Object(y).Owner == P1))));
        Spell(game, "{1}");
        Assert.Equal(1, game.Log.OfType<Revealed>().Count(x => x.Objects.Any(y => game.State.Object(y).Owner == P0)));
    }

    [Fact]
    public void Moldering_Gym_finds_a_basic_land_and_Weight_Room_manifests_dread_with_three_counters()
    {
        var game = Start(new Do("Forest|Elk"));
        var it = Play(game, "Moldering Gym // Weight Room", "{2}{G}");
        Assert.Equal((1, true, 39, true), (On(game, "Forest"), Tapped(game, game.State.Battlefield.Single(x => x.Card.Name == "Forest").Id), Library(game), Shuffled(game)));
        var (ox, elk) = (Top(game, Creature("Ox")), Top(game, Creature("Elk")));
        Unlock(game, it, "{5}{G}");
        Assert.Equal(("5/5 Colorless Creature", 3, Zone.Graveyard, 1), (Looks(game, elk), Counters(game, elk), In(game, ox), On(game, "Forest")));
    }

    [Fact]
    public void Central_Elevator_finds_a_room_with_a_name_you_have_not()
    {
        var game = Start();
        game.Emit(new ChoiceRecorded(Put(game, "Greenhouse // Rickety Gazebo"), "Doors", "Back"));
        foreach (var room in new[] { "Central Elevator // Promising Stairs", "Greenhouse // Rickety Gazebo", "Ticket Booth // Tunnel of Hate", "Glimmerburst" }) Top(game, room);
        Play(game, "Central Elevator // Promising Stairs", "{3}{U}");
        Assert.Equal(("Ticket Booth // Tunnel of Hate", "Ticket Booth // Tunnel of Hate", true), (Offer(game), HandOf(game), Shuffled(game)));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Promising_Stairs_surveils_and_wins_with_eight_names_of_open_doors(int rooms, bool wins)
    {
        var game = Start();
        var it = Back(game, "Central Elevator // Promising Stairs", "{2}{U}");
        foreach (var room in new[] { "Charred Foyer // Warped Space", "Experimental Lab // Staff Room", "Polluted Cistern // Dim Oubliette" }.Take(rooms - 1))
            game.Emit(new ChoiceRecorded(Put(game, room), "Doors", "Both"));
        Put(game, "Ticket Booth // Tunnel of Hate");
        game.Emit(new ChoiceRecorded(Put(game, "Ticket Booth // Tunnel of Hate", P1), "Doors", "Both"));
        Begin(game, Step.Upkeep);
        Assert.Equal((false, "1"), (game.State.Over, Scried(game, surveil: true)));
        Begin(game, Step.Main1);
        Unlock(game, it, "{3}{U}");
        Begin(game, Step.Upkeep);
        Assert.Equal((wins, "1,1"), (game.State.Winner == P0, Scried(game, surveil: true)));
    }

    [Theory]
    [InlineData("{10}", null, "8/8 Colorless Creature Land Island Treefolk")]
    [InlineData("{2}{G}{G}", "as a prototype", "3/3 Colorless Creature Land Island Treefolk")]
    [InlineData("put", null, "Colorless Land Island")]
    public void Woodcaller_Automaton_cast_wakes_a_land_as_strong_as_itself(string mana, string way, string looks)
    {
        var game = Start(new Do("Island"));
        var (land, other) = (Put(game, "Island"), Put(game, "Swamp"));
        Put(game, "Mountain", P1);
        Tire(game, land, other);
        var it = mana == "put" ? Enter(game, "Woodcaller Automaton") : way is null ? Play(game, "Woodcaller Automaton", mana) : Way(game, "Woodcaller Automaton", mana, way);
        Assert.Equal((looks, mana == "put" ? "TT" : "UT", mana != "put"), (Looks(game, land), Turned(game, land, other), Has(game, land, "Haste")));
        Assert.Equal(way is null ? "8/8 Colorless Artifact Creature Construct" : "3/3 Green Artifact Creature Construct", Looks(game, it));
        Count(game, it, "+1/+1", 1);
        Turn(game, P1);
        Assert.Equal(looks, Looks(game, land));
    }

    [Theory]
    [InlineData("damage", 18, 0)]
    [InlineData("draw", 20, 1)]
    public void Missy_raises_the_dead_as_cybermen_and_the_opponent_picks_their_villainous_choice(string choice, int life, int drawn)
    {
        var game = Start();
        var (foe, golem) = (Foe(game), Put(game, Golem(), P1));
        var mine = Mine(game);
        var it = Play(game, "Missy", "{3}{U}{B}{R}");
        foreach (var id in new[] { foe, golem, mine, Token(game, P1) }) Dies(game, id);
        Assert.Equal(("2/2 Colorless Artifact Creature Cyberman", "2/2 Colorless Artifact Creature Cyberman", Zone.Graveyard), (Looks(game, foe), Looks(game, mine), In(game, golem)));
        Assert.Equal((P0, "TT", true, 3), (Whose(game, foe), Turned(game, foe, mine), game.State.Object(foe).FaceDown, game.State.Battlefield.Count()));
        Of(game, P1).Says = (_, x) => x is ChooseOne one ? DecisionResponse.Choose(one.Options.FindIndex(y => y.Contains(choice, StringComparison.OrdinalIgnoreCase))) : null;
        Begin(game, Step.End, P1);
        Assert.Equal((20, 0), (Life(game, P1), Hand(game)));
        Begin(game, Step.End);
        Assert.Equal((life, drawn, 1), (Life(game, P1), Hand(game), Of(game, P1).Asked.OfType<ChooseOne>().Count()));
        Dies(game, foe);
        Assert.Equal((Zone.Graveyard, P1), (In(game, foe), game.State.Object(foe).Owner));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Relic", "1/1 Colorless Artifact Creature Spirit")]
    [InlineData("Bear", "1/1 Green Creature Bear Spirit")]
    [InlineData("Charm", "1/1 White Creature Enchantment Spirit")]
    public void Excava_returns_a_small_permanent_card_as_a_flying_spirit_with_a_finality_counter(string wants, string looks)
    {
        var game = Start(new Do(wants));
        var cards = new[] { Thing("Relic", "{3}", "Artifact"), Creature("Bear", 5, 5), Thing("Charm", "{1}{W}", "Enchantment"), Thing("Big", "{4}", "Artifact"), Trick("{1}"), Cards.Basic("Forest"), Named("Rancor") }.ToDictionary(x => x.Name, x => Grave(game, x));
        Grave(game, Creature("Theirs"), P1);
        var it = Play(game, "Excava, the Risen Past", "{2}{R}{W}");
        Assert.Equal("3/3 Flying,Haste", Is(game, it));
        Declare(game, it);
        Assert.Equal(("Bear,Charm,Relic", looks, 1, "Flying"), (Offer(game), Looks(game, cards[wants]), Counters(game, cards[wants], "finality"), Kw(game, cards[wants])));
        Dies(game, cards[wants]);
        Assert.Equal(Zone.Exile, In(game, cards[wants]));
    }

    [Theory]
    [InlineData("Shuko", true, 2)]
    [InlineData("", true, 1)]
    [InlineData("Shuko", false, 1)]
    [InlineData("", false, 0)]
    public void Shagrat_takes_an_equipment_and_amasses_orcs_for_each_on_it(string wants, bool armed, int orcs)
    {
        var game = Start();
        Say(game, "target", wants);
        var it = Play(game, "Shagrat, Loot Bearer", "{2}{B}{R}");
        if (armed) Wear(game, "Bonesplitter", it);
        var shuko = Put(game, "Shuko", P1);
        Stone(game);
        Declare(game, it);
        Assert.Equal((wants == "" ? null : it, P1, armed ? "Bonesplitter,Shuko" : "Shuko"), (game.State.Object(shuko).AttachedTo, Whose(game, shuko), Offer(game)));
        Assert.Equal(orcs == 0 ? "" : $"{orcs}/{orcs} Black Creature Army Orc", Made(game));
    }

    [Fact]
    public void Cryptic_Coat_cloaks_the_top_card_and_dresses_it()
    {
        var game = Start();
        var (ox, foe) = (Top(game, Creature("Ox", 5, 5)), Foe(game));
        Mine(game);
        var it = Play(game, "Cryptic Coat", "{2}{U}");
        Assert.Equal((ox, "3/2 Colorless Creature", true, true), (game.State.Object(it).AttachedTo.Value, Looks(game, ox), game.State.Object(ox).FaceDown, Now(game, ox).Keywords.Any(x => x.StartsWith("Ward"))));
        Declare(game, ox);
        Assert.Equal("", Blocks(game, (foe, ox)));
        Strike(game);
        Assert.Equal(17, Life(game, P1));
        Turn(game, P0);
        Pay(game, it, "{1}{U}", "return");
        Assert.Equal((Zone.Hand, "2/2"), (In(game, it), PT(game, ox)));
    }

    [Theory]
    [InlineData("Elk|Forest", "Elk,Forest")]
    [InlineData("Elk", "Elk")]
    [InlineData("", "")]
    public void Greenhouse_makes_lands_tap_for_any_color_and_Rickety_Gazebo_returns_up_to_two_permanent_cards(string wants, string hand)
    {
        var game = Start();
        var (land, theirs) = (Put(game, "Island"), Put(game, "Island", P1));
        Tire(game, land);
        var it = Play(game, "Greenhouse // Rickety Gazebo", "{2}{G}");
        Assert.Equal(("BGRUW", "U"), (TapsFor(game, land), TapsFor(game, theirs)));
        Tire(game, land);
        Deck(game, "Ox:2 Rune:1:Instant Forest Elk:3 Deep:1");
        Say(game, "", wants);
        Unlock(game, it, "{3}{G}");
        Assert.Equal((hand, "Elk,Forest,Ox", 4 - (hand == "" ? 0 : hand.Split(',').Length), "Deep"), (HandOf(game), Offer(game), game.P0().Graveyard.Count, Topmost(game)));
    }

    [Theory]
    [InlineData(3, 2, "3,0", "Battlefield,Graveyard")]
    [InlineData(0, 3, "0,0", "Graveyard,Battlefield")]
    [InlineData(2, 0, "2,0", "Graveyard,Graveyard")]
    public void Betor_turns_life_gained_into_counters_and_life_lost_into_a_creature(int gained, int lost, string counters, string zones)
    {
        var game = Start(new Do("Mine|Elk|Ox"));
        var it = Play(game, "Betor, Ancestor's Voice", "{2}{W}{B}{G}");
        Assert.Equal("3/5 Flying,Lifelink", Is(game, it));
        var (mine, foe) = (Mine(game), Foe(game));
        var (ox, elk) = (Grave(game, Creature("Ox", cost: "{2}")), Grave(game, Creature("Elk", cost: "{3}")));
        Gain(game, gained);
        Gain(game, -lost);
        Begin(game, Step.End, P1);
        Assert.Equal(0, Counters(game, mine));
        Begin(game, Step.End);
        Assert.Equal((counters, zones), (Counted(game, "+1/+1", mine, foe), Zones(game, ox, elk)));
    }

    [Theory]
    [InlineData("Elk")]
    [InlineData("Zero")]
    public void Gyruda_mills_four_from_each_and_takes_an_even_creature_of_either(string wants)
    {
        var game = Start(new Do(wants));
        Deck(game, "Ox:3 Zero:0 Forest Rune:2:Instant Deep:2");
        Deck(game, "Elk:4 Cow:5 Plains Plains Deep:2", P1);
        Grave(game, Creature("Old"), P1);
        var it = As(game, "Gyruda, Doom of Depths", "{4}{U}{B}");
        Assert.Equal(("6/6", "Elk,Zero", "Deep", "Deep"), (PT(game, it), Offer(game), Topmost(game), Topmost(game, P1)));
        Assert.Equal((1, 2, 8), (On(game, wants), game.State.Battlefield.Count(), game.P0().Graveyard.Count + game.State.Player(P1).Graveyard.Count));
    }

    [Theory]
    [InlineData(true, "Ox")]
    [InlineData(false, "Elk,Yak")]
    public void The_Celestial_Toymaker_makes_piles_and_costs_life_for_each_such_game(bool first, string hand)
    {
        var game = Start(new Do("Ox"));
        Deck(game, "Ox:1 Elk:2 Yak:3 Cow:4");
        Of(game, P1).Says = (_, x) => x is ChooseOne one ? DecisionResponse.Choose(first ? 0 : 1) : x is YesNo ? new DecisionResponse(Yes: first) : null;
        var it = Play(game, "The Celestial Toymaker", "{W}{U}{B}");
        Begin(game, Step.End);
        Assert.Equal(20, Life(game, P1));
        Declare(game, it);
        Assert.Equal((hand, hand == "Ox" ? "Elk,Yak" : "Ox", "Cow"), (HandOf(game), ExileOf(game), Topmost(game)));
        Begin(game, Step.End);
        Assert.Equal("20:18", Lives(game));
        Cast(game, "Fact or Fiction");
        Begin(game, Step.End);
        Assert.Equal("20:14", Lives(game));
        Turn(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal("20:14", Lives(game));
    }

    [Theory]
    [InlineData(4, "Ox", "Yak")]
    [InlineData(0, "", "Yak")]
    public void Itazura_burns_for_the_opponents_number_and_lets_them_cast_one_of_three_cards(int number, string cast, string hand)
    {
        var game = Start(new Do("Yak"), new Do(cast, yes: cast != ""));
        var it = Play(game, "Itazura, Lingering Wick", "{2}{U}{R}");
        Deck(game, "Ox:1 Elk:2 Yak:3 Cow:4");
        Of(game, P1).Says = (_, x) => x is ChooseNumber ? new DecisionResponse(Number: number) : null;
        Begin(game, Step.Upkeep);
        Assert.Equal(($"20:{20 - number}", hand, cast, cast == "" ? "Elk,Ox" : "Elk", "Cow"), (Lives(game), HandOf(game), Board(game, P1), ExileOf(game), Topmost(game)));
        Assert.Equal((1, "1/5"), (Of(game, P1).Asked.OfType<ChooseNumber>().Count(), PT(game, it)));
    }

    [Theory]
    [InlineData(true, "Rider", "4/5", "Hand,Battlefield")]
    [InlineData(true, "", "4/5", "Battlefield,Battlefield")]
    [InlineData(false, "", "3/3", "Battlefield,Battlefield")]
    public void Rambling_Possum_attacks_stronger_while_saddled_and_sends_riders_home(bool saddled, string home, string size, string zones)
    {
        var game = Start(new Do("Rider"));
        var (rider, other) = (Mine(game, 1, 1, "Rider"), Mine(game, name: "Other"));
        var it = Play(game, "Rambling Possum", "{2}{G}");
        if (saddled) Pay(game, it, "", "saddle");
        Say(game, "", home);
        Assert.Equal((saddled ? "TU" : "UU", "3/3"), (Turned(game, rider, other), PT(game, it)));
        Declare(game, it);
        Assert.Equal((size, zones), (PT(game, it), Zones(game, rider, other)));
        if (saddled) Assert.Equal("Rider", Offer(game));
        Turn(game, P0, Step.Untap);
        Declare(game, it);
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Gilgamesh_lays_out_equipment_from_the_top_six_and_arms_a_samurai()
    {
        var game = Start(new Do("Bonesplitter|Shuko|Gilgamesh, Master-at-Arms"));
        Mine(game);
        Deck(game, "Shuko Ox:1 Bonesplitter Elk:2 Relic:1:Artifact Yak:3 Shuko");
        var it = Play(game, "Gilgamesh, Master-at-Arms", "{4}{R}{R}");
        Assert.Equal((1, 1, "Shuko", "Elk,Ox,Relic,Yak"), (On(game, "Shuko"), On(game, "Bonesplitter"), Topmost(game), Bottoms(game, 4)));
        Assert.Equal("8/6", PT(game, it));
        Assert.Single(game.State.Battlefield, x => x.AttachedTo == it);
        Declare(game, it);
        Assert.Equal((2, 2), (On(game, "Shuko"), game.State.Battlefield.Count(x => x.AttachedTo == it)));
    }

    [Theory]
    [InlineData("yes", "Library", "Battlefield")]
    [InlineData("no", "Graveyard", "Library")]
    public void Neera_trades_one_spell_a_turn_for_the_next_one_of_the_library(string yes, string spell, string ox)
    {
        var game = Start();
        var it = Play(game, "Neera, Wild Mage", "{4}{U}{R}");
        Deck(game, "Forest Ox:4 Elk:1");
        var (first, second) = (game.State.Player(P0).Library[1], game.State.Player(P0).Library[2]);
        Spell(game, "{1}", by: P1);
        Assert.Equal("Forest", Topmost(game));
        Say(game, "library", yes);
        var trick = Spell(game, "{1}");
        Assert.Equal((spell, ox), (Zones(game, trick), Zones(game, first)));
        if (yes == "yes") Assert.Equal(("Elk", "Forest,Trick"), (Topmost(game), Bottoms(game, 2)));
        Say(game, "library", "yes");
        Assert.Equal(Zone.Graveyard, In(game, Spell(game, "{1}")));
        if (yes == "no") return;
        Turn(game, P1);
        Assert.Equal((Zone.Library, Zone.Battlefield), (In(game, Spell(game, "{1}")), In(game, second)));
        Assert.Equal("2/7", PT(game, it));
    }

    [Fact]
    public void Radagast_looks_as_deep_as_the_creature_costs_for_a_kind_you_lack()
    {
        var game = Start(new Do("Dog|Cat"));
        void Library(params CardDefinition[] cards)
        {
            foreach (var card in cards.Reverse()) Top(game, card);
        }
        Mine(game);
        Library(Body("Bear"), Body("Mage", type: "Wizard"), Body("Dog", type: "Dog"), Body("Fish", type: "Fish"), Body("Deep", type: "Elf"));
        var it = Play(game, "Radagast the Brown", "{2}{G}{G}");
        Assert.Equal(("2/5", "Dog,Fish", "Dog", "Deep", "Bear,Fish,Mage"), (PT(game, it), Offer(game), HandOf(game), Topmost(game), Bottoms(game, 3)));
        Library(Trick(), Body("Cat", type: "Cat"), Body("Deep", type: "Elf"));
        Dies(game, Foe(game));
        Come(game, Body("Theirs", type: "Ape"), P1);
        Come(game, Body("Tok", type: "Ape") with { IsToken = true });
        Assert.Equal("Trick", Topmost(game));
        Cast(game, Body("Goat", type: "Goat"));
        Assert.Equal(("Cat,Dog", "Deep"), (HandOf(game), Topmost(game)));
    }

    [Fact]
    public void Knickknack_Ouphe_enters_with_X_counters_and_puts_out_auras_among_the_top_X_cards()
    {
        var game = Start(new Do("Rancor|Mine"));
        var mine = Mine(game);
        Top(game, "Rancor");
        foreach (var card in new[] { "Control Magic", "Forest", "Rancor" }) Top(game, card);
        var it = As(game, "Knickknack Ouphe", "{3}{G}");
        Assert.Equal(("4/4", 3, "4/2 Trample"), (PT(game, it), Counters(game, it), Is(game, mine)));
        Assert.Equal((1, "Rancor", "Control Magic,Forest"), (On(game, "Rancor"), Topmost(game), Bottoms(game, 2)));
    }

    [Fact]
    public void Ojer_Kaslem_puts_out_a_creature_and_a_land_of_as_many_cards_as_it_dealt_damage()
    {
        var game = Start(new Do("Elk|Forest"));
        var it = Play(game, "Ojer Kaslem, Deepest Growth // Temple of Cultivation", "{3}{G}{G}");
        Assert.Equal("6/5 Trample", Is(game, it));
        Deck(game, "Ox:2 Elk:3 Forest Forest Rune:1:Instant Yak:9 Deep:1");
        Fight(game, [it]);
        Assert.Equal((1, 1, 0, "Deep", "Forest,Ox,Rune,Yak"), (On(game, "Elk"), On(game, "Forest"), On(game, "Ox"), Topmost(game), Bottoms(game, 4)));
        Dies(game, it);
        Assert.Equal(("Colorless Land", true, P0), (Looks(game, it), Tapped(game, it), Whose(game, it)));
        Assert.Equal("G", TapsFor(game, it));
        Turn(game, P0);
        foreach (var land in game.State.Battlefield.Where(x => x.Card.Name == "Forest")) Tire(game, land.Id);
        while (game.State.Battlefield.Count() < 9) Stone(game);
        Assert.False(Offered(game, it, "{2}{G}", "transform"));
        Stone(game);
        OnlyAsASorcery(game, it, "{2}{G}", "transform");
        Pay(game, it, "{2}{G}{T}", "transform");
        Assert.Equal(("6/5 Green Creature God", true), (Looks(game, it), Tapped(game, it)));
    }

    [Theory]
    [InlineData(3, 3, false)]
    [InlineData(3, 2, false)]
    [InlineData(5, 3, false)]
    [InlineData(5, 3, true)]
    public void The_Toymakers_Trap_costs_who_guesses_wrong_what_they_said_and_is_gone_when_they_are_right(int number, int guess, bool twice)
    {
        var game = Start();
        Of(game).Says = (_, x) => x is ChooseOne one ? DecisionResponse.Choose(one.Options.FindIndex(y => y.Contains(number.ToString()))) : x is ChooseNumber ? new DecisionResponse(Number: number) : null;
        Of(game, P1).Says = (_, x) => x is ChooseOne one ? DecisionResponse.Choose(one.Options.FindIndex(y => y.Contains(guess.ToString()))) : x is ChooseNumber ? new DecisionResponse(Number: guess) : null;
        var it = Play(game, "The Toymaker's Trap", "{2}{B}");
        Begin(game, Step.Upkeep, P1);
        Assert.Empty(Of(game, P1).Asked);
        Begin(game, Step.Upkeep);
        var right = number == guess;
        Assert.Equal((right ? "20:20" : $"20:{20 - guess}", right ? 0 : 1, right ? Zone.Graveyard : Zone.Battlefield), (Lives(game), Hand(game), In(game, it)));
        if (!twice) return;
        number = 4;
        Begin(game, Step.Upkeep);
        Assert.DoesNotContain("5", Of(game).Asked.OfType<ChooseOne>().Last().Options);
        foreach (var next in new[] { 1, 2 })
        {
            number = next;
            Begin(game, Step.Upkeep);
        }
        number = 3;
        guess = 1;
        Begin(game, Step.Upkeep);
        Assert.Equal((5, 20 - 3 * 4 - 1), (Hand(game), Life(game, P1)));
        Begin(game, Step.Upkeep);
        Assert.Equal((5, Zone.Battlefield), (Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData("Ox", "Battlefield,Graveyard", 2)]
    [InlineData("", "Graveyard,Battlefield", 0)]
    public void Guild_Feud_has_the_best_of_each_library_fight(string theirs, string zones, int damage)
    {
        var game = Start(new Do("Elk"), new Do(theirs, yes: theirs != ""));
        var (elk, goat) = (Top(game, Creature("Elk", 3, 4)), Top(game, Creature("Goat")));
        Top(game, Trick("{1}"));
        var ox = Top(game, Creature("Ox", 2, 3), P1);
        Deck(game, "Yak:3 Plains", P1);
        Play(game, "Guild Feud", "{5}{R}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(40 + 3, Library(game));
        Begin(game, Step.Upkeep);
        Assert.Equal((theirs == "" ? "Battlefield,Graveyard" : zones, damage), (Zones(game, elk, ox), Damage(game, elk)));
        Assert.Equal(("Goat,Trick", "Ox,Plains,Yak", 40, 40, P0), (GraveOf(game), GraveOf(game, P1), Library(game), Library(game, P1), Whose(game, elk)));
    }

    [Fact]
    public void Guild_Feud_fights_nobody_when_you_put_no_creature()
    {
        var game = Start(new Do(yes: false));
        var (elk, ox) = (Top(game, Creature("Elk", 3, 4)), Top(game, Creature("Ox", 2, 3), P1));
        Put(game, "Guild Feud");
        Begin(game, Step.Upkeep);
        Assert.Equal(("Graveyard,Battlefield", 0, P1), (Zones(game, elk, ox), Damage(game, ox), Whose(game, ox)));
    }

    [Fact]
    public void Dack_Fayden_Helping_Hand_gives_the_opponent_a_creature_that_must_always_attack()
    {
        var game = Start();
        var (yak, ox) = (Top(game, Creature("Yak")), Top(game, Creature("Ox", 3, 3)));
        Deck(game, "Rune:1:Instant Forest");
        var it = Play(game, "Dack Fayden, Helping Hand", "{4}{W}{W}");
        Assert.Equal(("Battlefield,Library", P1, P0, 43, true), (Zones(game, ox, yak), Whose(game, ox), game.State.Object(ox).Owner, Library(game), Shuffled(game)));
        Assert.Equal("4/6", PT(game, it));
        for (var i = 1; i <= 2; i++)
        {
            Turn(game, P1, Step.Untap);
            Of(game, P1).Says = (_, x) => x is ChooseAttackers ? new DecisionResponse(Attacks: []) : null;
            Assert.Equal("Ox", Declare(game));
            Blocks(game);
            Strike(game);
            Assert.Equal(20 - 3 * i, Life(game));
            Turn(game, P0);
        }
    }

    [Theory]
    [InlineData(1, "Ox", "Rune", "Elk")]
    [InlineData(2, "Elk,Ox", "Rune,Rune", "Yak")]
    public void Auspicious_Starrix_digs_up_a_permanent_for_each_time_it_mutated(int times, string found, string exiled, string next)
    {
        var game = Start(new Do("Mine|Sea-Dasher Octopus"));
        var mine = Mine(game);
        if (times == 2) As(game, "Sea-Dasher Octopus", "{1}{U}", "with mutate");
        if (times == 1) Deck(game, "Rune:1:Instant Ox:2 Elk:3 Yak:4");
        else Deck(game, "Rune:1:Instant Ox:2 Rune:1:Sorcery Elk:3 Yak:4");
        Way(game, "Auspicious Starrix", "{5}{G}", "with mutate");
        Assert.Equal((found, next), (string.Join(",", new[] { "Elk", "Ox", "Yak" }.Where(x => On(game, x) > 0)), Topmost(game)));
        Assert.Equal(exiled, string.Join(",", ExileOf(game).Split(',').Where(x => x == "Rune")));
        Assert.Equal(("6/6", "Auspicious Starrix"), (PT(game, mine), game.State.Object(mine).Card.Name));
        Play(game, "Auspicious Starrix", "{4}{G}");
        Assert.Equal(next, Topmost(game));
    }

    [Fact]
    public void Puppeteer_Clique_borrows_their_dead_creature_until_your_next_end_step()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Grave(game, Creature("Foe"), P1), Grave(game, Creature("Other"), P1));
        Grave(game, Creature("Mine"));
        var it = Play(game, "Puppeteer Clique", "{3}{B}{B}");
        Assert.Equal(("Foe,Other", "Battlefield,Graveyard", P0, "2/2 Haste", "3/2 Flying,Persist"), (Offer(game), Zones(game, foe, other), Whose(game, foe), Is(game, foe), Is(game, it)));
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Begin(game, Step.End);
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, foe), In(game, it)));
        Say(game, "target", "Other");
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, 1, "2/1", P0), (In(game, it), Counters(game, it, "-1/-1"), PT(game, it), Whose(game, other)));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("dies", "Exile,Hand")]
    [InlineData("leaves", "Exile,Graveyard")]
    [InlineData("bounced", "Hand,Battlefield")]
    public void Diabolic_Servitude_holds_the_creature_it_brought_back(string how, string zones)
    {
        var game = Start(new Do("Dead"));
        var (dead, other) = (Grave(game, Creature("Dead")), Grave(game, Creature("Other")));
        Grave(game, Creature("Theirs"), P1);
        var it = Play(game, "Diabolic Servitude", "{3}{B}");
        Assert.Equal(("Dead,Other", "Battlefield,Graveyard", P0), (Offer(game), Zones(game, dead, other), Whose(game, dead)));
        Dies(game, Mine(game));
        Assert.Equal("Battlefield,Battlefield", Zones(game, dead, it));
        if (how == "bounced") game.MoveToZone(dead, Zone.Hand);
        else game.MoveToZone(how == "dies" ? dead : it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(zones, Zones(game, dead, it));
    }

    [Theory]
    [InlineData(2, 0, true, "Battlefield")]
    [InlineData(3, 0, true, "Library")]
    [InlineData(3, 1, true, "Battlefield")]
    [InlineData(2, 0, false, "Library")]
    public void Ryan_Sinclair_casts_the_next_nonland_card_if_his_power_allows(int cost, int counters, bool yes, string zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Ryan Sinclair", "{2}{R}");
        Count(game, it, "+1/+1", counters);
        var ox = Top(game, Creature("Ox", cost: $"{{{cost}}}"));
        Top(game, "Forest");
        Declare(game, it);
        Assert.Equal((zone, 41 + (zone == "Library" ? 1 : 0), ""), (Zones(game, ox), Library(game), ExileOf(game)));
        Assert.Contains(zone == "Library" ? "Ox" : "Forest", Bottoms(game, 2));
    }

    [Theory]
    [InlineData("Ox:5", true, false, "Battlefield")]
    [InlineData("Ox:5", false, false, "Hand")]
    [InlineData("Ox:6", true, false, "Hand")]
    [InlineData("Island", true, false, "Battlefield")]
    [InlineData("Island", false, false, "Hand")]
    [InlineData("Island", true, true, "Hand")]
    public void Ziatoras_Envoy_plays_the_top_card_or_takes_it(string top, bool yes, bool played, string zone)
    {
        var game = Start(new Do(yes: yes));
        if (played) PlayLand(game, "Swamp");
        foreach (var x in game.State.Battlefield.ToList()) Tire(game, x.Id);
        var it = Way(game, "Ziatora's Envoy", "{2}{B}{R}{G}", "with blitz");
        Assert.Equal("5/4 Blitz,Haste,Trample", Is(game, it));
        var card = Deck(game, top + " Deep:1")[0];
        Fight(game, [it]);
        Assert.Equal((zone, "Deep", 15), (Zones(game, card), Topmost(game), Life(game, P1)));
        Begin(game, Step.End);
        Assert.Equal((Zone.Graveyard, "Deep"), (In(game, it), HandOf(game).Split(',')[0]));
    }

    [Fact]
    public void Ziatoras_Envoy_counts_the_damage_it_dealt_through_a_blocker()
    {
        var game = Start();
        var foe = Foe(game, 1, 3);
        var it = Play(game, "Ziatora's Envoy", "{1}{B}{R}{G}");
        var cards = Deck(game, "Ox:3");
        Fight(game, [it], (foe, it));
        Assert.Equal((18, Zone.Hand), (Life(game, P1), In(game, cards[0])));
        Begin(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("nonland", true, false, "")]
    [InlineData("nonland", false, true, "Ox")]
    [InlineData("land", true, true, "Ox")]
    [InlineData("land", false, false, "")]
    public void Gollum_slips_by_who_guesses_wrong_and_goes_home_when_they_are_right(string kind, bool says, bool wrong, string hand)
    {
        var game = Start(new Do("Ox"), new Do(yes: says));
        var foe = Foe(game);
        var it = Play(game, "Gollum, Scheming Guide", "{1}{B}");
        Deck(game, "Ox:1 Elk:1 Forest");
        Of(game).Says = (_, x) => x is ChooseOne one && one.Options.Contains("nonland") ? DecisionResponse.Choose(one.Options.IndexOf(kind)) : null;
        Assert.Equal(wrong ? "Gollum, Scheming Guide" : "", Declare(game, it));
        Assert.Equal((hand, Zone.Battlefield), (HandOf(game), In(game, it)));
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Assert.Equal(wrong ? 18 : 20, Life(game, P1));
        Assert.Equal($"Guess: is the top card of your opponent's library a {kind} card?", Of(game, P1).Asked.OfType<YesNo>().Last().Prompt);
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.To is null && x.Objects.Any(y => game.State.Object(y).Card.Name == "Ox"));
        Assert.Equal(wrong, Now(game, it).Cant("BeBlocked"));
        Turn(game, P1);
        Assert.False(Now(game, it).Cant("BeBlocked"));
    }

    [Theory]
    [InlineData("{R}{G}{1}{R}", true, 3, "RG")]
    [InlineData("{R/G}{G/W}{W}", true, 3, "RGW")]
    [InlineData("{R}{R}{R}", false, 0, "")]
    [InlineData("{5}{R}{R}", true, 0, "")]
    public void Omnath_Locus_of_All_reveals_a_colorful_top_card_for_three_mana_of_its_colors(string cost, bool yes, int mana, string colors)
    {
        var game = Start(new Do(yes: yes));
        var it = As(game, "Omnath, Locus of All", "{W}{U}{B}{R}{G}");
        var card = Top(game, Creature("Ox", cost: cost));
        Turn(game, P1);
        Settle(game);
        Turn(game, P0, Step.Draw);
        game.MoveToZone(card, Zone.Library);
        game.Emit(new LibraryShuffled(P0, game.P0().Library.Remove(card).Insert(0, card)));
        game.Emit(new PoolEmptied(P0));
        Begin(game, Step.Main1);
        Assert.Equal((Zone.Hand, mana, "4/4"), (In(game, card), game.P0().Pool.Total, PT(game, it)));
        Assert.True(Pooled(game).All(x => colors.Contains(x)), Pooled(game));
        var then = Library(game);
        Begin(game, Step.Main2);
        Assert.Equal(then, Library(game));
    }

    [Fact]
    public void Omnath_Locus_of_All_turns_unspent_mana_black()
    {
        var game = Start();
        Put(game, "Omnath, Locus of All");
        foreach (var who in new[] { P0, P1 })
        {
            game.Emit(new ManaAdded(who, Color.Green, 2));
            game.Emit(new ManaAdded(who, null, 1));
        }
        typeof(Game).GetMethod("EmptyPools", Hidden).Invoke(game, null);
        Assert.Equal(("BBB", ""), (Pooled(game), Pooled(game, P1)));
    }

    [Fact]
    public void Liliana_Heretical_Healer_turns_into_a_planeswalker_with_one_zombie_though_two_died()
    {
        var game = Start();
        var it = Play(game, "Liliana, Heretical Healer // Liliana, Defiant Necromancer", "{1}{B}{B}");
        Assert.Equal("2/3 Lifelink", Is(game, it));
        Dies(game, Token(game));
        Dies(game, Foe(game));
        Assert.False(game.State.Object(it).Transformed);
        foreach (var id in new[] { Mine(game), Mine(game) }) game.MoveToZone(id, Zone.Graveyard);
        Settle(game);
        Assert.Equal(("Black Planeswalker Liliana", 3, "2/2 Black Creature Zombie"), (Looks(game, it), Counters(game, it, "loyalty"), Made(game)));
    }

    static ObjectId Necromancer(Game game, int loyalty)
    {
        var it = Put(game, "Liliana, Heretical Healer // Liliana, Defiant Necromancer");
        Dies(game, Mine(game));
        Count(game, it, "loyalty", loyalty - Counters(game, it, "loyalty"));
        game.Emit(new PriorityGiven(P0));
        return it;
    }

    [Fact]
    public void Liliana_Defiant_Necromancer_takes_a_card_of_each_and_returns_a_creature_of_cost_X()
    {
        var game = Start(new Do("Ox"));
        var it = Necromancer(game, 3);
        Junk(game);
        Junk(game, P1);
        Use(game, it, "+2");
        Assert.Equal((5, 0, 0), (Counters(game, it, "loyalty"), Hand(game), Hand(game, P1)));
        Turn(game, P0);
        var (ox, elk, lord) = (Grave(game, Creature("Ox", cost: "{3}")), Grave(game, Creature("Elk", cost: "{2}")), Grave(game, Legend("Lord", "{3}")));
        Of(game).Picks["X"] = "3";
        Use(game, it, "return");
        Assert.Equal((2, "Battlefield,Graveyard,Graveyard"), (Counters(game, it, "loyalty"), Zones(game, ox, elk, lord)));
    }

    [Fact]
    public void Liliana_Defiant_Necromancers_emblem_brings_every_dead_creature_back_to_you_at_the_next_end_step()
    {
        var game = Start();
        var it = Necromancer(game, 9);
        Use(game, it, "emblem");
        Assert.Equal(1, Counters(game, it, "loyalty"));
        var (mine, foe) = (Mine(game), Foe(game));
        Dies(game, foe);
        Turn(game, P1);
        Dies(game, mine);
        Assert.Equal("Graveyard,Graveyard", Zones(game, mine, foe));
        Begin(game, Step.End, P1);
        Assert.Equal(("Battlefield,Battlefield", P0, P0), (Zones(game, mine, foe), Whose(game, mine), Whose(game, foe)));
    }

    [Theory]
    [InlineData(true, "Battlefield", "Forest,Rune")]
    [InlineData(false, "Library", "Forest,Ox,Rune")]
    public void Possibility_Storm_trades_a_spell_from_the_hand_for_the_next_of_its_kind(bool yes, string ox, string under)
    {
        var game = Start(second: new Do(yes: yes));
        Play(game, "Possibility Storm", "{3}{R}{R}");
        var cards = Deck(game, "Forest Rune:1:Instant Ox:9 Elk:2", P1);
        Turn(game, P1);
        var relic = As(game, Golem(), "{2}", by: P1);
        Assert.Equal((Zone.Library, ox, "Elk", ""), (In(game, relic), Zones(game, cards[2]), Topmost(game, P1), ExileOf(game, P1)));
        Assert.Equal(("Golem," + under).Split(',').Order(), Bottoms(game, yes ? 3 : 4, P1).Split(','));
        Turn(game, P0);
        var top = Library(game);
        As(game, Grave(game, "Think Twice"), "{2}{U}", "with flashback");
        Assert.Equal((top - 1, 1), (Library(game), Hand(game)));
    }

    [Theory]
    [InlineData("Small|Big", "Small,Big", "Land,Two")]
    [InlineData("Two|Land", "Two,Big", "Land,Small")]
    public void Distended_Mindbender_takes_a_cheap_and_a_dear_card(string wants, string gone, string left)
    {
        var game = Start(new Do(wants + "|Meal"));
        foreach (var card in new[] { Trick("{3}", name: "Small"), Trick("{4}", name: "Big"), Trick("{2}", name: "Two"), Thing("Land", "", "Land") }) Held(game, card, P1);
        Mine(game, name: "Meal");
        var it = Way(game, "Distended Mindbender", "{3}{B}{B}", "with emerge", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((left, string.Join(",", gone.Split(',').Order()), Zone.Stack), (HandOf(game, P1), GraveOf(game, P1), In(game, it)));
        Settle(game);
        Assert.Equal(("5/5", 0), (PT(game, it), On(game, "Meal")));
    }

    [Fact]
    public void Distended_Mindbender_takes_what_there_is()
    {
        var game = Start();
        Held(game, Trick("{1}", name: "Small"), P1);
        Held(game, Thing("Land", "", "Land"), P1);
        Play(game, "Distended Mindbender", "{8}");
        Assert.Equal("Land", HandOf(game, P1));
    }

    [Fact]
    public void Takklemaggot_wastes_a_creature_and_goes_on_to_the_one_its_controller_picks()
    {
        var game = Start(new Do("Foe"), new Do("Mine"));
        var (foe, mine) = (Foe(game, 2, 2), Mine(game));
        Foe(game, name: "Other");
        var it = Play(game, "Takklemaggot", "{2}{B}{B}");
        Begin(game, Step.Upkeep);
        Assert.Equal("2/2", PT(game, foe));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(("2/1", 1), (PT(game, foe), Counters(game, foe, "-0/-1")));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((Zone.Graveyard, mine, P0), (In(game, foe), game.State.Object(it).AttachedTo.Value, Whose(game, it)));
        Begin(game, Step.Upkeep);
        Assert.Equal(("2/1", 20, 20), (PT(game, mine), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Takklemaggot_without_a_creature_burns_the_player_whose_creature_died()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 1);
        var it = Play(game, "Takklemaggot", "{2}{B}{B}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(("Graveyard,Battlefield", P0, null, "Black Enchantment"), (Zones(game, foe, it), Whose(game, it), game.State.Object(it).AttachedTo, Looks(game, it)));
        Mine(game);
        Begin(game, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(("20:19", Zone.Battlefield, 1), (Lives(game), In(game, it), On(game, "Mine")));
    }

    [Theory]
    [InlineData("P0", "2,0", 2)]
    [InlineData("P0|P1", "2,1", 3)]
    [InlineData("", "0,0", 0)]
    public void Kozilek_the_Broken_Reality_manifests_hands_and_draws_for_each_card(string who, string manifested, int drawn)
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Held(game, Creature("Ox"));
        Held(game, Creature("Elk"), P1);
        Say(game, "target", who);
        var it = Play(game, "Kozilek, the Broken Reality", "{9}");
        string Down(PlayerId player) => string.Join(",", game.State.Battlefield.Where(x => x.FaceDown && x.Controller == player).Select(x => PT(game, x.Id)).Distinct());
        Assert.Equal(manifested, $"{game.State.Battlefield.Count(x => x.FaceDown && x.Controller == P0)},{game.State.Battlefield.Count(x => x.FaceDown && x.Controller == P1)}");
        Assert.Equal((3 - int.Parse(manifested[..1]) + drawn, "9/9", manifested[0] == '0' ? "" : "5/4", manifested[2] == '0' ? "" : "2/2"), (Hand(game), PT(game, it), Down(P0), Down(P1)));
        Assert.Equal("2/2", PT(game, Mine(game)));
    }

    [Theory]
    [InlineData("Foe", true, "Graveyard", "20:17")]
    [InlineData("Foe", false, "Battlefield", "20:12")]
    [InlineData("", false, "Battlefield", "20:17")]
    public void Star_Athlete_asks_for_the_permanent_or_deals_five(string wants, bool yes, string zone, string lives)
    {
        var game = Start(second: new Do(yes: yes));
        var foe = Foe(game);
        Put(game, "Plains", P1);
        Say(game, "target", wants);
        var it = Way(game, "Star Athlete", "{3}{R}", "with blitz");
        Assert.Equal("3/2 Blitz,Haste,Menace", Is(game, it));
        Declare(game, it);
        Assert.Equal((zone, "Foe,Star Athlete"), (Zones(game, foe), Offer(game)));
        Blocks(game);
        Strike(game);
        Assert.Equal(lives, Lives(game));
        Begin(game, Step.End);
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(1, "Small", "Small")]
    [InlineData(2, "Rune", "Rune")]
    [InlineData(2, "Ox", "Ox")]
    public void Taster_of_Wares_exiles_one_card_of_as_many_as_you_have_goblins(int goblins, string wants, string gone)
    {
        var game = Start(new Do(wants), new Do(goblins == 1 ? "Small" : "Rune|Ox"));
        if (goblins == 2) Mine(game, type: "Goblin");
        Foe(game, type: "Goblin");
        var cards = new[] { Trick("{U}", "Instant", "Rune"), Creature("Ox"), Trick("{1}{U}", "Sorcery", "Small") }.ToDictionary(x => x.Name, x => Held(game, x, P1));
        var it = Play(game, "Taster of Wares", "{2}{B}");
        Assert.Equal((gone, 2), (ExileOf(game, P1), Hand(game, P1)));
        Assert.Equal(gone != "Ox", For(game, cards[gone], "{R}{R}"));
        if (gone == "Ox") return;
        Turn(game, P1);
        Assert.Equal((gone == "Rune", false), (For(game, cards[gone], "{R}{R}"), For(game, cards[gone], "{U}{U}", by: P1)));
        Turn(game, P0);
        if (goblins == 1)
        {
            Dies(game, it);
            Assert.False(For(game, cards[gone], "{U}{U}"));
            return;
        }
        As(game, cards[gone], "{R}");
        Assert.Equal((Zone.Graveyard, P1), (In(game, cards[gone]), game.State.Object(cards[gone]).Owner));
    }

    [Fact]
    public void Benthic_Anomaly_copies_their_creature_as_a_colorless_eldrazi_before_it_resolves()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Body("Foe", 3, 4, "Golem", "{2}{W}", "Flying") with { Types = ["Artifact", "Creature"], Supertypes = ["Legendary"] }, P1);
        Count(game, foe, "+1/+1", 2);
        Foe(game, name: "Other");
        Mine(game);
        var it = Play(game, "Benthic Anomaly", "{6}{U}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("5/6 Colorless Creature Eldrazi", "Flying", Zone.Stack), (Made(game), Kw(game, Tokens(game).Single().Id), In(game, it)));
        Assert.Contains("Legendary", Now(game, Tokens(game).Single().Id).Supertypes);
        Assert.Equal(("Foe", 0), (Tokens(game).Single().Card.Name, Counters(game, Tokens(game).Single().Id)));
        Settle(game);
        Assert.Equal("7/8 Colorless Creature Eldrazi Serpent", Looks(game, it));
    }

    [Theory]
    [InlineData("Dead|Mine", true, "Battlefield,Graveyard,Battlefield")]
    [InlineData("Dead", false, "Graveyard,Battlefield,Battlefield")]
    public void Spirit_Sisters_Call_trades_a_permanent_for_a_card_of_its_type_that_is_exiled_once_it_leaves(string wants, bool yes, string zones)
    {
        var game = Start(new Do(wants, yes: yes));
        var (mine, stone) = (Mine(game), Stone(game));
        var it = Play(game, "Spirit-Sister's Call", "{3}{W}{B}");
        var dead = Grave(game, Golem("Dead"));
        Grave(game, Trick());
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Graveyard, In(game, dead));
        Begin(game, Step.End);
        Assert.Equal(zones, Zones(game, dead, mine, stone));
        if (!yes) return;
        Assert.Equal("Mine,Stone", Offer(game));
        Dies(game, it);
        game.MoveToZone(dead, Zone.Hand);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, dead));
    }

    [Fact]
    public void Spirit_Sisters_Call_finds_nothing_to_sacrifice_of_another_type()
    {
        var game = Start(new Do("Dead"));
        var stone = Stone(game);
        Put(game, "Spirit-Sister's Call");
        var dead = Grave(game, Creature("Dead"));
        Begin(game, Step.End);
        Assert.Equal("Graveyard,Battlefield", Zones(game, dead, stone));
    }

    [Fact]
    public void Fraying_Line_ropes_creatures_together_until_a_player_does_not_pay()
    {
        var game = Start(new Do("Mine|Two"), new Do("Foe"));
        var (mine, two, foe, loose) = (Mine(game), Mine(game, name: "Two"), Foe(game), Foe(game, name: "Loose"));
        var it = Play(game, "Fraying Line", "{4}");
        Assert.Equal(("1,0,0,0", "Mine,Two"), (Counted(game, "rope", mine, two, foe, loose), Offer(game)));
        Mana(game, 1, P1);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(("1,0,1,0", 3), (Counted(game, "rope", mine, two, foe, loose), game.State.Player(P1).Pool.Total));
        Pool(game, "");
        Begin(game, Step.Upkeep);
        Assert.Equal(("Battlefield,Exile,Battlefield,Exile,Exile", "0,0"), (Zones(game, mine, two, foe, loose, it), Counted(game, "rope", mine, foe)));
    }

    [Fact]
    public void Mishra_Claimed_by_Gix_drains_for_each_attacker_and_melds_with_the_engine()
    {
        var game = Start(new Do("P1"));
        var (engine, mine) = (Put(game, "Phyrexian Dragon Engine // Mishra, Lost to Phyrexia"), Mine(game));
        for (var i = 0; i < 3; i++) Junk(game, P1);
        var foe = Foe(game, 2, 1);
        string[] modes = ["discards", "3 damage", "powerstone"];
        var said = 0;
        Of(game).Says = (_, x) =>
        {
            if (x is not ChooseOne { Prompt: "Choose a mode" } one) return null;
            var mode = modes[said++];
            return DecisionResponse.Choose(one.Options.FindIndex(y => y.Contains(mode, StringComparison.OrdinalIgnoreCase)));
        };
        var it = Play(game, "Mishra, Claimed by Gix // Mishra, Lost to Phyrexia", "{2}{B}{R}");
        Assert.Equal("3/5", PT(game, it));
        Declare(game, it, mine);
        Assert.Equal(("22:18", 0), (Lives(game), Tokens(game).Count));
        game.Emit(new CombatEnded());
        Turn(game, P0, Step.Untap);
        Declare(game, it, mine, engine);
        var melded = game.State.Battlefield.Single(x => x.Card.Name == "Mishra, Lost to Phyrexia");
        Assert.Equal(("9/9 Black Red Artifact Creature Artificer Phyrexian", true, true), (Looks(game, melded.Id), melded.Tapped, melded.Attacking));
        Assert.Equal(("25:12", 1, "Powerstone,Powerstone", "TT"), (Lives(game), Hand(game, P1), string.Join(",", Tokens(game).Select(x => x.Card.Name)), Turned(game, [.. Tokens(game).Select(x => x.Id)])));
        modes = ["creatures you control gain", "-1/-1", "destroy target artifact"];
        said = 0;
        game.Emit(new CombatEnded());
        Turn(game, P0, Step.Untap);
        var relic = Stone(game, P1, "Relic");
        Say(game, "target", "Relic");
        Declare(game, melded.Id);
        Assert.Equal(("Graveyard,Graveyard", "Menace,Trample", "Menace,Trample"), (Zones(game, foe, relic), All(game, melded.Id, "Menace", "Trample"), All(game, mine, "Menace", "Trample")));
        Assert.Equal("25:12", Lives(game));
    }

    [Fact]
    public void Avatar_Aang_draws_for_each_bending_and_turns_once_all_four_are_done()
    {
        var game = Start(new Do("Island|Avatar Aang // Aang, Master of Elements|Avatar Aang"));
        var (land, koi) = (Put(game, "Island"), Put(game, "Giant Koi"));
        Tire(game, land);
        var it = Play(game, "Avatar Aang // Aang, Master of Elements", "{R}{G}{W}{U}");
        Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Flying")));
        Declare(game, it);
        Assert.Equal((1, "RR"), (Hand(game), Pooled(game)));
        Strike(game);
        Begin(game, Step.Main2);
        Enter(game, "Earth Kingdom General");
        Assert.Equal((2, 2), (Hand(game), Counters(game, land)));
        Say(game, "target", "Avatar Aang|Avatar Aang // Aang, Master of Elements");
        Use(game, koi);
        Assert.Equal((3, false), (Hand(game), game.State.Object(it).Transformed));
        Cast(game, "Avatar's Wrath");
        Assert.Equal((4, "6/6 Colorless Creature Ally Avatar", Zone.Exile), (Hand(game), Looks(game, it), In(game, koi)));
    }

    [Theory]
    [InlineData(true, "24:16", 4, 4)]
    [InlineData(false, "20:20", 0, 0)]
    public void Aang_Master_of_Elements_makes_spells_cheaper_and_turns_back_for_a_reward(bool yes, string lives, int cards, int counters)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "Avatar Aang // Aang, Master of Elements");
        foreach (var bend in new[] { "Waterbend", "Earthbend", "Firebend", "Airbend" }) game.Emit(new KeywordActionTaken(bend, P0));
        Settle(game);
        var drawn = Hand(game);
        Assert.Equal((true, "6/6 Flying"), (game.State.Object(it).Transformed, Is(game, it)));
        var (gold, big) = (Held(game, Trick("{2}{W}{U}{B}{R}{G}{G}", name: "Gold")), Held(game, Trick("{6}{R}", name: "Big")));
        Assert.Equal((false, true), (For(game, gold, "{1}{G}"), For(game, gold, "{2}{G}")));
        Assert.Equal((false, true), (For(game, big, "{1}"), For(game, big, "{2}")));
        Assert.False(For(game, Held(game, Trick("{6}"), P1), "{1}", by: P1));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((lives, cards, counters, !yes), (Lives(game), Hand(game) - drawn - 2, Counters(game, it), game.State.Object(it).Transformed));
    }

    [Theory]
    [InlineData(1, 1, true, "Battlefield")]
    [InlineData(1, 0, true, "Exile")]
    [InlineData(1, 1, false, "Exile")]
    public void Rashmi_and_Ragavan_casts_their_top_card_if_it_costs_less_than_your_artifacts(int cost, int stones, bool yes, string zone)
    {
        var game = Start(new Do("P1", yes: yes));
        Play(game, "Rashmi and Ragavan", "{1}{G}{U}{R}");
        for (var i = 0; i < stones; i++) Stone(game);
        var (elk, ox) = (Top(game, Creature("Elk"), P1), Top(game, Creature("Ox", cost: $"{{{cost}}}"), P1));
        Spell(game, "{1}");
        Assert.Equal("", Made(game));
        Turn(game, P1);
        Spell(game, "{1}");
        Assert.Equal("", Made(game));
        Turn(game, P0);
        Spell(game, "{1}");
        Tire(game, Tokens(game).Single().Id);
        Assert.Equal((zone, 1, Zone.Library), (Zones(game, ox), On(game, "Treasure"), In(game, elk)));
        if (zone == "Battlefield") Assert.Equal(P0, Whose(game, ox));
        else Assert.Equal((false, true), (For(game, ox, ""), For(game, ox, "{1}")));
        Spell(game, "{1}");
        Assert.Equal((1, Zone.Library), (On(game, "Treasure"), In(game, elk)));
        Turn(game, P0);
        if (zone == "Exile") Assert.False(For(game, ox, "{1}"));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void Tovolar_makes_it_night_with_three_wolves_or_werewolves_and_turns_human_werewolves(int wolves, bool night)
    {
        var game = Start();
        var it = Play(game, "Tovolar, Dire Overlord // Tovolar, the Midnight Scourge", "{1}{R}{G}");
        for (var i = 0; i < wolves; i++) Mine(game, type: "Wolf");
        Foe(game, type: "Wolf");
        Begin(game, Step.Upkeep, P1);
        Assert.False(game.State.Object(it).Transformed);
        var smith = Put(game, "Village Ironsmith // Ironfang");
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Turn(game, P0);
        Begin(game, Step.Upkeep);
        Assert.Equal((night, night, night ? "4/4" : "3/3"), (game.State.Object(it).Transformed, game.State.Object(smith).Transformed, PT(game, it)));
        Begin(game, Step.Main1);
        var hand = Hand(game);
        var bear = Mine(game, name: "Bear");
        Fight(game, [it, smith, bear]);
        Assert.Equal(hand + 2, Hand(game));
        if (!night) return;
        Begin(game, Step.Main2);
        Say(game, "target", "Tovolar, the Midnight Scourge");
        Pool(game, "{3}{R}{G}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal(("7/4", "Trample", "Ironfang,Mine,Tovolar, the Midnight Scourge"), (PT(game, it), All(game, it, "Trample"), Offer(game)));
        Turn(game, P1);
        Assert.Equal(("4/4", ""), (PT(game, it), All(game, it, "Trample")));
    }

    [Fact]
    public void Unholy_Annex_draws_at_a_price_until_Ritual_Chamber_brings_a_demon()
    {
        var game = Start();
        Foe(game, type: "Demon");
        var it = Play(game, "Unholy Annex // Ritual Chamber", "{2}{B}");
        Begin(game, Step.End, P1);
        Assert.Equal(("20:20", 0), (Lives(game), Hand(game)));
        Begin(game, Step.End);
        Assert.Equal(("18:20", 1), (Lives(game), Hand(game)));
        Turn(game, P0);
        Unlock(game, it, "{3}{B}{B}");
        Assert.Equal(("6/6 Black Creature Demon", true), (Made(game), Has(game, Tokens(game).Single().Id, "Flying")));
        Begin(game, Step.End);
        Assert.Equal(("20:18", 2), (Lives(game), Hand(game)));
    }

    [Theory]
    [InlineData("Liar's Pendulum", "Guess: is a card named Ox in your opponent's hand?")]
    [InlineData("Master of Predicaments", "Guess: is the chosen card's mana value greater than 4?")]
    [InlineData("The Seventh Doctor", "Guess: is the chosen card's mana value greater than 1?")]
    public void Who_guesses_is_told_what_for_Liars_Pendulum_Master_of_Predicaments_and_The_Seventh_Doctor(string card, string prompt)
    {
        var game = Start(new Do(says: "Ox"));
        Held(game, Creature("Ox"));
        var it = Put(game, card);
        if (card == "Liar's Pendulum")
        {
            game.CardNamed = Named;
            Use(game, it);
        }
        else
        {
            Stone(game);
            Fight(game, [it]);
        }
        Assert.Contains(prompt, Of(game, P1).Asked.OfType<YesNo>().Select(x => x.Prompt));
    }

    [Fact]
    public void White_Orchid_Phantom_without_a_target_lets_nobody_search()
    {
        var game = Start();
        Say(game, "target", "");
        Put(game, Thing("Target", "", "Land"), P1);
        Play(game, "White Orchid Phantom", "{W}{W}");
        Assert.Equal((0, 0, 40), (On(game, "Forest"), On(game, "Plains", P1), Library(game)));
        Assert.Empty(Of(game).Asked.OfType<YesNo>());
    }

    [Theory]
    [InlineData("Ox", 1, "Forest")]
    [InlineData("Forest", 0, "Forest")]
    public void Conundrum_Sphinx_gives_the_top_card_only_if_it_has_the_name_itself(string named, int hand, string next)
    {
        var game = Start(new Do(says: named), new Do(says: "Nothing"));
        var it = Put(game, "Conundrum Sphinx");
        Deck(game, "Ox:1");
        Declare(game, it);
        Assert.Equal((hand, next, 0), (Hand(game), Topmost(game), Hand(game, P1)));
        Assert.Equal(hand == 0, game.State.Player(P0).Library.Select(x => game.State.Object(x).Card.Name).Last() == "Ox");
    }

    [Fact]
    public void Tovolar_is_bound_to_day_and_night()
    {
        var game = Start();
        var it = Play(game, "Tovolar, Dire Overlord // Tovolar, the Midnight Scourge", "{1}{R}{G}");
        string After(int spells)
        {
            typeof(Game).GetMethod("DayNightAtTurnStart", Hidden).Invoke(game, [spells]);
            return PT(game, it);
        }
        Assert.Equal("3/3,4/4,4/4,3/3", $"{After(1)},{After(0)},{After(1)},{After(2)}");
    }

    [Fact]
    public void Disorienting_Choice_without_a_target_asks_nobody_and_finds_nothing()
    {
        var game = Start();
        Say(game, "target", "");
        Foe(game, type: "Artifact Creature");
        Play(game, "Disorienting Choice", "{3}{G}");
        Assert.Equal((0, 0), (On(game, "Forest"), Of(game).Asked.Count(x => x is YesNo)));
    }
}
