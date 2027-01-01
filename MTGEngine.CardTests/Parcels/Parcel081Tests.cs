using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 081: "you may …. If you do (if you don't), …" as something enters, attacks, hits or a step begins, and what is copied, searched or grown for it.</summary>
public sealed class Parcel081Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        public readonly Dictionary<string, string> Picks = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            foreach (var (part, pick) in Picks)
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                    switch (decision)
                    {
                        case ChooseTargets targets:
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
                        case YesNo: return new DecisionResponse(Yes: pick != "no");
                        case ChooseNumber number: return new DecisionResponse(Number: int.TryParse(pick, out var n) ? n : pick == "no" ? number.Min : number.Max);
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

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Mayhem" or "Mutate" or "Backup" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle")).Order());

    /// <summary>"4/4 Flying,Trample": size and every keyword but those that say how it is cast or cycled.</summary>
    static string Is(Game game, params ObjectId[] ids) => string.Join("; ", ids.Select(x => $"{PT(game, x)} {Kw(game, x)}".Trim()));

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "U"));

    static string Counted(Game game, string kind, params ObjectId[] ids) => string.Join(",", ids.Select(x => Counters(game, x, kind)));

    static void Top1(Game game)
    {
        game.CheckStateAndTriggers();
        ResolveTop(game);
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

    /// <summary>The next turn of player 0, untapped.</summary>
    static void Fresh(Game game) => Turn(game, P0, Step.Untap, Step.Main1);

    static ObjectId Junk(Game game, PlayerId? of = null, string name = "Junk") => Held(game, Trick(name: name), of);

    /// <summary>What has triggered waits on the stack while this happens, and then resolves.</summary>
    static void Before(Game game, Action happens)
    {
        game.CheckStateAndTriggers();
        Assert.NotEmpty(game.State.Stack);
        happens();
        Settle(game);
    }

    static void Smite(Game game, ObjectId source) => game.DealDamage(source, TargetRef.Of(P1), Now(game, source).Power, true);

    static void Bounce(Game game, ObjectId id) => game.MoveToZone(id, Zone.Hand);

    /// <summary>Attacks and isn't blocked, or is, as far as the declaration of blockers and what it triggers.</summary>
    static void Charge(Game game, ObjectId attacker, params ObjectId[] blockers)
    {
        Declare(game, attacker);
        Blocks(game, [.. blockers.Select(x => (x, attacker))]);
    }

    /// <summary>The next coin comes up as told.</summary>
    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

    static void Lands(Game game, string name, int count, PlayerId? of = null)
    {
        for (var i = 0; i < count; i++) Put(game, name, of);
    }

    static void Tap(Game game, ObjectId id)
    {
        game.Emit(new Tapped(id));
        Settle(game);
    }

    /// <summary>Casts a card for exactly its cost; this mana is there as it enters.</summary>
    static ObjectId Enters(Game game, string name, string mana, string then = "")
    {
        var id = Play(game, name, mana, settle: false);
        Pool(game, then);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
    }

    /// <summary>Lands that make just this mana, a Wastes for each generic one.</summary>
    static void Sources(Game game, string mana, PlayerId? of = null)
    {
        foreach (var symbol in Symbols(mana))
            if (int.TryParse(symbol, out var number)) Lands(game, "Wastes", number, of);
            else Put(game, symbol switch { "W" => "Plains", "U" => "Island", "B" => "Swamp", "R" => "Mountain", "G" => "Forest", _ => "Wastes" }, of);
    }

    /// <summary>How many lands are tapped.</summary>
    static int Spent(Game game, PlayerId? of = null) => game.State.Battlefield.Count(x => x.Controller == (of ?? P0) && x.Tapped && Now(game, x.Id).Types.Contains("Land"));

    static int Left(Game game) => game.P0().Pool.Total;

    static int Poison(Game game, PlayerId? of = null) => game.State.Player(of ?? P1).Poison;

    static int Energy(Game game) => game.P0().Energy;

    static ObjectId Token(Game game, CardDefinition card, PlayerId? of = null)
    {
        var id = Put(game, card with { IsToken = true }, of ?? P0);
        Settle(game);
        return id;
    }

    [Theory]
    [InlineData("A|B|C|D|E", "Exile,Exile,Exile,Exile,Graveyard", "{4}", true, true, Zone.Battlefield, 0)]
    [InlineData("A|Own|B|C|D", "Exile,Exile,Exile,Exile,Graveyard", "{4}", true, false, Zone.Hand, 0)]
    [InlineData("A", "Exile,Graveyard,Graveyard,Graveyard,Graveyard", "{4}", false, true, Zone.Library, 4)]
    [InlineData("nothing", "Graveyard,Graveyard,Graveyard,Graveyard,Graveyard", "{3}", true, true, Zone.Library, 3)]
    public void Digsite_Conservator_exiles_from_one_graveyard_and_discovers_four(string wants, string zones, string mana, bool pays, bool casts, Zone found, int left)
    {
        var game = Start(new Do(wants, few: true));
        var it = Play(game, "Digsite Conservator", "{2}");
        ObjectId[] theirs = [.. "ABCDE".Select(x => Grave(game, Trick(name: x.ToString()), P1))];
        var own = Grave(game, Trick(name: "Own"));
        var deck = Deck(game, "Forest Big:5 Right:4 Next:1");
        Say(game, "cast", casts ? "yes" : "no");
        Say(game, "pay", pays ? "yes" : "no");
        OnlyAsASorcery(game, it, "");
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, zones, Zone.Graveyard), (In(game, it), Zones(game, theirs), In(game, own)));
        Assert.Equal((found, Zone.Library), (In(game, deck[2]), In(game, deck[3])));
        Assert.Equal((found == Zone.Library ? "Forest" : "Next", left), (game.State.Object(game.P0().Library[0]).Card.Name, Left(game)));
    }

    [Theory]
    [InlineData("{2}", true, "Mine", "5/4", "2/3", 0)]
    [InlineData("{2}", false, "Mine", "5/4", "0/1", 2)]
    [InlineData("{1}", true, "Mine", "5/4", "0/1", 1)]
    [InlineData("", true, "Chaos Spewer", "3/2", "2/3", 0)]
    public void Chaos_Spewer_blights_unless_paid_for(string mana, bool yes, string who, string it, string mine, int left)
    {
        var game = Start(new Do(who, yes: yes));
        var (own, foe) = (Mine(game, 2, 3), Foe(game, 2, 3));
        var spewer = Enters(game, "Chaos Spewer", "{2}{B}", mana);
        Assert.Equal((it, mine, "2/3", left), (PT(game, spewer), PT(game, own), PT(game, foe), Left(game)));
        Assert.True(Castable(game, Held(game, "Chaos Spewer"), "{2}{R}"));
    }

    [Theory]
    [InlineData("{3}{W}", true, "3/3; 2/2; 3/3", 4)]
    [InlineData("{3}{W}", false, "2/2; 2/2; 2/2", 0)]
    [InlineData("{4}", true, "2/2; 2/2; 2/2", 0)]
    public void Jubilant_Mascot_supports_two_others_for_mana(string mana, bool yes, string sizes, int spent)
    {
        var game = Start(new Do("Jubilant Mascot|A|C", yes: yes));
        var it = Play(game, "Jubilant Mascot", "{2}{W}");
        ObjectId[] others = [Mine(game, name: "A"), Mine(game, name: "B"), Foe(game, name: "C")];
        Sources(game, mana);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(0, Spent(game));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal((sizes, "1/1", spent, "A,B,C"), (Is(game, others), PT(game, it), Spent(game), Offer(game)));
    }

    [Theory]
    [InlineData("Instant", true, "2", 1)]
    [InlineData("Sorcery", true, "2", 1)]
    [InlineData("Sorcery", false, "", 0)]
    [InlineData("Creature", true, "", 0)]
    public void Eyes_of_the_Watcher_scries_for_one_as_you_cast_instants_and_sorceries(string type, bool yes, string scried, int spent)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Eyes of the Watcher", "{2}{U}");
        Spell(game, "{1}", "Instant", P1);
        var spell = Spell(game, "{1}", type, settle: false);
        Sources(game, "{1}");
        Top1(game);
        Assert.Equal((scried, spent), (Scried(game), Spent(game)));
        Assert.Equal(type == "Creature" ? Zone.Battlefield : Zone.Stack, In(game, spell));
    }

    [Theory]
    [InlineData("Treasure", true, 0, Zone.Battlefield, "2")]
    [InlineData("Mine", true, 1, Zone.Graveyard, "2")]
    [InlineData("Mine", false, 1, Zone.Battlefield, "")]
    public void Namazu_Trader_gives_something_up_to_surveil_two(string what, bool yes, int treasures, Zone mine, string surveiled)
    {
        var game = Start(new Do(what, yes: yes));
        var it = Play(game, "Namazu Trader", "{3}{B}");
        Assert.Equal((19, 20, 1), (Life(game), Life(game, P1), On(game, "Treasure")));
        var own = Mine(game);
        Foe(game);
        Charm(game);
        Declare(game, it);
        Assert.Equal((treasures, mine, surveiled, Zone.Battlefield), (On(game, "Treasure"), In(game, own), Scried(game, surveil: true), In(game, it)));
        if (mine == Zone.Graveyard) Assert.Equal("Mine,Treasure", Offer(game, "sacrifice"));
    }

    [Fact]
    public void Lazotep_Chancellor_amasses_zombies_for_your_discards()
    {
        var game = Start();
        Play(game, "Lazotep Chancellor", "{U}{B}");
        void Discard(PlayerId who)
        {
            game.Discard(who, Junk(game, who));
            Settle(game);
        }
        Discard(P0);
        Assert.Equal("", Made(game));
        Sources(game, "{3}");
        Discard(P1);
        Assert.Equal(("", 0), (Made(game), Spent(game)));
        Discard(P0);
        Assert.Equal(("2/2 Black Creature Army Zombie", 1), (Made(game), Spent(game)));
        Discard(P0);
        Assert.Equal(("4/4 Black Creature Army Zombie", 2), (Made(game), Spent(game)));
        Say(game, "", "no");
        Discard(P0);
        Assert.Equal(("4/4 Black Creature Army Zombie", 2), (Made(game), Spent(game)));
    }

    /// <summary>One +1/+1 counter and one poison counter, for something to proliferate.</summary>
    static ObjectId Seeded(Game game)
    {
        var mine = Mine(game, name: "Seeded");
        Count(game, mine, "+1/+1", 1);
        game.Emit(new PoisonChanged(P1, 1));
        return mine;
    }

    [Fact]
    public void Tainted_Observer_proliferates_for_each_other_creature_of_yours()
    {
        var game = Start();
        var seeded = Seeded(game);
        var it = Enters(game, "Tainted Observer", "{1}{G}{U}", "{2}");
        Assert.Equal((2, "Flying", 1, 1), (Left(game), Kw(game, it).Replace(",Toxic", ""), Counters(game, seeded), Poison(game)));
        Pool(game, "{2}");
        Come(game, Bear, P1);
        Assert.Equal((2, 1, 1), (Left(game), Counters(game, seeded), Poison(game)));
        Come(game, Bear);
        Assert.Equal((0, 2, 2), (Left(game), Counters(game, seeded), Poison(game)));
        Pool(game, "{1}");
        Come(game, Bear);
        Assert.Equal((1, 2, 2), (Left(game), Counters(game, seeded), Poison(game)));
        Say(game, "pay", "no");
        Pool(game, "{2}");
        Come(game, Bear);
        Assert.Equal((2, 2), (Left(game), Counters(game, seeded)));
        Fight(game, [it]);
        Assert.Equal((18, 3), (Life(game, P1), Poison(game)));
    }

    [Theory]
    [InlineData("{1}{G}", true, 2, 0)]
    [InlineData("{1}{G}", false, 1, 2)]
    [InlineData("{2}", true, 1, 2)]
    public void Venomous_Brutalizer_proliferates_as_it_enters_for_mana(string mana, bool yes, int counters, int left)
    {
        var game = Start(new Do(yes: yes));
        var seeded = Seeded(game);
        var it = Enters(game, "Venomous Brutalizer", "{2}{G}{G}", mana);
        Assert.Equal((counters, counters, left), (Counters(game, seeded), Poison(game), Left(game)));
        Fight(game, [it]);
        Assert.Equal((16, counters + 3), (Life(game, P1), Poison(game)));
    }

    [Theory]
    [InlineData(true, 2, Zone.Graveyard)]
    [InlineData(false, 1, Zone.Battlefield)]
    public void Promise_of_Aclazotz_makes_a_demon_first_and_then_more_of_them(bool yes, int demons, Zone second)
    {
        var game = Start(new Do("First", yes: yes));
        var card = Held(game, "Promise of Aclazotz // Foul Rebirth");
        var (first, other) = (Mine(game, name: "First"), Mine(game, name: "Second"));
        Foe(game);
        foreach (var less in TooLittle("{2}{B}"))
            Assert.Empty(Back(game, card, less));
        var cast = Assert.Single(Back(game, card, "{2}{B}"));
        game.Take(cast, P0);
        Settle(game);
        Assert.Equal((Zone.Exile, Zone.Graveyard, Zone.Battlefield), (In(game, card), In(game, first), In(game, other)));
        Assert.Equal("4/3 White Black Creature Demon Vampire", Made(game));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
        As(game, card, "{1}{B}");
        Assert.Equal(Zone.Battlefield, In(game, card));
        Go(game, Step.End);
        Assert.Equal((demons, second), (Tokens(game).Count(x => Looks(game, x.Id) == "4/3 White Black Creature Demon Vampire"), In(game, other)));
        Turn(game, P1, Step.End);
        Assert.Equal(demons, Tokens(game).Count);
        Turn(game, P0, Step.End);
        // Nothing but demons is left to sacrifice, or nothing is sacrificed.
        Assert.Equal(demons, Tokens(game).Count);
    }

    static List<CastSpell> Back(Game game, ObjectId card, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return [.. game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == card && x.Alternative == Game.BackFaceCast)];
    }

    [Fact]
    public void Foul_Rebirth_without_a_creature_that_is_no_demon_makes_nothing()
    {
        var game = Start();
        var demon = Mine(game, type: "Demon");
        var card = Held(game, "Promise of Aclazotz // Foul Rebirth");
        game.Take(Assert.Single(Back(game, card, "{2}{B}")), P0);
        Settle(game);
        Assert.Equal((Zone.Exile, Zone.Battlefield, 0), (In(game, card), In(game, demon), Tokens(game).Count));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard, 2, 3)]
    [InlineData(false, Zone.Battlefield, 1, 0)]
    public void Cacophony_Scamp_dies_to_proliferate_and_burns_with_its_power(bool yes, Zone zone, int poison, int damage)
    {
        var game = Start(new Do("Foe|Seeded|P1", yes: yes));
        var it = Play(game, "Cacophony Scamp", "{R}");
        var foe = Foe(game, 2, 9);
        Count(game, it, "+1/+1", 2);
        var seeded = Seeded(game);
        Fight(game, [it]);
        Assert.Equal((17, zone, poison, poison, damage), (Life(game, P1), In(game, it), Poison(game), Counters(game, seeded), Damage(game, foe)));
    }

    [Theory]
    [InlineData(true, false, 2)]
    [InlineData(false, false, 1)]
    [InlineData(true, true, 1)]
    public void Gitaxian_Anatomist_taps_itself_to_proliferate(bool yes, bool tappedBefore, int counters)
    {
        var game = Start(new Do(yes: yes));
        var seeded = Seeded(game);
        var it = Play(game, "Gitaxian Anatomist", "{3}{U}", settle: false);
        ResolveTop(game);
        if (tappedBefore) Tire(game, it);
        Settle(game);
        Assert.Equal((yes, counters, counters), (Tapped(game, it), Counters(game, seeded), Poison(game)));
    }

    [Theory]
    [InlineData(true, "Battlefield,Graveyard,Battlefield,Hand", 3)]
    [InlineData(false, "Battlefield,Battlefield,Hand,Hand", 0)]
    public void Eddie_Brock_brings_back_a_small_creature_and_as_Venom_feeds_on_one(bool yes, string zones, int drawn)
    {
        var game = Start(new Do("Meal|Three|Small", yes: yes));
        var (small, big, foes) = (Grave(game, Creature("Small", cost: "{1}")), Grave(game, Creature("Big", cost: "{2}")), Grave(game, Creature("Theirs", cost: "{1}"), P1));
        Grave(game, Trick("{1}"));
        var it = Play(game, "Eddie Brock // Venom, Lethal Protector", "{2}{B}");
        Assert.Equal(("Small", "Battlefield,Graveyard,Graveyard"), (Offer(game), Zones(game, small, big, foes)));
        OnlyAsASorcery(game, it, "{3}{B}{R}{G}");
        Pay(game, it, "{3}{B}{R}{G}");
        Assert.Equal(("5/5 Black Red Green Creature Hero Symbiote Villain", "Haste,Menace,Trample"), (Looks(game, it), Kw(game, it)));
        var meal = Mine(game, 1, 1, "Meal", cost: "{3}");
        var (three, four) = (Held(game, Thing("Three", "{3}", "Enchantment")), Held(game, Creature("Four", cost: "{4}")));
        Held(game, Trick("{1}"));
        Held(game, "Swamp");
        Declare(game, it);
        Assert.Equal((zones, $"{drawn}-0"), (Zones(game, small, meal, three, four), Flow(game)));
        if (yes) Assert.Equal("Forest,Forest,Forest,Swamp,Three", Offer(game));
    }

    [Theory]
    [InlineData(true, 25, "5-0", Zone.Graveyard)]
    [InlineData(false, 20, "0-0", Zone.Battlefield)]
    public void Disciple_of_Freyalise_turns_another_creature_into_life_and_cards(bool yes, int life, string flow, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var mine = Mine(game, 5, 1);
        Foe(game, 7, 7);
        var it = Play(game, "Disciple of Freyalise // Garden of Freyalise", "{3}{G}{G}{G}");
        Assert.Equal((life, flow, zone, "3/3 Green Creature Druid Elf"), (Life(game), Flow(game), In(game, mine), Looks(game, it)));
    }

    [Theory]
    [InlineData(true, 17, false)]
    [InlineData(false, 20, true)]
    public void Garden_of_Freyalise_enters_tapped_unless_three_life_is_paid(bool yes, int life, bool tapped)
    {
        var game = Start(new Do(yes: yes));
        var card = Held(game, "Disciple of Freyalise // Garden of Freyalise");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, life, tapped, "G", "Garden of Freyalise"), (In(game, card), Life(game), Tapped(game, card), TapsFor(game, card), game.State.Object(card).Card.Name));
    }

    [Theory]
    [InlineData(true, 4, Zone.Graveyard)]
    [InlineData(false, 0, Zone.Battlefield)]
    public void Feed_the_Pack_makes_wolves_for_the_toughness(bool yes, int wolves, Zone zone)
    {
        var game = Start(new Do("Token|Mine", yes: yes));
        Play(game, "Feed the Pack", "{5}{G}");
        var mine = Mine(game, 1, 4);
        var token = Token(game, Body("Token", 7, 7));
        Turn(game, P1, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Turn(game, P0, Step.End);
        Assert.Equal((zone, Zone.Battlefield), (In(game, mine), In(game, token)));
        Assert.Equal(wolves, Tokens(game).Count(x => Looks(game, x.Id) == "2/2 Green Creature Wolf"));
        Assert.Equal(wolves + 1, Tokens(game).Count);
    }

    [Theory]
    [InlineData("{8}", true, "6/6; 5/5; 2/2")]
    [InlineData("{8}", false, "3/3; 2/2; 2/2")]
    [InlineData("{7}", true, "3/3; 2/2; 2/2")]
    public void Alistair_strengthens_all_for_each_historic_permanent(string mana, bool yes, string sizes)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Alistair, the Brigadier", "{1}{G}{W}{U}");
        var (mine, foe) = (Mine(game), Foe(game));
        Spell(game, "{1}");
        Theirs(game, () => Spell(game, "{1}", "Artifact", P1));
        Assert.Empty(Tokens(game));
        var artifact = Spell(game, "{1}", "Artifact");
        Assert.Equal("1/1 White Creature Soldier", Made(game));
        As(game, "The Birth of Meletis", "{1}{W}");
        Assert.Equal(2, Tokens(game).Count);
        Sources(game, mana);
        // Three are historic: Alistair himself, the artifact and the Saga.
        Assert.Equal(Zone.Battlefield, In(game, artifact));
        Declare(game, it);
        Assert.Equal(sizes, Is(game, it, mine, foe));
        Turn(game, P1);
        Assert.Equal("3/3; 2/2; 2/2", Is(game, it, mine, foe));
    }

    [Theory]
    [InlineData("{8}", true, "8/8; 7/7; 2/2; 2/2")]
    [InlineData("{8}", false, "3/3; 2/2; 2/2; 2/2")]
    [InlineData("{7}", true, "3/3; 2/2; 2/2; 2/2")]
    public void Kate_Stewart_makes_soldiers_of_time_counters_and_counts_them_in_attack(string mana, bool yes, string sizes)
    {
        var game = Start(new Do("Keldon Marauders", says: "put"));
        var it = Play(game, "Kate Stewart", "{1}{U}{R}{W}");
        var (ally, idle, foe) = (Mine(game), Mine(game, name: "Idle"), Foe(game));
        Put(game, "Keldon Marauders", P1);
        Settle(game);
        Assert.Empty(Tokens(game));
        var marauders = As(game, "Keldon Marauders", "{1}{R}");
        Assert.Equal((2, "1/1 White Creature Soldier"), (Counters(game, marauders, "time"), Made(game)));
        Pay(game, Put(game, "Jhoira's Timebug"), "{T}");
        Assert.Equal((3, 2), (Counters(game, marauders, "time"), Tokens(game).Count));
        game.Emit(new CountersChanged(marauders, "time", 2));
        Sources(game, mana);
        if (!yes) Say(game, "pay", "no");
        Declare(game, it, ally);
        Assert.Equal(sizes, Is(game, it, ally, idle, foe));
    }

    [Fact]
    public void Rotisserie_Elemental_is_given_up_for_as_many_cards_as_it_has_skewers()
    {
        var game = Start();
        var it = Play(game, "Rotisserie Elemental", "{R}");
        Assert.Equal("1/1 Menace", Is(game, it));
        var deck = Deck(game, "Forest Ox:2 Cow:3");
        Say(game, "", "no");
        Fight(game, [it]);
        Assert.Equal((1, Zone.Battlefield, "Library,Library,Library"), (Counters(game, it, "skewer"), In(game, it), Zones(game, deck)));
        Say(game, "", "yes");
        Fresh(game);
        Fight(game, [it]);
        Assert.Equal((18, Zone.Graveyard, "Exile,Exile,Library"), (Life(game, P1), In(game, it), Zones(game, deck)));
        Begin(game, Step.Main2);
        As(game, deck[1], "{2}");
        Assert.Equal(Zone.Battlefield, In(game, deck[1]));
        Assert.True(CanCast(game, deck[0]));
        Turn(game, P0);
        Assert.False(CanCast(game, deck[0]));
    }

    [Theory]
    [InlineData("{2}{R}", true, "5/3 Flying; 3/2; 3/2; 2/2", 3)]
    [InlineData("{2}{R}", false, "4/3 Flying; 2/2; 2/2; 2/2", 0)]
    [InlineData("{3}", true, "4/3 Flying; 2/2; 2/2; 2/2", 0)]
    public void Embereth_Skyblazer_strengthens_all_by_the_one_opponent(string mana, bool yes, string sizes, int spent)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Embereth Skyblazer", "{3}{R}");
        ObjectId[] all = [it, Mine(game), Mine(game), Foe(game)];
        Sources(game, mana);
        Declare(game, it);
        Assert.Equal((sizes, spent), (Is(game, all), Spent(game)));
        Turn(game, P1);
        Assert.Equal("4/3; 2/2; 2/2; 2/2", Is(game, all));
    }

    [Theory]
    [InlineData("P1", "{1}", true, "Cow", "Ox")]
    [InlineData("Foe", "{1}", true, "Cow", "Ox")]
    [InlineData("P1", "{1}", false, "", "")]
    [InlineData("P1", "", true, "", "")]
    [InlineData("P0", "{1}", true, "", "")]
    [InlineData("Mine", "{1}", true, "", "")]
    public void Marchesa_picks_one_of_two_cards_for_a_crime(string target, string mana, bool yes, string hand, string grave)
    {
        var game = Start(new Do($"{target}|Cow", yes: yes));
        Play(game, "Marchesa, Dealer of Death", "{U}{B}{R}");
        Foe(game);
        Mine(game, 2, 3);
        Deck(game, "Ox:2 Cow:3");
        As(game, "Shock", "{R}", settle: false);
        Sources(game, mana);
        Top1(game);
        Assert.Equal((hand, grave.Length > 0 ? "Ox" : target is "P0" or "Mine" ? "Shock" : ""), (HandOf(game), GraveOf(game)));
    }

    [Fact]
    public void Trystan_mills_as_it_enters_and_each_time_it_turns()
    {
        var game = Start();
        Deck(game, "A:1 B:1 C:1");
        var it = Play(game, "Trystan, Callous Cultivator // Trystan, Penitent Culler", "{2}{G}");
        Assert.Equal((20, "A,B,C", "3/4 Green Creature Druid Elf", "Deathtouch"), (Life(game), GraveOf(game), Looks(game, it), Kw(game, it)));
        Top(game, Body("Elf", type: "Elf"));
        Go(game, Step.Upkeep);
        Go(game, Step.Main1);
        Assert.Equal(3, Buried(game));
        Sources(game, "{B}{G}");
        Say(game, "", "no");
        Turn(game, P0, Step.Main1);
        Assert.Equal((3, 0), (Buried(game), Spent(game)));
        Say(game, "", "yes");
        Turn(game, P1, Step.Main1);
        Assert.Equal(0, Spent(game));
        Turn(game, P0, Step.Main1);
        Assert.Equal((1, 18, 20, "3/4 Black Creature Elf Warlock", "Deathtouch"), (Spent(game), Life(game, P1), Life(game), Looks(game, it), Kw(game, it)));
        Assert.Equal((5, 1), (Buried(game), game.State.Objects.Values.Count(x => x.Zone == Zone.Exile)));
        // No Elf is left to exile, and none to gain life for, until the next one.
        Turn(game, P0, Step.Main1);
        Assert.Equal((2, 8, 20, 18, "3/4 Green Creature Druid Elf"), (Spent(game), Buried(game), Life(game), Life(game, P1), Looks(game, it)));
        Grave(game, Body("Elf", type: "Elf"));
        Turn(game, P0, Step.Untap, Step.Main1);
        Assert.Equal((Zone.Battlefield, 20, 16), (In(game, it), Life(game), Life(game, P1)));
        Grave(game, Body("Elf", type: "Elf"));
        Turn(game, P0, Step.Untap, Step.Main1);
        Assert.Equal((22, 16), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Smolder Initiate", "{B}")]
    [InlineData("Drowner Initiate", "{U}")]
    [InlineData("Nurturer Initiate", "{G}")]
    public void An_initiate_answers_every_spell_of_its_color_for_one_mana(string card, string color)
    {
        var game = Start(new Do("P1|Mine"));
        var it = Play(game, card, color);
        Assert.Equal("1/1", PT(game, it));
        var mine = Mine(game, cost: "{1}");
        string Done() => $"{20 - Life(game, P1)} {40 - Library(game, P1)} {PT(game, mine)}";
        void Casting(string cost, PlayerId by, string left)
        {
            var spell = Held(game, Trick(cost, "Instant"), by);
            Assert.True(For(game, spell, cost, by: by));
            game.Take(game.LegalActions(by).OfType<CastSpell>().First(x => x.Card == spell), by);
            Pool(game, left);
            Settle(game);
        }
        Casting(color, P0, "");
        Casting("{1}", P0, "{1}");
        Casting(color == "{B}" ? "{U}" : "{B}", P0, "{1}");
        Say(game, "pay", "no");
        Casting(color, P0, "{1}");
        Assert.Equal(("0 0 2/2", 1), (Done(), Left(game)));
        Say(game, "pay", "yes");
        string[] after = card switch { "Smolder Initiate" => ["1 0 2/2", "2 0 2/2"], "Drowner Initiate" => ["0 2 2/2", "0 4 2/2"], _ => ["0 0 3/3", "0 0 4/4"] };
        Casting(color, P0, "{1}");
        Assert.Equal((after[0], 0), (Done(), Left(game)));
        Casting(color, P1, "{1}");
        Assert.Equal((after[1], 0), (Done(), Left(game)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("P1", "{B}", true, 1, 18, Zone.Exile)]
    [InlineData("P1", "{B}", false, 0, 20, Zone.Exile)]
    [InlineData("P1", "{1}", true, 0, 20, Zone.Exile)]
    [InlineData("P0", "{B}", true, 0, 18, Zone.Graveyard)]
    public void Kaervek_copies_a_black_card_from_the_graveyard_for_a_crime(string target, string mana, bool yes, int tokens, int life, Zone zone)
    {
        var game = Start(new Do($"{target}|Shade", yes: yes));
        Play(game, "Kaervek, the Punisher", "{1}{B}{B}");
        var shade = Grave(game, Creature("Shade", 2, 1, cost: "{B}"));
        Grave(game, Creature("Green"));
        Grave(game, Creature("Theirs", cost: "{B}"), P1);
        As(game, "Shock", "{R}", settle: false);
        Pool(game, mana);
        Settle(game);
        Assert.Equal((tokens, life, zone), (Tokens(game).Count(x => x.Card.Name == "Shade" && PT(game, x.Id) == "2/1"), Life(game), In(game, shade)));
        if (target == "P1") Assert.Equal("Shade", Offer(game));
    }

    [Theory]
    [InlineData(true, "Mine", 20, "6/6", "1/1")]
    [InlineData(true, "Gutsplitter Gang", 20, "4/4", "3/3")]
    [InlineData(false, "Mine", 17, "6/6", "3/3")]
    public void Gutsplitter_Gang_blights_or_costs_three_life(bool yes, string who, int life, string it, string mine)
    {
        var game = Start(new Do(who, yes: yes));
        var gang = Play(game, "Gutsplitter Gang", "{3}{B}");
        var own = Mine(game, 3, 3);
        Turn(game, P1, Step.Main1);
        Assert.Equal((20, "6/6", "3/3"), (Life(game), PT(game, gang), PT(game, own)));
        Turn(game, P0, Step.Main1, Step.Main2);
        Assert.Equal((life, it, mine), (Life(game), PT(game, gang), PT(game, own)));
    }

    [Theory]
    [InlineData(true, 1, "Ox", "Junk,Trick")]
    [InlineData(false, 2, "", "")]
    public void Bristlebud_Farmer_eats_a_food_to_dig_for_a_permanent(bool yes, int foods, string hand, string grave)
    {
        var game = Start(new Do("Trick|Ox", yes: yes));
        Grave(game, Creature("Old"), P1);
        var it = Play(game, "Bristlebud Farmer", "{2}{G}{G}");
        Assert.Equal((2, "5/5 Trample"), (On(game, "Food"), Is(game, it)));
        Deck(game, "Trick:1:Sorcery Ox:2 Junk:1:Instant");
        Declare(game, it);
        Assert.Equal((foods, hand, grave), (On(game, "Food"), HandOf(game), GraveOf(game)));
        Say(game, "", "no");
        game.Emit(new CombatEnded());
        var food = Tokens(game).First(x => x.Card.Name == "Food").Id;
        Pay(game, food, "{2}{T}");
        Assert.Equal((23, foods - 1), (Life(game), On(game, "Food")));
    }

    [Theory]
    [InlineData(true, "Ox", "Forest,Rune,Trick")]
    [InlineData(false, "", "Trick")]
    public void Barrowgoyf_counts_card_types_everywhere_and_mills_what_it_deals(bool yes, string hand, string grave)
    {
        var game = Start(new Do("Ox", yes: yes));
        var it = Held(game, "Barrowgoyf");
        Grave(game, Thing("Theirs", "{1}", "Artifact", "Creature"), P1);
        Assert.Equal("2/3", PT(game, it));
        Grave(game, Trick());
        game.MoveToZone(it, Zone.Library);
        it = Play(game, "Barrowgoyf", "{2}{B}");
        Assert.Equal("3/4 Deathtouch,Lifelink", Is(game, it));
        Deck(game, "Forest Ox:2 Rune:1:Instant Cow:3");
        Fight(game, [it]);
        Assert.Equal((17, 23, hand, grave), (Life(game, P1), Life(game), HandOf(game), GraveOf(game)));
    }

    [Theory]
    [InlineData(true, true, "Cow", "Ox")]
    [InlineData(true, false, "Ox", "Plains")]
    [InlineData(false, true, "Ox", "Plains")]
    public void Precognition_looks_at_an_opponents_top_card_and_may_bury_it(bool looks, bool buries, string top, string bottom)
    {
        var game = Start(new Do(yes: looks));
        Play(game, "Precognition", "{4}{U}");
        Say(game, "You may: At", looks ? "yes" : "no");
        Say(game, "on the bottom", buries ? "yes" : "no");
        Deck(game, "Ox:2 Cow:3", P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Ox", game.State.Object(game.P1().Library[0]).Card.Name);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((top, bottom), (game.State.Object(game.P1().Library[0]).Card.Name, Bottoms(game, 1, P1)));
        Assert.Equal(40, Library(game));
    }

    [Theory]
    [InlineData("Ox", true, "Battlefield,Hand")]
    [InlineData("Divination", true, "Hand,Graveyard")]
    [InlineData("Ox", false, "Hand,Hand")]
    public void Mindleech_Mass_casts_a_spell_from_the_hand_it_hit(string what, bool yes, string zones)
    {
        var game = Start(new Do(what, yes: yes));
        var it = Play(game, "Mindleech Mass", "{5}{U}{B}{B}");
        Assert.Equal("6/6 Trample", Is(game, it));
        var (ox, spell, land) = (Held(game, Creature("Ox", cost: "{9}"), P1), Held(game, "Divination", P1), Held(game, "Swamp", P1));
        var own = Held(game, "Divination");
        Fight(game, [it]);
        Assert.Equal((14, zones, "Hand,Hand"), (Life(game, P1), Zones(game, ox, spell), Zones(game, land, own)));
        if (what == "Ox" && yes) Assert.Equal(P0, game.State.Object(ox).Controller);
        Assert.Equal(what == "Divination" ? 3 : 1, Hand(game));
    }

    [Fact]
    public void Panoptic_Mirror_copies_an_exiled_spell_each_upkeep()
    {
        var game = Start(new Do("Divination|Shock|P1"));
        var it = Play(game, "Panoptic Mirror", "{5}");
        var (divination, shock) = (Held(game, "Divination"), Held(game, "Shock"));
        Held(game, Creature("Three", cost: "{3}"));
        void Imprint(int x)
        {
            Say(game, "X", $"{x}");
            Pool(game, $"{{{x}}}");
            game.Take(Abilities(game, it).First(), P0);
            Settle(game);
            Assert.Equal((true, 0), (Tapped(game, it), Left(game)));
            game.Emit(new Untapped(it));
        }
        Imprint(2);
        Assert.Equal("Hand,Hand", Zones(game, divination, shock));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((2, 20), (Hand(game) - 1, Life(game, P1)));
        Imprint(3);
        Assert.Equal("Exile,Hand", Zones(game, divination, shock));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("0-0", Flow(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("2-0", Zone.Exile), (Flow(game), In(game, divination)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("4-0", Zone.Exile), (Flow(game), In(game, divination)));
        Imprint(1);
        Assert.Equal(Zone.Exile, In(game, shock));
        Say(game, "copy", "Shock");
        Say(game, "choose", "Shock|P1");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("4-0", 18), (Flow(game), Life(game, P1)));
        Of(game).Picks.Clear();
        Say(game, "", "no");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("4-0", 18), (Flow(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 16, 14)]
    [InlineData(false, 18, 16)]
    public void Spellbinder_copies_its_instant_for_each_hit_of_the_wearer(bool copies, int first, int second)
    {
        var game = Start(new Do("Shock|P1|Mine"));
        var (sorcery, shock) = (Held(game, "Divination"), Held(game, "Shock"));
        Held(game, Trick(type: "Instant", name: "Rune"));
        var mine = Mine(game);
        var it = Play(game, "Spellbinder", "{3}");
        Assert.Equal(("Rune,Shock", Zone.Exile, Zone.Hand), (Offer(game), In(game, shock), In(game, sorcery)));
        Fight(game, [mine]);
        Assert.Equal(18, Life(game, P1));
        game.ChangeLife(P1, 2, "test");
        OnlyAsASorcery(game, it, "{4}", "equip");
        Pay(game, it, "{4}", "equip");
        if (!copies) Say(game, "copy", "no");
        Fresh(game);
        Fight(game, [mine]);
        Assert.Equal((first, Zone.Exile), (Life(game, P1), In(game, shock)));
        Say(game, "copy", "no");
        Fresh(game);
        Fight(game, [mine]);
        Assert.Equal(second, Life(game, P1));
    }

    [Theory]
    [InlineData("{W}{U}{B}{R}", true, "Battlefield", 0)]
    [InlineData("{W}{U}{B}{R}", false, "Exile", 1)]
    [InlineData("{W}{U}{B}", true, "Exile", 1)]
    public void Widespread_Thieving_hides_a_card_and_plays_it_for_all_colors(string mana, bool yes, string zone, int treasures)
    {
        var game = Start(new Do("Prize", yes: yes));
        var deck = Deck(game, "A:1 B:1 C:1 D:1 Prize:9 Rest:1");
        var it = Play(game, "Widespread Thieving", "{2}{R}");
        Assert.Equal((Zone.Exile, true, "A,B,C,D", "A,B,C,D,Prize"), (In(game, deck[4]), game.State.Object(deck[4]).FaceDown, Bottoms(game, 4), Offer(game)));
        Sources(game, mana);
        Spell(game, "{R}", "Artifact");
        Assert.Equal(0, On(game, "Treasure"));
        // (Its mana is in the pool: the lands stay untapped.)
        Spell(game, "{R}{G}", "Artifact");
        Assert.Equal((zone, treasures, Zone.Battlefield), ($"{In(game, deck[4])}", On(game, "Treasure"), In(game, it)));
        if (zone == "Battlefield") Assert.Equal("2/2", PT(game, deck[4]));
    }

    [Theory]
    [InlineData(true, 2, false)]
    [InlineData(false, 0, true)]
    public void Synth_Eradicator_takes_energy_or_the_card(bool yes, int energy, bool playable)
    {
        var game = Start(new Do("Foe", yes: yes));
        var it = Play(game, "Synth Eradicator", "{2}{R}");
        Assert.Equal("3/3 Haste", Is(game, it));
        var ox = Deck(game, "Ox:2")[0];
        Declare(game, it);
        Assert.Equal((Zone.Exile, energy), (In(game, ox), Energy(game)));
        game.Emit(new CombatEnded());
        Begin(game, Step.Main2);
        Assert.Equal(playable, CanCast(game, ox));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
        Turn(game, P0);
        Assert.False(CanCast(game, ox));
        game.Emit(new EnergyChanged(P0, 3 - energy));
        var foe = Foe(game, 1, 9);
        Pay(game, it, "{T}");
        Assert.Equal((3, 0), (Damage(game, foe), Energy(game)));
    }

    [Theory]
    [InlineData(true, Zone.Exile, true)]
    [InlineData(false, Zone.Graveyard, false)]
    public void Containment_Construct_plays_what_you_discard_this_turn(bool yes, Zone zone, bool playable)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Containment Construct", "{2}");
        var (ox, theirs, old) = (Held(game, Creature("Ox")), Held(game, Creature("Theirs"), P1), Grave(game, Creature("Old")));
        game.Discard(P0, ox);
        Settle(game);
        game.Discard(P1, theirs);
        Settle(game);
        Assert.Equal((zone, "Graveyard,Graveyard"), (In(game, ox), Zones(game, theirs, old)));
        Assert.Equal(playable, CanCast(game, ox));
        Assert.False(For(game, ox, "{2}"));
        Turn(game, P0);
        Assert.False(CanCast(game, ox));
    }

    [Theory]
    [InlineData("{1}{U}", true, "Tap", true, 2)]
    [InlineData("{1}{U}", true, "Untap", false, 2)]
    [InlineData("{1}{U}", false, "Tap", false, 0)]
    [InlineData("{2}", true, "Tap", false, 0)]
    public void Telekinetic_Bonds_taps_or_untaps_for_every_discard(string mana, bool yes, string does, bool tapped, int spent)
    {
        var game = Start(new Do("Stone", yes: yes, says: does));
        Play(game, "Telekinetic Bonds", "{2}{U}{U}{U}");
        var stone = Stone(game, P1);
        if (does == "Untap") Tire(game, stone);
        Sources(game, mana);
        game.Discard(P1, Junk(game, P1));
        Settle(game);
        Assert.Equal((tapped, spent), (Tapped(game, stone), Spent(game)));
        game.Emit(tapped ? new Untapped(stone) : new Tapped(stone));
        Pool(game, mana);
        game.Discard(P0, Junk(game));
        Settle(game);
        Assert.Equal(spent == 0 ? !tapped : tapped, Tapped(game, stone));
    }

    [Theory]
    [InlineData(true, false, 1, 20)]
    [InlineData(false, false, 0, 19)]
    [InlineData(true, true, 0, 20)]
    public void Zealot_il_Vec_unblocked_pings_instead_of_hitting(bool yes, bool blocked, int damage, int life)
    {
        var game = Start(new Do("Foe", yes: yes));
        var it = Play(game, "Zealot il-Vec", "{2}{W}");
        var (foe, shade) = (Foe(game, 2, 3), Foe(game, 0, 3, "Shade", keywords: "Shadow"));
        Declare(game, it);
        Assert.Equal(blocked ? "Shade" : "", Blocks(game, blocked ? [(foe, it), (shade, it)] : [(foe, it)]));
        Assert.Equal(damage, Damage(game, foe));
        Strike(game);
        Assert.Equal((life, blocked ? 1 : 0), (Life(game, P1), Damage(game, shade)));
        Fresh(game);
        Say(game, "", "no");
        Fight(game, [it]);
        Assert.Equal(life - 1, Life(game, P1));
    }

    [Theory]
    [InlineData("{C}", true, true)]
    [InlineData("{C}", false, false)]
    [InlineData("{U}", true, false)]
    public void Gravity_Negator_lifts_another_for_colorless_mana(string mana, bool yes, bool flies)
    {
        var game = Start(new Do("Gravity Negator|Mine", yes: yes));
        var it = Play(game, "Gravity Negator", "{3}{U}");
        var mine = Mine(game);
        Foe(game);
        Assert.Equal(("2/3 Colorless Creature Drone Eldrazi", true), (Looks(game, it), Has(game, it, "Flying")));
        Sources(game, mana);
        Declare(game, it, mine);
        Assert.Equal((flies, flies ? 1 : 0, "Foe,Mine"), (Has(game, mine, "Flying"), Spent(game), Offer(game)));
        Turn(game, P1);
        Assert.False(Has(game, mine, "Flying"));
    }

    [Theory]
    [InlineData("Ox:3", "Cow:2", true)]
    [InlineData("Ox:3", "Cow:3", false)]
    [InlineData("Forest", "Cow:2", false)]
    public void Springjack_Knight_clashes_for_double_strike(string mine, string theirs, bool strikes)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Springjack Knight", "{2}{W}");
        var own = Mine(game);
        Deck(game, mine);
        Deck(game, theirs, P1);
        Declare(game, it, own);
        Assert.Equal((strikes, false), (Has(game, own, "DoubleStrike"), Has(game, it, "DoubleStrike")));
        Turn(game, P1);
        Assert.False(Has(game, own, "DoubleStrike"));
    }

    [Theory]
    [InlineData("{R}{W}", "Instant", true, true, "4/3")]
    [InlineData("{W}{W}", "Artifact", true, true, "4/3")]
    [InlineData("{R}{R}", "Instant", false, false, "4/3")]
    [InlineData("{U}{R}", "Instant", true, false, "4/3")]
    [InlineData("{R}{W}", "Creature", true, false, "3/2")]
    public void Shu_Yun_gives_double_strike_for_noncreature_spells(string mana, string type, bool yes, bool strikes, string size)
    {
        var game = Start(new Do("Mine", yes: yes));
        var it = Play(game, "Shu Yun, the Silent Tempest", "{2}{U}");
        var mine = Mine(game);
        var spell = Spell(game, "{1}", type, settle: false);
        Pool(game, mana);
        Settle(game);
        Assert.Equal((strikes, size, strikes ? 0 : 2), (Has(game, mine, "DoubleStrike"), PT(game, it), Left(game)));
        Assert.NotEqual(Zone.Stack, In(game, spell));
        Turn(game, P1);
        Assert.False(Has(game, mine, "DoubleStrike"));
    }

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(false, false, 2)]
    public void Consuls_Shieldguard_shields_another_attacker_for_energy(bool yes, bool shielded, int energy)
    {
        var game = Start(new Do("Consul's Shieldguard|Idle|Mine", yes: yes));
        var it = Play(game, "Consul's Shieldguard", "{3}{W}");
        Assert.Equal(2, Energy(game));
        var (mine, idle) = (Mine(game), Mine(game, name: "Idle"));
        Declare(game, it, mine);
        Assert.Equal((shielded, false, false, energy, "Mine"), (Has(game, mine, "Indestructible"), Has(game, it, "Indestructible"), Has(game, idle, "Indestructible"), Energy(game), Offer(game)));
        Turn(game, P1);
        Assert.False(Has(game, mine, "Indestructible"));
    }

    [Theory]
    [InlineData("{1}{W}", true, true, 2)]
    [InlineData("{1}{W}", false, false, 0)]
    [InlineData("{2}", true, false, 0)]
    public void Gryffwing_Cavalry_trains_and_lifts_an_attacker_without_wings(string mana, bool yes, bool flies, int spent)
    {
        var game = Start(new Do("Idle|Bird|Mine", yes: yes));
        var it = Play(game, "Gryffwing Cavalry", "{3}{W}");
        var (mine, bird) = (Mine(game, 3, 3), Mine(game, name: "Bird", keywords: "Flying"));
        Mine(game, name: "Idle");
        Sources(game, mana);
        Declare(game, it, mine, bird);
        Assert.Equal(("3/3", true, flies, spent, "Mine"), (PT(game, it), Has(game, it, "Flying"), Has(game, mine, "Flying"), Spent(game), Offer(game)));
        Turn(game, P1);
        Assert.Equal((false, "3/3"), (Has(game, mine, "Flying"), PT(game, it)));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard, true)]
    [InlineData(false, Zone.Battlefield, false)]
    public void Spiked_Ripsaw_cuts_a_forest_for_trample(bool yes, Zone forest, bool tramples)
    {
        var game = Start(new Do("Mine|Forest", yes: yes));
        var it = Play(game, "Spiked Ripsaw", "{2}{G}");
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var (land, plains) = (Put(game, "Forest"), Put(game, "Plains"));
        Tire(game, land, plains);
        OnlyAsASorcery(game, it, "{3}", "equip");
        Pay(game, it, "{3}", "equip");
        Assert.Equal("5/5; 2/2", Is(game, mine, other));
        Declare(game, mine);
        Assert.Equal((forest, Zone.Battlefield, tramples), (In(game, land), In(game, plains), Has(game, mine, "Trample")));
        Turn(game, P1);
        Assert.False(Has(game, mine, "Trample"));
        Fresh(game);
        Put(game, "Forest");
        Declare(game, other);
        Assert.Equal(1, On(game, "Plains"));
        Assert.Equal("5/5; 2/2", Is(game, mine, other));
    }

    [Theory]
    [InlineData(20, true, 18, true)]
    [InlineData(20, false, 20, false)]
    [InlineData(1, true, 1, false)]
    public void Arrogant_Poet_flies_for_two_life(int life, bool yes, int left, bool flies)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Arrogant Poet", "{1}{B}");
        Assert.Equal("2/1", PT(game, it));
        game.ChangeLife(P0, life - 20, "test");
        Declare(game, it);
        Assert.Equal((left, flies), (Life(game), Has(game, it, "Flying")));
        Turn(game, P1);
        Assert.False(Has(game, it, "Flying"));
    }

    [Theory]
    [InlineData("{1}{G}", true, true, false, "Battlefield,Graveyard")]
    [InlineData("{1}{G}", false, false, true, "Graveyard,Battlefield")]
    [InlineData("{2}", true, false, true, "Graveyard,Battlefield")]
    public void Spitting_Slug_or_what_it_fights_strikes_first(string mana, bool yes, bool mine, bool theirs, string zones)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Spitting Slug", "{1}{G}{G}");
        var (foe, second, idle) = (Foe(game, 4, 2), Foe(game, 0, 1, "Second"), Foe(game, name: "Idle"));
        Sources(game, mana);
        Declare(game, it);
        Blocks(game, (foe, it), (second, it));
        Assert.Equal((mine, theirs, theirs, false), (Has(game, it, "FirstStrike"), Has(game, foe, "FirstStrike"), Has(game, second, "FirstStrike"), Has(game, idle, "FirstStrike")));
        Strike(game);
        Assert.Equal(zones, Zones(game, it, foe));
        Turn(game, P1);
        Assert.False(Has(game, idle, "FirstStrike") || In(game, second) == Zone.Battlefield && Has(game, second, "FirstStrike"));
    }

    [Theory]
    [InlineData(true, "Battlefield,Graveyard")]
    [InlineData(false, "Graveyard,Battlefield")]
    public void Spitting_Slug_blocking_asks_the_same(bool yes, string zones)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "Spitting Slug");
        Sources(game, "{1}{G}");
        var (foe, other) = (Foe(game, 4, 2), Foe(game, 1, 1, "Other"));
        Turn(game, P1);
        Declare(game, foe, other);
        Blocks(game, (it, foe));
        Assert.Equal((yes, !yes, false), (Has(game, it, "FirstStrike"), Has(game, foe, "FirstStrike"), Has(game, other, "FirstStrike")));
        Strike(game);
        Assert.Equal(zones, Zones(game, it, foe));
    }

    [Theory]
    [InlineData("{1}", true, Zone.Battlefield)]
    [InlineData("{1}", false, Zone.Graveyard)]
    [InlineData("", true, Zone.Graveyard)]
    public void Estwald_Shieldbasher_outlives_its_attack_for_one_mana(string mana, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Estwald Shieldbasher", "{3}{W}");
        var foe = Foe(game, 3, 9);
        Sources(game, mana);
        Fight(game, [it], (foe, it));
        Assert.Equal((zone, 4), (In(game, it), Damage(game, foe)));
        if (zone != Zone.Battlefield) return;
        Assert.Equal((1, "4/2 Indestructible"), (Spent(game), Is(game, it)));
        Turn(game, P1);
        Assert.Equal("4/2", Is(game, it));
    }

    [Theory]
    [InlineData("Stone", true, "Graveyard,Battlefield", true)]
    [InlineData("Mine", true, "Battlefield,Graveyard", true)]
    [InlineData("Mine", false, "Battlefield,Battlefield", false)]
    public void Kill_Zone_Acrobat_leaps_over_a_sacrifice(string what, bool yes, string zones, bool flies)
    {
        var game = Start(new Do(what, yes: yes));
        var it = Play(game, "Kill-Zone Acrobat", "{2}{B}");
        var (stone, mine) = (Stone(game), Mine(game));
        Charm(game);
        Stone(game, P1, "Theirs");
        Declare(game, it);
        Assert.Equal((zones, flies, "3/2"), (Zones(game, stone, mine), Has(game, it, "Flying"), PT(game, it)));
        if (yes) Assert.Equal("Mine,Stone", Offer(game));
        Turn(game, P1);
        Assert.False(Has(game, it, "Flying"));
    }

    [Fact]
    public void Kill_Zone_Acrobat_cannot_sacrifice_itself()
    {
        var game = Start();
        var it = Put(game, "Kill-Zone Acrobat");
        Declare(game, it);
        Assert.Equal((Zone.Battlefield, false), (In(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Kabira_Evangel_protects_all_allies_from_a_color()
    {
        var game = Start(new Do(says: "Red"));
        var (ally, bear) = (Mine(game, name: "Ally", type: "Human Ally"), Mine(game));
        var it = Play(game, "Kabira Evangel", "{2}{W}");
        string Guarded(string color) => string.Concat(new[] { it, ally, bear }.Select(x => Now(game, x).Keywords.Any(k => k.StartsWith("Protection") && k.Contains(color, StringComparison.OrdinalIgnoreCase)) ? "P" : "-"));
        bool Burnt(ObjectId id)
        {
            var shock = Held(game, "Shock", P1);
            Pool(game, "{R}", P1);
            game.Emit(new PriorityGiven(P1));
            Of(game, P1).Picks["target"] = game.State.Object(id).Card.Name;
            game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == shock), P1);
            Settle(game);
            return In(game, id) == Zone.Graveyard || Damage(game, id) > 0;
        }
        Assert.Equal(("PP-", "---"), (Guarded("red"), Guarded("blue")));
        Assert.False(Burnt(ally));
        Turn(game, P1);
        Assert.Equal("---", Guarded("red"));
        Say(game, "color", "Blue");
        Come(game, Body("Comer", type: "Ally"), P1);
        Come(game, Bear);
        Assert.Equal("---", Guarded("blue"));
        Come(game, Body("Comer", type: "Ally"));
        Assert.Equal(("PP-", "---"), (Guarded("blue"), Guarded("red")));
        Turn(game, P0);
        Say(game, "color", "no");
        Come(game, Body("Comer", type: "Ally"));
        Assert.Equal("---", Guarded("blue"));
        Assert.True(Burnt(ally));
    }

    [Theory]
    [InlineData(true, true, "Graveyard,Exile", "1/1")]
    [InlineData(false, true, "Exile,Exile", "4/4")]
    [InlineData(true, false, "Hand,Exile", "4/4")]
    public void Wasteland_Strangler_processes_a_card_to_shrink_a_creature(bool yes, bool exiled, string zones, string size)
    {
        var game = Start(new Do("Foe", yes: yes));
        var foe = Foe(game, 4, 4);
        var (theirs, own) = (Put(game, Trick(), P1, exiled ? Zone.Exile : Zone.Hand), Put(game, Trick(name: "Own"), P0, Zone.Exile));
        var it = Play(game, "Wasteland Strangler", "{2}{B}");
        Assert.Equal((zones, size, "3/2 Colorless Creature Eldrazi Processor"), (Zones(game, theirs, own), PT(game, foe), Looks(game, it)));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, foe));
    }

    [Theory]
    [InlineData("{B}{R}", "3", "5/2", Zone.Battlefield)]
    [InlineData("{B}{R}", "1", "3/2", Zone.Battlefield)]
    [InlineData("{B}{R}", "no", "2/2", Zone.Battlefield)]
    [InlineData("{R}{R}", "2", "4/2", Zone.Graveyard)]
    public void Squealing_Devil_pays_x_for_strength_and_stays_for_black_mana(string mana, string x, string size, Zone zone)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Held(game, "Squealing Devil");
        foreach (var less in TooLittle("{1}{R}")) Assert.False(Castable(game, it, less));
        As(game, it, mana, settle: false);
        Say(game, "", x);
        Pool(game, "{B}{B}{B}");
        Settle(game);
        Assert.Equal((size, zone, x == "no" ? 3 : 3 - int.Parse(x)), (PT(game, mine), In(game, it), Left(game)));
        if (zone == Zone.Battlefield) Assert.Equal("2/1 Fear", Is(game, it));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(2, true, "2/2")]
    [InlineData(1, true, "3/3")]
    [InlineData(2, false, "4/4")]
    public void Nightshade_Assassin_reveals_black_cards_to_shrink_a_creature(int x, bool yes, string size)
    {
        var game = Start(new Do("Foe", yes: yes, number: x));
        var foe = Foe(game, 4, 4);
        foreach (var cost in new[] { "{B}", "{1}{B}", "{1}{G}" }) Held(game, Creature("Card", cost: cost));
        Say(game, "reveal", yes ? $"{x}" : "no");
        var it = Play(game, "Nightshade Assassin", "{2}{B}{B}");
        Assert.Equal((size, "2/1 FirstStrike", 3), (PT(game, foe), Is(game, it).Replace(",Madness", "").Replace("Madness,", ""), Hand(game)));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, foe));
    }

    [Theory]
    [InlineData("{1}{B}", Zone.Battlefield)]
    [InlineData("{1}{G}", Zone.Graveyard)]
    public void Nightshade_Assassin_discarded_is_cast_for_its_madness(string mana, Zone zone)
    {
        var game = Start();
        var it = Held(game, "Nightshade Assassin");
        game.Discard(P0, it);
        Assert.Equal(Zone.Exile, In(game, it));
        Pool(game, mana);
        Settle(game);
        Assert.Equal((zone, zone == Zone.Battlefield ? 0 : 2), (In(game, it), Left(game)));
    }

    [Theory]
    [InlineData(true, "5/5 Menace", 0)]
    [InlineData(false, "3/3 Menace", 1)]
    public void Bloodcrazed_Socialite_drinks_a_blood_token(bool yes, string size, int blood)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Bloodcrazed Socialite", "{3}{B}");
        Assert.Equal((1, "3/3 Menace"), (On(game, "Blood"), Is(game, it)));
        Token(game, Body("Other"));
        Declare(game, it);
        Assert.Equal((size, blood, 1), (Is(game, it), On(game, "Blood"), On(game, "Other")));
        Turn(game, P0);
        Assert.Equal("3/3 Menace", Is(game, it));
        if (yes) return;
        Junk(game);
        Pay(game, Tokens(game).Single(x => x.Card.Name == "Blood").Id, "{1}{T}");
        Assert.Equal(("1-1", 0), (Flow(game), On(game, "Blood")));
    }

    [Theory]
    [InlineData("sacrifice", "4/3", 0, 1)]
    [InlineData("discard", "4/3", 1, 0)]
    [InlineData("no", "2/3", 1, 1)]
    public void Contract_Hero_sacrifices_or_discards_for_two_power(string how, string size, int treasures, int held)
    {
        var game = Start(new Do(yes: how != "no", says: how));
        var it = Play(game, "Contract Hero", "{2}{R}");
        Assert.Equal((1, "2/3"), (On(game, "Treasure"), PT(game, it)));
        Junk(game);
        Declare(game, it);
        Assert.Equal((size, treasures, held), (PT(game, it), On(game, "Treasure"), Hand(game)));
        Turn(game, P1);
        Assert.Equal("2/3", PT(game, it));
    }

    [Theory]
    [InlineData(true, "4/2 Trample", 0)]
    [InlineData(false, "1/2 Trample", 1)]
    public void Furyblade_Vampire_rages_for_a_card(bool yes, string size, int held)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Furyblade Vampire", "{1}{R}");
        Turn(game, P1);
        Junk(game);
        Go(game, Step.BeginCombat);
        Assert.Equal(("1/2 Trample", 1), (Is(game, it), Hand(game)));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal((size, held), (Is(game, it), Hand(game)));
        Turn(game, P1);
        Assert.Equal("1/2 Trample", Is(game, it));
    }

    [Theory]
    [InlineData(3, "{1}{W}", "2/5; 2/2; 2/2", 3, "3/6; 3/3; 2/2", 0)]
    [InlineData(2, "{2}{W}", "2/5; 2/2; 2/2", 2, "2/5; 2/2; 2/2", 2)]
    [InlineData(0, "{4}{W}", "2/5; 2/2; 2/2", 0, "2/5; 2/2; 2/2", 0)]
    public void Sentry_Bot_is_cheaper_and_charged_for_each_attacker(int attackers, string mana, string before, int energy, string after, int left)
    {
        var game = Start();
        var mine = Mine(game);
        var foe = Foe(game);
        ObjectId[] raid = [.. Enumerable.Range(0, attackers).Select(_ => Foe(game, name: "Raider"))];
        var it = Held(game, "Sentry Bot");
        Turn(game, P1);
        if (attackers > 0) Declare(game, raid);
        foreach (var less in TooLittle(mana)) Assert.False(For(game, it, less), less);
        As(game, it, mana);
        Assert.Equal((before, energy), (Is(game, it, mine, foe).Replace(" Flash", ""), Energy(game)));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(energy, Energy(game));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal((after, left), (Is(game, it, mine, foe).Replace(" Flash", ""), Energy(game)));
    }

    [Theory]
    [InlineData(true, "Exile,Graveyard", 1)]
    [InlineData(false, "Graveyard,Graveyard", 0)]
    public void Forgotten_Harvest_exiles_a_land_for_a_counter(bool yes, string zones, int counters)
    {
        var game = Start(new Do("Mine", yes: yes));
        Play(game, "Forgotten Harvest", "{1}{G}");
        var mine = Mine(game);
        Foe(game);
        var (land, ox) = (Grave(game, "Swamp"), Grave(game, Creature("Ox")));
        Grave(game, "Swamp", P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, mine));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zones, counters, "Foe,Mine", 1), (Zones(game, land, ox), Counters(game, mine), Offer(game), Buried(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(counters, Counters(game, mine));
    }

    [Fact]
    public void Serene_Steward_turns_gained_life_into_a_counter_for_white_mana()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Serene Steward", "{1}{W}");
        var mine = Mine(game);
        Foe(game);
        Pool(game, "{W}{W}");
        Gain(game, 3);
        Assert.Equal((1, 1, "Foe,Mine,Serene Steward", "2/2"), (Counters(game, mine), Left(game), Offer(game), PT(game, it)));
        Gain(game, 3, P1);
        Gain(game, -1);
        Assert.Equal((1, 1), (Counters(game, mine), Left(game)));
        Say(game, "pay", "no");
        Gain(game, 1);
        Say(game, "pay", "yes");
        Pool(game, "{1}");
        Gain(game, 1);
        Assert.Equal((1, 1), (Counters(game, mine), Left(game)));
    }

    [Theory]
    [InlineData(true, "4/4 Flying", 4)]
    [InlineData(false, "", 0)]
    public void Workshop_Elders_animate_an_artifact_for_good(bool yes, string looks, int counters)
    {
        var game = Start(new Do("Robot|Stone", yes: yes));
        var it = Play(game, "Workshop Elders", "{6}{U}");
        var (stone, robot) = (Stone(game), Put(game, Thing("Robot", "{1}", "Artifact", "Creature"), P0));
        Stone(game, P1, "Theirs");
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(0, Counters(game, stone));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal((counters, "Stone", "2/2 Flying", "4/4"), (Counters(game, stone), Offer(game), Is(game, robot), Is(game, it)));
        Say(game, "", "no");
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((yes, looks), (Now(game, stone).Types.Contains("Creature"), yes ? Is(game, stone) : ""));
        Assert.Contains("Artifact", Now(game, stone).Types);
        Dies(game, it);
        Assert.Equal("2/2", Is(game, robot));
        if (yes) Assert.Equal("4/4", Is(game, stone));
    }

    [Fact]
    public void Durable_Handicraft_gives_counters_for_one_mana_and_then_one_to_all()
    {
        var game = Start();
        var old = Mine(game, name: "Old");
        var it = Play(game, "Durable Handicraft", "{1}{G}");
        Pool(game, "{1}");
        var foe = Come(game, Bear, P1);
        Stone(game);
        Settle(game);
        Assert.Equal(1, Left(game));
        var first = Come(game, Bear);
        Pool(game, "");
        var second = Come(game, Bear);
        Pool(game, "{1}");
        Say(game, "", "no");
        var third = Come(game, Bear);
        Assert.Equal("1,0,0,0,0", Counted(game, "+1/+1", first, second, third, old, foe));
        Pay(game, it, "{5}{G}");
        Assert.Equal((Zone.Graveyard, "2,1,1,1,0"), (In(game, it), Counted(game, "+1/+1", first, second, third, old, foe)));
    }

    [Theory]
    [InlineData("Theirs", true, "Graveyard,Exile", 1, false)]
    [InlineData("Own", true, "Exile,Graveyard", 1, false)]
    [InlineData("Own", false, "Graveyard,Graveyard", 0, true)]
    public void Entrails_Feaster_eats_from_any_graveyard_or_is_tapped(string what, bool yes, string zones, int counters, bool tapped)
    {
        var game = Start(new Do(what, yes: yes));
        var it = Play(game, "Entrails Feaster", "{B}");
        var (own, theirs) = (Grave(game, Creature("Own")), Grave(game, Creature("Theirs"), P1));
        Grave(game, Trick());
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((0, false), (Counters(game, it), Tapped(game, it)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zones, counters, tapped), (Zones(game, own, theirs), Counters(game, it), Tapped(game, it)));
    }

    [Fact]
    public void Entrails_Feaster_with_nothing_to_eat_is_tapped()
    {
        var game = Start();
        var it = Put(game, "Entrails Feaster");
        Grave(game, Trick());
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((0, true), (Counters(game, it), Tapped(game, it)));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard, 1, false)]
    [InlineData(false, Zone.Battlefield, 0, true)]
    public void Ravenous_Vampire_eats_flesh_but_no_machine_or_is_tapped(bool yes, Zone zone, int counters, bool tapped)
    {
        var game = Start(new Do("Robot|Mine", yes: yes));
        var it = Play(game, "Ravenous Vampire", "{3}{B}{B}");
        var (mine, robot) = (Mine(game), Put(game, Thing("Robot", "{1}", "Artifact", "Creature"), P0));
        Assert.Equal("3/3 Flying", Is(game, it));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zone, Zone.Battlefield, counters, tapped), (In(game, mine), In(game, robot), Counters(game, it), Tapped(game, it)));
    }

    [Fact]
    public void Charnel_Troll_must_eat_from_your_graveyard_and_starves_without_food()
    {
        var game = Start();
        var it = Play(game, "Charnel Troll", "{1}{B}{G}");
        Assert.Equal("4/4 Trample", Is(game, it));
        var (ox, theirs) = (Grave(game, Creature("Ox")), Grave(game, Creature("Theirs"), P1));
        var trick = Grave(game, Trick());
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, ox));
        Say(game, "", "no");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("Exile,Graveyard,Graveyard", 1), (Zones(game, ox, theirs, trick), Counters(game, it)));
        Junk(game);
        Assert.False(Offered(game, it, "{B}{G}"));
        var held = Held(game, Creature("Held"));
        Pay(game, it, "{B}{G}");
        Assert.Equal((Zone.Graveyard, 2, 1), (In(game, held), Counters(game, it), Hand(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Exile, 3), (In(game, held), Counters(game, it)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Trick:1:Instant Ox:2 Forest", true, "Trick", "Forest,Ox", 0)]
    [InlineData("Trick:1:Instant Ox:2 Forest", false, "", "Forest,Ox,Trick", 1)]
    [InlineData("Ox:2 Forest Ox:2", true, "", "Forest,Ox,Ox", 1)]
    public void Fallaji_Archaeologist_takes_a_spell_or_a_counter(string cards, bool yes, string hand, string grave, int counters)
    {
        var game = Start(new Do(yes: yes, few: !yes));
        Say(game, "put", yes ? "Trick" : "no");
        Grave(game, Trick(name: "Old"), P1);
        Deck(game, cards);
        var it = Play(game, "Fallaji Archaeologist", "{1}{U}");
        Assert.Equal((hand, grave, counters, $"{counters}/{3 + counters}"), (HandOf(game), GraveOf(game), Counters(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Turntimber_Ranger_calls_a_wolf_for_each_ally(bool yes, int each)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Turntimber Ranger", "{3}{G}{G}");
        int Wolves() => Tokens(game).Count(x => Looks(game, x.Id) == "2/2 Green Creature Wolf");
        Assert.Equal((each, each), (Wolves(), Counters(game, it)));
        Come(game, Bear);
        Come(game, Body("Comer", type: "Ally"), P1);
        Assert.Equal((each, each), (Wolves(), Counters(game, it)));
        Come(game, Body("Comer", type: "Elf Ally"));
        Assert.Equal((2 * each, 2 * each), (Wolves(), Counters(game, it)));
    }

    [Theory]
    [InlineData(true, 1, "3/2 Menace", "Junk")]
    [InlineData(false, 1, "2/1 Menace", "")]
    [InlineData(true, 0, "2/1 Menace", "")]
    public void Scarlet_Spider_may_discard_for_a_counter(bool yes, int held, string size, string grave)
    {
        var game = Start(new Do(yes: yes));
        for (var i = 0; i < held; i++) Junk(game);
        var it = Play(game, "Scarlet Spider, Kaine", "{B}{R}");
        Assert.Equal((size, grave), (Is(game, it), GraveOf(game)));
    }

    [Theory]
    [InlineData("{B}")]
    [InlineData("{R}")]
    public void Scarlet_Spider_has_mayhem_for_either_color(string mana)
    {
        var game = Start();
        var (old, it) = (Grave(game, "Scarlet Spider, Kaine"), Held(game, "Scarlet Spider, Kaine"));
        game.Discard(P0, it);
        Settle(game);
        Assert.False(For(game, old, mana) || For(game, it, "{1}"));
        As(game, it, mana, "with mayhem");
        Assert.Equal(Zone.Battlefield, In(game, it));
        var late = Held(game, "Scarlet Spider, Kaine");
        game.Discard(P0, late);
        Turn(game, P0);
        Assert.False(For(game, late, mana));
    }

    [Theory]
    [InlineData(true, 1, 0, 14)]
    [InlineData(false, 0, 2, 16)]
    public void Scrapper_Champion_spends_energy_to_grow(bool yes, int counters, int energy, int life)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Scrapper Champion", "{3}{R}");
        Assert.Equal((2, "2/2 DoubleStrike"), (Energy(game), Is(game, it)));
        Fight(game, [it]);
        Assert.Equal((counters, energy, life), (Counters(game, it), Energy(game), Life(game, P1)));
        Fresh(game);
        Fight(game, [it]);
        Assert.Equal((1, 0), (Counters(game, it) + Energy(game) / 2, 0));
    }

    [Theory]
    [InlineData("{2}{G}", true, 6)]
    [InlineData("{2}{G}", false, 0)]
    [InlineData("{3}", true, 0)]
    public void Vorosh_gains_six_counters_for_mana(string mana, bool yes, int counters)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Vorosh, the Hunter", "{3}{B}{G}{U}");
        Assert.Equal("6/6 Flying", Is(game, it));
        Sources(game, mana);
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(0, Counters(game, it));
        Fight(game, [it]);
        Assert.Equal((13, counters, counters / 2), (Life(game, P1), Counters(game, it), Spent(game)));
    }

    [Fact]
    public void Oreplate_Pangolin_grows_for_other_artifacts_of_yours()
    {
        var game = Start();
        var it = Enters(game, "Oreplate Pangolin", "{1}{R}", "{1}");
        Come(game, Thing("Stone", "{2}", "Artifact"), P1);
        Come(game, Bear);
        Assert.Equal((0, 1, "2/2"), (Counters(game, it), Left(game), PT(game, it)));
        Come(game, Thing("Stone", "{2}", "Artifact"));
        Assert.Equal((1, 0), (Counters(game, it), Left(game)));
        Come(game, Thing("Stone", "{2}", "Artifact"));
        Pool(game, "{1}");
        Say(game, "", "no");
        Come(game, Thing("Stone", "{2}", "Artifact"));
        Assert.Equal((1, 1), (Counters(game, it), Left(game)));
    }

    [Fact]
    public void Purraj_strikes_first_in_attack_and_grows_for_any_black_spell()
    {
        var game = Start();
        var it = Play(game, "Purraj of Urborg", "{3}{B}{B}");
        Assert.Equal("2/3", Is(game, it));
        void Casting(string cost, PlayerId by, string left)
        {
            Spell(game, cost, by: by, settle: false);
            Pool(game, left);
            Settle(game);
        }
        Casting("{B}", P0, "{B}");
        Casting("{1}{B}", P1, "{B}");
        Assert.Equal((2, 0), (Counters(game, it), Left(game)));
        Casting("{U}", P0, "{B}");
        Casting("{B}", P0, "{1}");
        Say(game, "", "no");
        Casting("{B}", P0, "{B}");
        Assert.Equal(2, Counters(game, it));
        Declare(game, it);
        Assert.Equal("4/5 FirstStrike", Is(game, it));
        Turn(game, P1);
        Declare(game, Foe(game));
        Assert.Equal("4/5", Is(game, it));
    }

    [Theory]
    [InlineData(true, 1, Zone.Graveyard, "1-0")]
    [InlineData(false, 0, Zone.Battlefield, "0-0")]
    public void High_Society_Hunter_feeds_in_attack_and_draws_for_the_dead(bool yes, int counters, Zone zone, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "High-Society Hunter", "{3}{B}{B}");
        Assert.Equal("5/3 Flying", Is(game, it));
        var mine = Mine(game);
        Stone(game);
        Declare(game, it);
        Assert.Equal((counters, zone, flow, Zone.Battlefield), (Counters(game, it), In(game, mine), Flow(game), In(game, it)));
        var drawn = Hand(game);
        Dies(game, Token(game, Body("Token")));
        Assert.Equal(drawn, Hand(game));
        Dies(game, Foe(game));
        Assert.Equal(drawn + 1, Hand(game));
        Dies(game, it);
        Assert.Equal(drawn + 1, Hand(game));
    }

    [Theory]
    [InlineData("Mine", true, "Graveyard,Battlefield,Battlefield", 2)]
    [InlineData("Forest", true, "Battlefield,Graveyard,Battlefield", 2)]
    [InlineData("Mine", false, "Battlefield,Battlefield,Battlefield", 0)]
    [InlineData("Harvester Troll", true, "Battlefield,Battlefield,Graveyard", 0)]
    public void Harvester_Troll_reaps_a_creature_or_a_land(string what, bool yes, string zones, int counters)
    {
        var game = Start(new Do(what, yes: yes));
        var (mine, land) = (Mine(game), Put(game, "Forest"));
        Tire(game, land);
        Stone(game);
        var it = Play(game, "Harvester Troll", "{3}{G}");
        Assert.Equal(zones, Zones(game, mine, land, it));
        if (In(game, it) == Zone.Battlefield) Assert.Equal((counters, $"{2 + counters}/{3 + counters}"), (Counters(game, it), PT(game, it)));
        if (yes) Assert.Equal("Forest,Harvester Troll,Mine", Offer(game));
    }

    [Fact]
    public void Ruthless_Sniper_shoots_once_for_each_card_cycled_or_discarded()
    {
        var game = Start(new Do("Foe"));
        Play(game, "Ruthless Sniper", "{B}");
        var foe = Foe(game, 5, 5);
        Pool(game, "{2}");
        game.Discard(P0, Junk(game));
        Settle(game);
        Assert.Equal((1, 1), (Counters(game, foe, "-1/-1"), Left(game)));
        game.Discard(P1, Junk(game, P1));
        Settle(game);
        Assert.Equal((1, 1), (Counters(game, foe, "-1/-1"), Left(game)));
        var cycler = Held(game, "Striped Riverwinder");
        Sources(game, "{3}");
        Pool(game, "{U}");
        game.Take(Abilities(game, cycler).Single(), P0);
        Settle(game);
        Assert.Equal((2, 1), (Counters(game, foe, "-1/-1"), Spent(game)));
        Say(game, "pay", "no");
        game.Discard(P0, Junk(game));
        Settle(game);
        Assert.Equal((2, 1), (Counters(game, foe, "-1/-1"), Spent(game)));
    }

    [Fact]
    public void Chitterspitter_feeds_tokens_to_its_squirrels()
    {
        var game = Start(new Do("Token|Squirrel"));
        var it = Play(game, "Chitterspitter", "{2}{G}");
        Pay(game, it, "{G}{T}");
        var squirrel = Tokens(game).Single().Id;
        Assert.Equal("1/1 Green Creature Squirrel", Looks(game, squirrel));
        var (token, nontoken) = (Token(game, Body("Token")), Mine(game));
        var foe = Foe(game, type: "Squirrel");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "acorn"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, "2/2; 2/2; 2/2"), (Counters(game, it, "acorn"), Is(game, squirrel, nontoken, foe)));
        Assert.Equal(2, Of(game).Asked.OfType<ChooseTargets>().Last().Candidates.Count);
        Assert.DoesNotContain(Tokens(game), x => x.Id == token);
        Say(game, "", "no");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, 1), (Counters(game, it, "acorn"), Tokens(game).Count));
        Say(game, "", "yes");
        Turn(game, P0, Step.Upkeep);
        Turn(game, P0, Step.Untap, Step.Upkeep, Step.Main1);
        Assert.Equal((2, 0), (Counters(game, it, "acorn"), Tokens(game).Count));
        Pay(game, it, "{G}{T}");
        Assert.Equal("3/3", PT(game, Tokens(game).Single().Id));
    }

    [Theory]
    [InlineData(20, true, 17, 3)]
    [InlineData(20, false, 20, 0)]
    [InlineData(2, true, 2, 0)]
    public void Madame_Null_pays_life_for_as_many_counters(int life, bool yes, int left, int counters)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Madame Null, Power Broker", "{2}{B}");
        Assert.Equal(("1/3 Deathtouch", 20), (Is(game, it), Life(game)));
        game.ChangeLife(P0, life - 20, "test");
        Come(game, Body("Theirs", 3, 3), P1);
        Assert.Equal(life, Life(game));
        var mine = Come(game, Body("Comer", 3, 1));
        Assert.Equal((left, counters, 0), (Life(game), Counters(game, mine), Counters(game, it)));
    }

    [Fact]
    public void Madame_Null_counts_the_power_as_the_ability_resolves()
    {
        var game = Start();
        Put(game, "Madame Null, Power Broker");
        var mine = Put(game, Body("Comer", 3, 1), P0);
        Before(game, () => game.Emit(new CountersChanged(mine, "+1/+1", 2)));
        Assert.Equal((15, 7), (Life(game), Counters(game, mine)));
    }

    [Theory]
    [InlineData(3, "9/9 Trample", "0,0")]
    [InlineData(1, "5/5 Trample", "0,2")]
    [InlineData(0, "3/3 Trample", "1,2")]
    public void Galloping_Lizrog_takes_counters_and_doubles_them(int taken, string size, string left)
    {
        var game = Start(new Do(number: taken, yes: taken > 0));
        var (one, two, foe) = (Mine(game, name: "One"), Mine(game, name: "Two"), Foe(game));
        Count(game, one, "+1/+1", 1);
        Count(game, two, "+1/+1", 2);
        Count(game, foe, "+1/+1", 2);
        if (taken == 1) Say(game, "Two", "0");
        var it = Play(game, "Galloping Lizrog", "{3}{G}{U}");
        Assert.Equal((size, 3 - taken, 2), (Is(game, it), Counters(game, one) + Counters(game, two), Counters(game, foe)));
        Assert.Equal(left, Counted(game, "+1/+1", one, two));
    }

    [Theory]
    [InlineData(true, 16)]
    [InlineData(false, 20)]
    public void Impulsive_Maneuvers_flips_double_or_nothing_for_any_attacker(bool won, int life)
    {
        var game = Start();
        Play(game, "Impulsive Maneuvers", "{2}{R}{R}");
        var (mine, foe) = (Mine(game), Foe(game));
        Toss(game, won);
        Fight(game, [mine]);
        Assert.Equal(life, Life(game, P1));
        // Only the next combat damage: what else it deals this turn is as it was.
        Hit(game, mine, P1, 2);
        Assert.Equal(life - 2, Life(game, P1));
        Turn(game, P1);
        Toss(game, won);
        Fight(game, [foe]);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Impulsive_Maneuvers_flips_for_each_attacker_by_itself()
    {
        var game = Start();
        Put(game, "Impulsive Maneuvers");
        Fight(game, [Mine(game), Mine(game), Mine(game)]);
        var won = game.Log.OfType<Core.ChoiceMade>().Count(x => x.Prompt == "flip" && x.Choice == "won");
        Assert.Equal(3, game.Log.OfType<Core.ChoiceMade>().Count(x => x.Prompt == "flip"));
        Assert.Equal(20 - 4 * won, Life(game, P1));
    }

    [Theory]
    [InlineData(true, 15, 20)]
    [InlineData(false, 20, 15)]
    public void Goblin_Psychopath_hurts_you_on_a_lost_flip(bool won, int theirs, int yours)
    {
        var game = Start();
        var it = Play(game, "Goblin Psychopath", "{3}{R}");
        Toss(game, won);
        Fight(game, [it]);
        Assert.Equal((theirs, yours), (Life(game, P1), Life(game)));
        Turn(game, P1);
        var foe = Foe(game, 2, 6);
        game.Emit(new Untapped(it));
        Toss(game, won);
        Fight(game, [foe], (it, foe));
        Assert.Equal((won ? 5 : 0, won ? yours : yours - 5), (Damage(game, foe), Life(game)));
        Hit(game, it, P1, 1);
        Assert.Equal(theirs - 1, Life(game, P1));
    }

    [Theory]
    [InlineData("{1}{C}", true, 1, Zone.Graveyard, 0)]
    [InlineData("{1}{C}", false, 2, Zone.Battlefield, 2)]
    [InlineData("{B}{B}", true, 2, Zone.Battlefield, 2)]
    public void Bearer_of_Silence_takes_a_creature_as_it_is_cast(string mana, bool yes, int creatures, Zone zone, int left)
    {
        var game = Start(new Do(yes: yes), new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Bearer of Silence", "{1}{B}", settle: false);
        Pool(game, mana);
        Top1(game);
        Assert.Equal((Zone.Stack, creatures, zone, left), (In(game, it), game.State.Battlefield.Count(x => x.Controller == P1), In(game, foe), Left(game)));
        Settle(game);
        Assert.Equal(("2/1 Colorless Creature Eldrazi", true, Zone.Battlefield), (Looks(game, it), Has(game, it, "Flying"), In(game, other)));
        Turn(game, P1);
        var bird = Foe(game, 1, 1, "Bird", keywords: "Flying");
        Declare(game, bird);
        Assert.Equal("", Blocks(game, (it, bird)));
    }

    [Theory]
    [InlineData("Creature", true, "Battlefield,Graveyard,Graveyard,Battlefield")]
    [InlineData("Artifact", true, "Battlefield,Battlefield,Battlefield,Graveyard")]
    [InlineData("Creature", false, "Battlefield,Battlefield,Battlefield,Battlefield")]
    public void World_Queller_has_each_player_sacrifice_a_permanent_of_a_type(string type, bool yes, string zones)
    {
        var game = Start(new Do("Mine", yes: yes, says: type), new Do("Foe"));
        var it = Play(game, "World Queller", "{3}{W}{W}");
        ObjectId[] all = [it, Mine(game), Foe(game), Stone(game, P1)];
        var spared = Foe(game, name: "Spared");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, all));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zones, Zone.Battlefield, "4/4"), (Zones(game, all), In(game, spared), PT(game, it)));
    }

    [Theory]
    [InlineData("{B}", true, 18, Zone.Graveyard)]
    [InlineData("{B}", false, 20, Zone.Battlefield)]
    [InlineData("{G}", true, 22, Zone.Battlefield)]
    [InlineData("{G}", false, 20, Zone.Battlefield)]
    [InlineData("{B}{G}", true, 20, Zone.Graveyard)]
    [InlineData("{U}", true, 20, Zone.Battlefield)]
    public void Savra_rewards_sacrificed_black_and_green_creatures(string color, bool yes, int life, Zone foe)
    {
        var game = Start(new Do("Victim", yes: yes), new Do("Foe"));
        Play(game, "Savra, Queen of the Golgari", "{2}{B}{G}");
        var seer = Put(game, "Viscera Seer");
        var victim = Mine(game, name: "Victim", cost: color);
        var (theirs, spared, mine) = (Foe(game), Foe(game, name: "Spared"), Mine(game));
        Dies(game, Mine(game, name: "Dead", cost: "{B}{G}"));
        Assert.Equal(20, Life(game));
        Pay(game, seer);
        Assert.Equal((Zone.Graveyard, life, foe, "Battlefield,Battlefield"), (In(game, victim), Life(game), In(game, theirs), Zones(game, spared, mine)));
    }

    [Fact]
    public void Eldrazi_Monument_wants_a_creature_each_upkeep()
    {
        var game = Start(new Do("One|Two"));
        var (one, two, foe) = (Mine(game, name: "One"), Mine(game, name: "Two"), Foe(game));
        var it = Play(game, "Eldrazi Monument", "{5}");
        Assert.Equal("3/3 Flying,Indestructible; 3/3 Flying,Indestructible; 2/2", Is(game, one, two, foe));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, one));
        Say(game, "", "no");
        Turn(game, P0, Step.Upkeep);
        Assert.Single(new[] { one, two }, x => In(game, x) == Zone.Graveyard);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, one, two, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("Graveyard,Battlefield", Zones(game, it, foe));
    }

    [Theory]
    [InlineData(true, "Graveyard,Battlefield,Battlefield,Library", "TT")]
    [InlineData(false, "Battlefield,Library,Library,Library", "UU")]
    public void Springbloom_Druid_trades_a_land_for_two(bool yes, string zones, string turned)
    {
        var game = Start(new Do("Plains|Swamp|Island", yes: yes));
        var (land, mine) = (Put(game, "Plains"), Mine(game));
        Tire(game, land);
        var deck = Deck(game, "Swamp Island Ox:2");
        var it = Play(game, "Springbloom Druid", "{2}{G}");
        Assert.Equal((zones, turned, Zone.Battlefield, "1/1"), (Zones(game, land, deck[0], deck[1], deck[2]), Turned(game, deck[0], deck[1]), In(game, mine), PT(game, it)));
        if (yes) Assert.DoesNotContain("Ox", Offer(game));
    }

    [Theory]
    [InlineData(true, "Graveyard,Library,Battlefield,Library")]
    [InlineData(false, "Battlefield,Library,Library,Library")]
    public void Enigmatic_Incarnation_turns_an_enchantment_into_the_next_creature(bool yes, string zones)
    {
        var game = Start(new Do("Charm|Two|Four|Three", yes: yes));
        var it = Play(game, "Enigmatic Incarnation", "{2}{G}{U}");
        var deck = Deck(game, "Two:2 Three:3 Four:4 Rune:3:Sorcery");
        Turn(game, P0, Step.End);
        Assert.Equal("Battlefield,Library", Zones(game, it, deck[1]));
        var charm = Charm(game);
        Turn(game, P1, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, charm));
        Turn(game, P0, Step.End);
        Assert.Equal((zones, Zone.Battlefield), (Zones(game, charm, deck[0], deck[1], deck[2]), In(game, it)));
    }

    static CardDefinition Gear(string name, string cost) => Thing(name, cost, "Artifact") with { Subtypes = ["Equipment"] };

    [Theory]
    [InlineData("2", "Three|Two|One", "Library,Battlefield,Library", 1)]
    [InlineData("3", "Three|Two|One", "Battlefield,Library,Library", 0)]
    [InlineData("no", "Three|Two|One", "Library,Library,Library", 3)]
    public void Taj_Nar_Swordsmith_forges_equipment_for_x(string x, string wants, string zones, int left)
    {
        var game = Start(new Do(wants));
        ObjectId[] gear = [Top(game, Gear("Three", "{3}")), Top(game, Gear("Two", "{2}")), Top(game, Gear("One", "{1}"))];
        Top(game, Thing("Zero", "{0}", "Artifact"));
        Say(game, "X", x);
        var it = Enters(game, "Taj-Nar Swordsmith", "{3}{W}", "{3}");
        Assert.Equal((zones, left, "2/3"), (Zones(game, gear), Left(game), PT(game, it)));
        if (x == "2") Assert.Equal("One,Two", Offer(game));
    }

    [Theory]
    [InlineData("{1}{G}", true, 2, 0)]
    [InlineData("{1}{G}", false, 1, 2)]
    [InlineData("{2}", true, 1, 2)]
    public void Llanowar_Sentinel_calls_its_like(string mana, bool yes, int sentinels, int left)
    {
        var game = Start(new Do(yes: yes));
        Top(game, "Llanowar Sentinel");
        Deck(game, "Ox:1");
        var it = Enters(game, "Llanowar Sentinel", "{2}{G}", mana);
        Assert.Equal((sentinels, left, "2/3", sentinels), (On(game, "Llanowar Sentinel"), Left(game), PT(game, it), game.State.Battlefield.Count()));
    }

    [Theory]
    [InlineData(true, 1, "Ox", "Junk")]
    [InlineData(false, 1, "Junk", "")]
    [InlineData(true, 0, "", "")]
    public void Formidable_Speaker_trades_a_card_for_a_creature_and_untaps_another_permanent(bool yes, int held, string hand, string grave)
    {
        var game = Start(new Do("Rune|Ox|Stone", yes: yes));
        Deck(game, "Rune:1:Instant Ox:2");
        for (var i = 0; i < held; i++) Junk(game);
        var it = Play(game, "Formidable Speaker", "{2}{G}");
        Assert.Equal((hand, grave, "2/4"), (HandOf(game), GraveOf(game), PT(game, it)));
        var stone = Stone(game, P1);
        Tire(game, stone);
        Pay(game, it, "{1}{T}");
        Assert.Equal(("UT", "Stone"), (Turned(game, stone, it), Offer(game)));
    }

    [Theory]
    [InlineData("{G}", true, "Swamp", 0)]
    [InlineData("{G}", false, "", 1)]
    [InlineData("{1}", true, "", 1)]
    public void Subway_Train_fetches_a_land_and_is_crewed_by_two(string mana, bool yes, string hand, int left)
    {
        var game = Start(new Do("Ox|Swamp|Crew", yes: yes));
        Deck(game, "Ox:2 Swamp");
        var it = Enters(game, "Subway Train", "{2}", mana);
        Assert.Equal((hand, left, false), (HandOf(game), Left(game), Now(game, it).Types.Contains("Creature")));
        Mine(game, 1, 1, "Weak");
        Assert.False(Offered(game, it, "", "crew"));
        var crew = Mine(game, 2, 2, "Crew");
        Pay(game, it, "", "crew");
        Assert.Equal(("3/1 Colorless Artifact Creature Vehicle", true), (Looks(game, it), Tapped(game, crew)));
        Turn(game, P1);
        Assert.DoesNotContain("Creature", Now(game, it).Types);
    }

    [Theory]
    [InlineData(true, Zone.Graveyard, "Fiend")]
    [InlineData(false, Zone.Battlefield, "")]
    public void Blood_Speaker_dies_for_a_demon_and_returns_with_it(bool yes, Zone zone, string hand)
    {
        var game = Start(new Do("Ox|Fiend", yes: yes));
        var it = Play(game, "Blood Speaker", "{3}{B}");
        Top(game, Body("Fiend", 5, 5, "Demon"));
        Deck(game, "Ox:2");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zone, hand), (In(game, it), HandOf(game)));
        Come(game, Bear);
        Come(game, Body("Theirs", type: "Demon"), P1);
        Assert.Equal(zone, In(game, it));
        Come(game, Body("Fiend", 5, 5, "Demon"));
        Assert.Equal(yes ? Zone.Hand : Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(true, "Siege", "Junk,Junk", 1)]
    [InlineData(false, "Junk,Junk", "", 0)]
    public void Invasion_of_Ergamon_gives_a_treasure_and_defeated_Truga_finds_a_land_or_battle(bool yes, string hand, string grave, int drawn)
    {
        var game = Start(new Do("Junk|Ox|Siege", yes: yes));
        Junk(game);
        if (!yes) Junk(game);
        Deck(game, "Junk:1:Sorcery Ox:2 Siege:2:Battle");
        var it = Play(game, "Invasion of Ergamon // Truga Cliffcharger", "{R}{G}");
        Assert.Equal((1, $"{drawn}-{drawn}", 5), (On(game, "Treasure"), Flow(game), Counters(game, it, "defense")));
        Count(game, it, "defense", -5);
        if (!yes)
        {
            Assert.Equal((Zone.Exile, hand), (In(game, it), HandOf(game)));
            return;
        }
        Assert.Equal(("3/4 Trample", hand, grave), (Is(game, it), HandOf(game), GraveOf(game)));
        Assert.DoesNotContain("Ox", Offer(game));
    }

    [Theory]
    [InlineData(true, 18, "Prize")]
    [InlineData(false, 20, "A")]
    public void Bringer_of_the_Black_Dawn_costs_five_colors_and_tutors_for_two_life(bool yes, int life, string top)
    {
        var game = Start(new Do("Prize", yes: yes));
        Assert.True(Castable(game, Held(game, "Bringer of the Black Dawn"), "{7}{B}{B}"));
        var card = Held(game, "Bringer of the Black Dawn");
        foreach (var less in TooLittle("{W}{U}{B}{R}{G}")) Assert.False(For(game, card, less));
        var it = As(game, card, "{W}{U}{B}{R}{G}");
        Assert.Equal("5/5 Trample", Is(game, it));
        Deck(game, "A:1 B:1 C:1 Prize:9:Artifact");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(20, Life(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((life, top, 44, 1), (Life(game), game.State.Object(game.P0().Library[0]).Card.Name, Library(game), Hand(game)));
    }

    static void EndOfStep(Game game) => typeof(Game).GetMethod("EmptyPools", Hidden).Invoke(game, null);

    [Theory]
    [InlineData(false, "A|B", "2-2", 2)]
    [InlineData(true, "A|B", "2-2", 2)]
    [InlineData(false, "A|B|C", "3-3", 3)]
    [InlineData(false, "", "0-0", 0)]
    public void Neheb_turns_discarded_cards_into_cards_and_lasting_red_mana(bool walker, string wants, string flow, int mana)
    {
        var game = Start(new Do(wants, few: true, yes: wants != ""));
        var it = Play(game, "Neheb, Dreadhorde Champion", "{2}{R}{R}");
        Assert.Equal("5/4 Trample", Is(game, it));
        foreach (var name in new[] { "A", "B", "C" }) Junk(game, name: name);
        if (walker) Smite(game, it, Put(game, Thing("Walker", "{3}", "Planeswalker") with { Loyalty = 9 }, P1));
        else Fight(game, [it]);
        Settle(game);
        Assert.Equal((flow, mana, walker ? 20 : 15), (Flow(game), Left(game), Life(game, P1)));
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        EndOfStep(game);
        Assert.Equal((mana, mana), (Left(game), game.P0().Pool.Of(Color.Red)));
        Turn(game, P1);
        EndOfStep(game);
        Assert.Equal(0, Left(game));
    }

    static void Smite(Game game, ObjectId source, ObjectId to) => game.DealDamage(source, TargetRef.Of(to), Now(game, source).Power, true);

    [Fact]
    public void Neheb_hitting_a_creature_gives_nothing()
    {
        var game = Start();
        var it = Put(game, "Neheb, Dreadhorde Champion");
        Junk(game);
        Fight(game, [it], (Foe(game, 1, 9), it));
        Assert.Equal(("0-0", 0), (Flow(game), Left(game)));
    }

    [Theory]
    [InlineData(6, true, 8, 2)]
    [InlineData(6, false, 14, 8)]
    [InlineData(5, true, 14, 7)]
    public void Lightning_Runner_fights_again_for_eight_energy(int energy, bool yes, int life, int left)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Lightning Runner", "{3}{R}{R}");
        Assert.Equal("2/2 DoubleStrike,Haste", Is(game, it));
        Mine(game);
        game.Emit(new EnergyChanged(P0, energy));
        All(game);
        game.PlayTurn(P0);
        Assert.Equal((life, left), (Life(game, P1), Energy(game)));
    }

    [Theory]
    [InlineData("Lightning Runner", "{3}{R}{R}", "UUU", 2)]
    [InlineData("Hellkite Charger", "{4}{R}{R}", "UUT", 6)]
    public void Untaps_all_or_only_what_attacks(string card, string mana, string turned, int left)
    {
        var game = Start();
        var it = Play(game, card, mana);
        var (mine, idle) = (Mine(game), Mine(game, name: "Idle"));
        game.Emit(new EnergyChanged(P0, card == "Lightning Runner" ? 8 : 6));
        Combat(game, Step.BeginCombat, [it, mine]);
        Tire(game, idle);
        Pool(game, "{5}{R}{R}");
        Combat(game, Step.DeclareAttackers, [it, mine]);
        Assert.Equal((turned, left), (Turned(game, it, mine, idle), Energy(game)));
    }

    [Theory]
    [InlineData("{5}{R}{R}", true, 6, 7)]
    [InlineData("{5}{R}{R}", false, 13, 0)]
    [InlineData("{6}{R}", true, 13, 0)]
    public void Hellkite_Charger_pays_for_another_combat(string mana, bool yes, int life, int spent)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Hellkite Charger", "{4}{R}{R}");
        Assert.Equal("5/5 Flying,Haste", Is(game, it));
        Mine(game);
        Sources(game, mana);
        All(game);
        game.PlayTurn(P0);
        Assert.Equal((life, spent), (Life(game, P1), Spent(game)));
    }

    [Theory]
    [InlineData("{4}{W}", true, "6/5 White Creature Angel Warrior", 0)]
    [InlineData("{4}{W}", false, "", 5)]
    [InlineData("{5}", true, "", 5)]
    public void Valkyries_Sword_comes_with_an_angel(string mana, bool yes, string made, int left)
    {
        var game = Start(new Do("Mine", yes: yes));
        var mine = Mine(game);
        var it = Enters(game, "Valkyrie's Sword", "{1}{W}", mana);
        Assert.Equal((made, left), (Made(game), Left(game)));
        if (made != "")
        {
            Assert.Equal((ObjectId?)Tokens(game)[0].Id, game.State.Object(it).AttachedTo);
            Assert.Equal("6/5 Flying,Vigilance", Is(game, Tokens(game)[0].Id));
        }
        Pay(game, it, "{3}", "equip");
        Assert.Equal("4/3", PT(game, mine));
        if (made != "") Assert.Equal("4/4", PT(game, Tokens(game)[0].Id));
    }

    [Theory]
    [InlineData("{3}{U}", true, "4/5 Blue Creature Giant Wizard", 0)]
    [InlineData("{3}{U}", false, "", 4)]
    [InlineData("{4}", true, "", 4)]
    public void Giants_Amulet_comes_with_a_giant_and_hides_what_is_untapped(string mana, bool yes, string made, int left)
    {
        var game = Start(new Do("Mine", yes: yes), new Do("Mine"));
        var mine = Mine(game);
        var it = Enters(game, "Giant's Amulet", "{U}", mana);
        Assert.Equal((made, left), (Made(game), Left(game)));
        if (made != "") Assert.Equal((ObjectId?)Tokens(game)[0].Id, game.State.Object(it).AttachedTo);
        Pay(game, it, "{2}", "equip");
        Assert.Equal("2/3", PT(game, mine));
        Cast(game, "Shock", P1);
        Assert.DoesNotContain("Mine", Offer(game, who: P1));
        Tire(game, mine);
        Cast(game, "Shock", P1);
        Assert.Contains("Mine", Offer(game, who: P1));
        Assert.Equal(2, Damage(game, mine));
    }

    [Theory]
    [InlineData(true, 17, Zone.Battlefield)]
    [InlineData(false, 20, Zone.Graveyard)]
    public void Lorcan_buys_creatures_from_an_opponents_graveyard(bool yes, int life, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Lorcan, Warlock Collector", "{5}{B}{B}");
        Assert.Equal("6/6 Flying", Is(game, it));
        var ox = Deck(game, "Ox:3", P1)[0];
        Dies(game, ox);
        Assert.Equal((life, zone), (Life(game), In(game, ox)));
        if (yes) Assert.Equal((P0, "2/2 Colorless Creature Bear Warlock"), (game.State.Object(ox).Controller, Looks(game, ox)));
        Dies(game, Held(game, Trick("{2}"), P1));
        Dies(game, Foe(game) is var foe ? foe : default);
        Assert.Equal((yes ? 15 : 20, zone), (Life(game), In(game, foe)));
        Dies(game, Mine(game));
        Dies(game, Token(game, Body("Token"), P1));
        Assert.Equal(yes ? 15 : 20, Life(game));
        game.ChangeLife(P0, 2 - Life(game), "test");
        var dear = Deck(game, "Dear:3", P1)[0];
        Dies(game, dear);
        Assert.Equal((2, Zone.Graveyard), (Life(game), In(game, dear)));
    }

    [Fact]
    public void Lorcan_exiles_every_warlock_of_yours_that_would_die()
    {
        var game = Start();
        Put(game, "Lorcan, Warlock Collector");
        var (bought, own, bear, theirs) = (Foe(game), Mine(game, type: "Warlock"), Mine(game), Foe(game, name: "Theirs", type: "Warlock"));
        Dies(game, bought);
        Assert.Equal(P0, game.State.Object(bought).Controller);
        foreach (var id in new[] { bought, own, bear }) game.DealDamage(bear, TargetRef.Of(id), 9, false);
        Settle(game);
        Assert.Equal("Exile,Exile,Graveyard", Zones(game, bought, own, bear));
        Say(game, "", "no");
        Hit(game, own, theirs, 9);
        Assert.Equal(Zone.Graveyard, In(game, theirs));
    }

    [Theory]
    [InlineData(true, 1, "3/3 Haste", "Creature Bear Vampire", 0)]
    [InlineData(false, 1, "2/2", "Creature Bear", 1)]
    [InlineData(true, 0, "2/2", "Creature Bear", 0)]
    public void Olivia_turns_newcomers_into_vampires_for_a_card(bool yes, int held, string size, string type, int left)
    {
        var game = Start(new Do(yes: yes));
        for (var i = 0; i < held; i++) Junk(game);
        var it = Play(game, "Olivia, Mobilized for War", "{1}{B}{R}");
        Assert.Equal(("3/3 Flying", held), (Is(game, it), Hand(game)));
        Come(game, Bear, P1);
        Assert.Equal(held, Hand(game));
        var mine = Come(game, Bear);
        Assert.Equal((size, left), (Is(game, mine), Hand(game)));
        Assert.EndsWith(type, Looks(game, mine));
        Turn(game, P1);
        Assert.Equal(size.Replace(" Haste", ""), Is(game, mine));
        Assert.EndsWith(type, Looks(game, mine));
    }

    [Theory]
    [InlineData(true, false, "Graveyard,Graveyard,Battlefield", 20)]
    [InlineData(false, false, "Battlefield,Battlefield,Battlefield", 18)]
    [InlineData(true, true, "Battlefield,Battlefield,Battlefield", 20)]
    public void Necrite_unblocked_trades_itself_for_a_creature_past_regeneration(bool yes, bool blocked, string zones, int life)
    {
        var game = Start(new Do("Mine|Drudge Skeletons", yes: yes));
        var it = Play(game, "Necrite", "{1}{B}{B}");
        var (foe, mine, wall) = (Put(game, "Drudge Skeletons", P1), Mine(game), Foe(game, 0, 9, "Wall"));
        Pay(game, foe, "{B}", by: P1);
        Charge(game, it, blocked ? [wall] : []);
        Strike(game);
        Assert.Equal((zones, life), (Zones(game, it, foe, mine), Life(game, P1)));
        if (!blocked) Assert.Equal("Drudge Skeletons,Wall", Offer(game));
    }

    [Theory]
    [InlineData(3, true, "C", "D", "A,B")]
    [InlineData(3, false, "A", "B", "Forest,Forest")]
    [InlineData(1, true, "A", "B", "Forest,Forest")]
    [InlineData(0, true, "A", "B", "Forest,Forest")]
    public void Cream_of_the_Crop_digs_as_deep_as_the_newcomer_is_strong(int power, bool yes, string first, string second, string bottom)
    {
        var game = Start(new Do("C|D", yes: yes));
        Play(game, "Cream of the Crop", "{1}{G}");
        Deck(game, "A:1 B:1 C:1 D:1");
        Come(game, Body("Theirs", 4, 4), P1);
        Assert.Equal("A", game.State.Object(game.P0().Library[0]).Card.Name);
        Come(game, Body("Comer", power, 4));
        Assert.Equal((first, second, bottom), (game.State.Object(game.P0().Library[0]).Card.Name, game.State.Object(game.P0().Library[1]).Card.Name, Bottoms(game, 2)));
    }

    [Theory]
    [InlineData("3", "Car,Digger", 0)]
    [InlineData("1", "Digger", 2)]
    [InlineData("no", "", 3)]
    public void Depala_leads_dwarves_and_vehicles_and_finds_more_as_she_is_tapped(string x, string hand, int left)
    {
        var game = Start();
        var it = Play(game, "Depala, Pilot Exemplar", "{1}{R}{W}");
        var (dwarf, foe, bear) = (Mine(game, type: "Dwarf"), Foe(game, type: "Dwarf"), Mine(game));
        var copter = Put(game, "Smuggler's Copter");
        Assert.Equal("3/3; 3/3; 2/2; 2/2", Is(game, it, dwarf, foe, bear));
        Say(game, "crew", "Mine");
        Assert.DoesNotContain("Creature", Now(game, copter).Types);
        var chosen = Top(game, Thing("Car", "{2}", "Artifact") with { Subtypes = ["Vehicle"] });
        Deck(game, "Ox:2");
        Top(game, Body("Digger", type: "Dwarf"));
        Say(game, "", x);
        Pool(game, "{3}");
        Tap(game, it);
        Assert.Equal((hand, left), (HandOf(game), Left(game)));
        if (x == "3") Assert.Equal("Ox", Bottoms(game, 1));
        Pool(game, "{3}");
        Tap(game, dwarf);
        Assert.Equal((hand, 3), (HandOf(game), Left(game)));
        Assert.Equal(x == "3" ? Zone.Hand : Zone.Library, In(game, chosen));
        Of(game).Picks.Clear();
        Pay(game, copter, "", "crew");
        Assert.Equal("4/4", PT(game, copter));
    }

    [Theory]
    [InlineData(true, true, "Battlefield,Library,Library", 1)]
    [InlineData(true, false, "Library,Library,Library", 0)]
    [InlineData(false, true, "Library,Library,Library", 0)]
    public void Call_to_the_Kindred_finds_kin_of_the_enchanted_creature(bool looks, bool puts, string zones, int found)
    {
        var game = Start(new Do("Mine|Mate"));
        var mine = Mine(game, type: "Human Soldier");
        var deep = Top(game, Body("Mate", type: "Soldier"));
        Deck(game, "B:1 C:1 D:1");
        var (stranger, mate) = (Top(game, Body("Stranger", type: "Elf Wizard")), Top(game, Body("Mate", type: "Goblin Soldier")));
        var it = Play(game, "Call to the Kindred", "{3}{U}");
        Assert.Equal((ObjectId?)mine, game.State.Object(it).AttachedTo);
        Say(game, "You may: At", looks ? "yes" : "no");
        Say(game, "", puts ? "Mate" : "no");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Library, In(game, mate));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zones, found), (Zones(game, mate, stranger, deep), On(game, "Mate")));
        Assert.Equal(looks ? "Mate" : "Forest", looks ? game.State.Object(game.P0().Library[0]).Card.Name : Bottoms(game, 1));
        if (looks) Assert.Equal(puts ? "B,C,D,Stranger" : "B,C,D,Mate,Stranger", Bottoms(game, puts ? 4 : 5));
    }

    [Theory]
    [InlineData("{2}{U}", true, "Hand,Hand,Battlefield")]
    [InlineData("{2}{U}", false, "Battlefield,Battlefield,Battlefield")]
    [InlineData("{3}", true, "Battlefield,Battlefield,Battlefield")]
    public void Dromar_banishes_all_creatures_of_a_color(string mana, bool yes, string zones)
    {
        var game = Start(new Do(yes: yes, says: "Green"));
        var it = Play(game, "Dromar, the Banisher", "{3}{W}{U}{B}");
        Assert.Equal("6/6 Flying", Is(game, it));
        var (mine, foe, red) = (Mine(game), Foe(game), Foe(game, cost: "{R}"));
        var charm = Charm(game, cost: "{G}");
        Sources(game, mana);
        Fight(game, [it]);
        Assert.Equal((zones, "Battlefield,Battlefield", 14), (Zones(game, mine, foe, red), Zones(game, charm, it), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, "trample", "5/5 Trample", 1)]
    [InlineData(true, "menace", "5/5 Menace", 1)]
    [InlineData(true, "lifelink", "5/5 Lifelink", 1)]
    [InlineData(false, "trample", "5/5", 2)]
    public void T_45_Power_Armor_holds_its_wearer_down_until_it_is_charged(bool yes, string kind, string looks, int energy)
    {
        var game = Start(new Do("Mine", yes: yes, says: kind));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var it = Play(game, "T-45 Power Armor", "{2}");
        Assert.Equal(2, Energy(game));
        Pay(game, it, "{3}", "equip");
        Assert.Equal("5/5; 2/2", Is(game, mine, other));
        Tire(game, mine, other);
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal(2, Energy(game));
        Turn(game, P0, Step.Untap);
        Assert.Equal("TU", Turned(game, mine, other));
        Go(game, Step.Upkeep);
        Assert.Equal((yes ? "U" : "T", looks, energy, yes ? 1 : 0), (Turned(game, mine), Is(game, mine), Energy(game), Counters(game, mine, kind)));
    }

    [Theory]
    [InlineData("{G}", "{B}{B}", true, "Good")]
    [InlineData("{G}", "{B}{B}", false, "")]
    [InlineData("{G}", "{2}", true, "")]
    [InlineData("{U}", "{B}{B}", true, "")]
    public void Leshracs_Sigil_takes_a_card_for_a_green_spell(string spell, string mana, bool yes, string taken)
    {
        var game = Start(new Do("Good", yes: yes));
        var it = Play(game, "Leshrac's Sigil", "{B}{B}");
        Junk(game, P1);
        Junk(game, P1, "Good");
        Spell(game, spell, by: P1, settle: false);
        Pool(game, mana);
        Settle(game);
        Assert.Equal(taken, GraveOf(game, P1).Replace(",Trick", "").Replace("Trick", ""));
        Pool(game, "{B}{B}");
        Spell(game, "{G}");
        Assert.Equal(taken == "" ? 2 : 1, Hand(game, P1));
        Pay(game, it, "{B}{B}");
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Theory]
    [InlineData("Rune", true, true, false)]
    [InlineData("Ox", true, false, false)]
    [InlineData("Rune", false, false, false)]
    public void Party_Thrasher_gives_a_card_this_turn_and_convoke_for_noncreature_spells_from_exile(string pick, bool yes, bool convokes, bool later)
    {
        var game = Start(new Do(pick, yes: yes));
        var it = Play(game, "Party Thrasher", "{1}{R}");
        Assert.Equal("1/4", PT(game, it));
        Mine(game);
        var deck = Deck(game, "Rune:2:Sorcery Ox:2 Cow:3");
        Junk(game);
        Turn(game, P1, Step.Main1);
        Assert.Equal(1, Hand(game));
        Turn(game, P0, Step.Main1);
        Assert.Equal(yes ? "Exile,Exile,Library" : "Library,Library,Library", Zones(game, deck));
        Assert.Equal((yes ? 0 : 1, convokes, false), (Hand(game), For(game, deck[0], ""), For(game, deck[1], "")));
        Assert.Equal((yes && pick == "Rune", yes && pick == "Ox"), (CanCast(game, deck[0]), CanCast(game, deck[1])));
        Assert.False(For(game, Held(game, Trick("{2}")), ""));
        if (convokes)
        {
            As(game, deck[0], "");
            Assert.Equal((2, Zone.Graveyard), (game.State.Battlefield.Count(x => x.Tapped), In(game, deck[0])));
        }
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((later, later), (CanCast(game, deck[0]) && !convokes, CanCast(game, deck[1])));
    }

    [Theory]
    [InlineData("2", "B", "A,B", 0)]
    [InlineData("3", "C", "A,B,C", 0)]
    [InlineData("no", "", null, 3)]
    public void Hollow_Specter_sees_x_cards_and_takes_one(string x, string taken, string offered, int left)
    {
        var game = Start(new Do("C|B"), new Do("A|B|C"));
        var it = Play(game, "Hollow Specter", "{1}{B}{B}");
        Assert.Equal("2/2 Flying", Is(game, it));
        foreach (var name in new[] { "A", "B", "C" }) Junk(game, P1, name);
        Sources(game, "{3}");
        Say(game, "X", x);
        Fight(game, [it]);
        Assert.Equal((taken, offered, x == "no" ? 0 : int.Parse(x), left == 3 ? 3 : 2), (GraveOf(game, P1), Offer(game), Spent(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Rith, the Awakener", "{3}{R}{G}{W}", "{2}{G}", true, 3, 20)]
    [InlineData("Rith, the Awakener", "{3}{R}{G}{W}", "{2}{G}", false, 0, 20)]
    [InlineData("Rith, the Awakener", "{3}{R}{G}{W}", "{3}", true, 0, 20)]
    [InlineData("Treva, the Renewer", "{3}{G}{W}{U}", "{2}{W}", true, 0, 23)]
    [InlineData("Treva, the Renewer", "{3}{G}{W}{U}", "{2}{W}", false, 0, 20)]
    [InlineData("Treva, the Renewer", "{3}{G}{W}{U}", "{3}", true, 0, 20)]
    public void A_dragon_counts_the_permanents_of_a_color(string card, string cost, string mana, bool yes, int saprolings, int life)
    {
        var game = Start(new Do(yes: yes, says: "Green"));
        var it = Play(game, card, cost);
        Assert.Equal("6/6 Flying", Is(game, it));
        Charm(game, P1, cost: "{G}");
        Mine(game);
        Foe(game, cost: "{R}");
        Put(game, "Forest");
        Tire(game, game.State.Battlefield.Last().Id);
        Sources(game, mana);
        Fight(game, [it]);
        Assert.Equal((14, life, saprolings), (Life(game, P1), Life(game), Tokens(game).Count(x => Looks(game, x.Id) == "1/1 Green Creature Saproling")));
    }

    [Theory]
    [InlineData(true, "1-0", 18, Zone.Graveyard)]
    [InlineData(false, "0-0", 20, Zone.Battlefield)]
    public void Vampire_Gourmand_eats_another_to_draw_and_slip_past(bool yes, string flow, int life, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Vampire Gourmand", "{1}{B}");
        var (mine, foe) = (Mine(game), Foe(game, 0, 4));
        Stone(game);
        Declare(game, it);
        Assert.Equal((zone, Zone.Battlefield, flow), (In(game, mine), In(game, it), Flow(game)));
        Assert.Equal(yes ? "" : "Foe", Blocks(game, (foe, it)));
        Strike(game);
        Assert.Equal(life, Life(game, P1));
        Fresh(game);
        Say(game, "", "no");
        Declare(game, it);
        Assert.Equal("Foe", Blocks(game, (foe, it)));
    }

    [Theory]
    [InlineData("Lightning Helix", "{R}{W}", "{1}", true, 14, 26)]
    [InlineData("Lightning Helix", "{R}{W}", "{1}", false, 17, 23)]
    [InlineData("Lightning Helix", "{R}{W}", "", true, 17, 23)]
    [InlineData("Lightning Bolt", "{R}", "{1}", true, 17, 20)]
    public void Cloven_Casting_copies_multicolored_spells(string spell, string cost, string mana, bool yes, int theirs, int mine)
    {
        var game = Start(new Do("P1", yes: yes));
        Play(game, "Cloven Casting", "{5}{U}{R}");
        As(game, spell, cost, settle: false);
        Pool(game, mana);
        Settle(game);
        Assert.Equal((theirs, mine), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Cloven_Casting_gives_the_copy_a_new_target_and_copies_no_creature()
    {
        var game = Start(new Do("P1"));
        Put(game, "Cloven Casting");
        var foe = Foe(game, 2, 9);
        As(game, "Lightning Helix", "{R}{W}", settle: false);
        Of(game).Picks["target"] = "Foe";
        Pool(game, "{1}");
        Settle(game);
        Assert.Equal((17, 3, 26), (Life(game, P1), Damage(game, foe), Life(game)));
        As(game, Creature("Two", cost: "{R}{G}"), "{R}{G}", settle: false);
        Pool(game, "{1}");
        Settle(game);
        Assert.Equal((1, 1), (On(game, "Two"), Left(game)));
    }

    [Theory]
    [InlineData("Reflective Golem", "{2}", true, "8/9", "2/2")]
    [InlineData("Reflective Golem", "{2}", false, "5/6", "2/2")]
    [InlineData("Reflective Golem", "{1}", true, "5/6", "2/2")]
    [InlineData("Mine", "{2}", true, "2/3", "5/5")]
    public void Reflective_Golem_copies_what_targets_it_alone(string target, string mana, bool yes, string golem, string mine)
    {
        var game = Start(new Do(target, yes: yes));
        var it = Play(game, "Reflective Golem", "{3}");
        var own = Mine(game);
        As(game, "Giant Growth", "{G}", settle: false);
        Pool(game, mana);
        Settle(game);
        Assert.Equal((golem, mine), (PT(game, it), PT(game, own)));
    }

    [Theory]
    [InlineData("Mine", "5/6", "5/5")]
    [InlineData("Reflective Golem", "8/9", "2/2")]
    public void Reflective_Golem_copies_to_a_new_target_and_not_what_targets_others_too(string anew, string golem, string mine)
    {
        var game = Start(new Do("Reflective Golem"));
        var it = Put(game, "Reflective Golem");
        var own = Mine(game);
        As(game, "Giant Growth", "{G}", settle: false);
        Say(game, "target", anew);
        Pool(game, "{2}");
        Settle(game);
        Assert.Equal((golem, mine, 0), (PT(game, it), PT(game, own), Left(game)));
        Turn(game, P0);
        Say(game, "target", "Reflective Golem|Mine");
        As(game, "Coordinated Assault", "{R}", settle: false);
        Pool(game, "{2}");
        Settle(game);
        Assert.Equal(("3/2 FirstStrike", 2), (Is(game, own), Left(game)));
    }

    [Theory]
    [InlineData("{U}{R}", true, 16)]
    [InlineData("{U}{R}", false, 18)]
    [InlineData("{U}{U}", true, 18)]
    public void Riku_copies_your_instants_and_sorceries(string mana, bool yes, int life)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Play(game, "Riku of Two Reflections", "{2}{G}{U}{R}");
        Assert.Equal("2/2", PT(game, it));
        As(game, "Shock", "{R}", settle: false);
        Pool(game, mana);
        Settle(game);
        Assert.Equal(life, Life(game, P1));
        Pool(game, "{U}{R}");
        Stone(game);
        Spell(game, "{1}", "Artifact", settle: false);
        Pool(game, "{U}{R}");
        Settle(game);
        Assert.Equal((2, 1), (Left(game), On(game, "Trick")));
    }

    [Theory]
    [InlineData("{G}{U}", true, 2)]
    [InlineData("{G}{U}", false, 1)]
    [InlineData("{G}{G}", true, 1)]
    public void Riku_copies_your_nontoken_creatures(string mana, bool yes, int bears)
    {
        var game = Start(new Do(yes: yes));
        Put(game, "Riku of Two Reflections");
        Pool(game, "{G}{U}");
        Come(game, Body("Theirs"), P1);
        Token(game, Body("Token"));
        Assert.Equal(2, Left(game));
        Pool(game, mana);
        var mine = Mine(game, 2, 2, "Twin", "Ape");
        Count(game, mine, "+1/+1", 1);
        Settle(game);
        Assert.Equal((bears, yes && bears == 2 ? 0 : 2), (On(game, "Twin"), Left(game)));
        if (bears == 2) Assert.Equal("2/2 Green Creature Ape", Looks(game, Tokens(game).Single(x => x.Card.Name == "Twin").Id));
    }

    [Theory]
    [InlineData(true, 1, "Foe", 18, 2, 0)]
    [InlineData(true, 1, "P1", 16, 0, 0)]
    [InlineData(false, 1, "P1", 18, 0, 1)]
    [InlineData(true, 0, "P1", 18, 0, 0)]
    public void Mica_copies_a_spell_for_an_artifact(bool yes, int stones, string anew, int life, int damage, int left)
    {
        var game = Start(new Do("P1", yes: yes));
        Play(game, "Mica, Reader of Ruins", "{3}{R}");
        var foe = Foe(game, 2, 9);
        for (var i = 0; i < stones; i++) Stone(game);
        As(game, "Shock", "{R}", settle: false);
        if (yes) Say(game, "target", anew);
        Settle(game);
        Assert.Equal((life, damage, left), (Life(game, P1), Damage(game, foe), On(game, "Stone")));
    }

    [Theory]
    [InlineData(true, 17, 2)]
    [InlineData(false, 20, 0)]
    public void Mica_is_warded_by_three_life(bool pays, int life, int damage)
    {
        var game = Start(second: new Do("Mica, Reader of Ruins", yes: pays));
        var it = Put(game, "Mica, Reader of Ruins");
        Cast(game, "Shock", P1);
        Assert.Equal((life, damage), (Life(game, P1), Damage(game, it)));
    }

    [Theory]
    [InlineData(true, Zone.Exile, 1)]
    [InlineData(false, Zone.Graveyard, 0)]
    public void Seance_calls_a_spirit_back_each_upkeep_until_the_end_step(bool yes, Zone zone, int tokens)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Séance", "{2}{W}{W}");
        var ox = Grave(game, Body("Ox", 3, 1, "Ox"));
        Grave(game, Creature("Theirs"), P1);
        Grave(game, Trick());
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((zone, tokens), (In(game, ox), Tokens(game).Count));
        if (!yes) return;
        Assert.Equal(("Ox", "3/1 Green Creature Ox Spirit"), (Offer(game), Made(game)));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
        Assert.Equal((2, 1), (Buried(game) + Buried(game, P1), game.State.Objects.Values.Count(x => x.Zone == Zone.Exile && !x.IsToken)));
        var cow = Grave(game, Body("Cow", type: "Cow"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Exile, 1), (In(game, cow), On(game, "Cow")));
    }

    [Theory]
    [InlineData("{1}", true, 2)]
    [InlineData("{1}", false, 1)]
    [InlineData("", true, 1)]
    public void Cadric_kindles_a_second_legend_for_a_turn(string mana, bool yes, int hounds)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Cadric, Soul Kindler", "{2}{R}{W}");
        Assert.Equal("4/3", PT(game, it));
        Pool(game, "{1}");
        Come(game, Bear);
        Come(game, Body("Hound", type: "Dog") with { Supertypes = ["Legendary"] }, P1);
        Assert.Equal((1, 0), (Left(game), Tokens(game).Count));
        Pool(game, mana);
        Come(game, Body("Hound", type: "Dog") with { Supertypes = ["Legendary"] });
        Assert.Equal((hounds, hounds - 1), (On(game, "Hound"), Tokens(game).Count));
        if (hounds == 1) return;
        Assert.Equal("2/2 Haste", Is(game, Tokens(game)[0].Id));
        Go(game, Step.End);
        Assert.Equal((1, 0, 1), (On(game, "Hound"), Tokens(game).Count, game.Log.OfType<Sacrificed>().Count()));
    }

    [Theory]
    [InlineData("{2}", true, 16)]
    [InlineData("{2}", false, 18)]
    [InlineData("{1}", true, 18)]
    public void Kavaron_Harrier_builds_an_attacking_robot_for_this_combat(string mana, bool yes, int life)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Kavaron Harrier", "{R}");
        Assert.Equal("2/1", PT(game, it));
        Sources(game, mana);
        Declare(game, it);
        if (life == 16)
        {
            var robot = Tokens(game).Single();
            Assert.Equal(("2/2 Colorless Artifact Creature Robot", true, true), (Looks(game, robot.Id), robot.Tapped, robot.Attacking));
        }
        Go(game, Step.DeclareBlockers);
        Strike(game);
        Assert.Equal((life, 0, life == 16 ? 1 : 0, Zone.Battlefield), (Life(game, P1), Tokens(game).Count, game.Log.OfType<Sacrificed>().Count(), In(game, it)));
    }

    [Theory]
    [InlineData("Token", true, 1, 1, 19)]
    [InlineData("Mine", true, 1, 1, 20)]
    [InlineData("Stone", true, 1, 1, 20)]
    [InlineData("Mine", false, 0, 0, 20)]
    public void The_Sackville_Bagginses_trade_a_thing_for_a_card_and_a_treasure(string what, bool yes, int drawn, int treasures, int life)
    {
        var game = Start(new Do(what, yes: yes));
        var token = Token(game, Body("Token"));
        var (mine, stone) = (Mine(game), Stone(game));
        Charm(game);
        var it = Play(game, "The Sackville-Bagginses", "{1}{B}");
        Assert.Equal((drawn, treasures, life, Zone.Battlefield), (Hand(game), On(game, "Treasure"), Life(game, P1), In(game, it)));
        Assert.Equal(yes ? 2 : 3, new[] { token, mine, stone }.Count(x => game.State.Object(x)?.Zone == Zone.Battlefield));
        if (yes && what != "Token") Assert.Equal("Mine,Stone,Token", Offer(game));
        var seer = Put(game, "Viscera Seer");
        var fodder = Token(game, Body("Fodder"));
        Say(game, "sacrifice", "Fodder");
        Dies(game, Token(game, Body("Dead")));
        Assert.Equal(life, Life(game, P1));
        Pay(game, seer);
        Assert.Equal((life - 1, false), (Life(game, P1), game.State.Object(fodder)?.Zone == Zone.Battlefield));
    }

    [Theory]
    [InlineData("Sanctuary Warden", true, 1, 1, 1)]
    [InlineData("Mine", true, 2, 0, 1)]
    [InlineData("Mine", false, 2, 1, 0)]
    public void Sanctuary_Warden_trades_a_counter_for_a_card_and_a_citizen(string from, bool yes, int shields, int counters, int made)
    {
        var game = Start(new Do(from, yes: yes));
        var (mine, foe, stone) = (Mine(game), Foe(game), Stone(game));
        Count(game, mine, "+1/+1", 1);
        Count(game, foe, "+1/+1", 1);
        Count(game, stone, "charge", 1);
        var it = Play(game, "Sanctuary Warden", "{4}{W}{W}");
        Assert.Equal(("5/5 Flying", shields, counters, made), (Is(game, it), Counters(game, it, "shield"), Counters(game, mine), Hand(game)));
        Assert.Equal(made == 1 ? "1/1 White Green Creature Citizen" : "", Made(game));
        Say(game, "", "Sanctuary Warden");
        Declare(game, it);
        Assert.Equal((shields - 1, made + 1, made + 1, "1,1"), (Counters(game, it, "shield"), Hand(game), Tokens(game).Count, $"{Counters(game, foe)},{Counters(game, stone, "charge")}"));
    }

    [Theory]
    [InlineData("{2}", true, 1, "Cow,Ox")]
    [InlineData("{2}", false, 0, "")]
    [InlineData("{1}", true, 0, "")]
    public void Necromaster_Dragon_raises_a_zombie_and_mills_two(string mana, bool yes, int zombies, string milled)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Necromaster Dragon", "{3}{U}{B}");
        Assert.Equal("4/4 Flying", Is(game, it));
        Deck(game, "Ox:2 Cow:3 Hen:1", P1);
        Sources(game, mana);
        Fight(game, [it]);
        Assert.Equal((16, zombies == 1 ? "2/2 Black Creature Zombie" : "", milled, 40), (Life(game, P1), Made(game), GraveOf(game, P1), Library(game)));
    }

    [Fact]
    public void Nadir_Kraken_grows_an_arm_for_each_card_drawn()
    {
        var game = Start();
        var it = Play(game, "Nadir Kraken", "{1}{U}{U}");
        Assert.Equal("2/3", PT(game, it));
        Draws(game, 1);
        Assert.Equal((0, ""), (Counters(game, it), Made(game)));
        Sources(game, "{3}");
        Draws(game, 1, P1);
        Assert.Equal((0, 0), (Counters(game, it), Spent(game)));
        Draws(game, 2);
        Assert.Equal((2, 2, "1/1 Blue Creature Tentacle, 1/1 Blue Creature Tentacle"), (Counters(game, it), Spent(game), Made(game)));
        Say(game, "", "no");
        Draws(game, 1);
        Assert.Equal((2, 2), (Counters(game, it), Spent(game)));
        Say(game, "", "yes");
        game.Draw(P0, 1);
        Before(game, () => Bounce(game, it));
        Assert.Equal((3, 3), (Spent(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield, "4/4", 20, 20, Zone.Battlefield)]
    [InlineData(false, Zone.Graveyard, "", 15, 15, Zone.Graveyard)]
    public void Magmasaur_cools_or_erupts(bool yes, Zone zone, string size, int mine, int theirs, Zone ground)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Magmasaur", "{3}{R}{R}");
        Assert.Equal((5, "5/5"), (Counters(game, it), PT(game, it)));
        var (foe, bird, big) = (Foe(game, 1, 5), Foe(game, 1, 1, "Bird", keywords: "Flying"), Mine(game, 1, 6));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(5, Counters(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zone, mine, theirs, ground, Zone.Battlefield, yes ? 0 : 5), (In(game, it), Life(game), Life(game, P1), In(game, foe), In(game, bird), Damage(game, big)));
        if (yes) Assert.Equal(size, PT(game, it));
    }

    [Theory]
    [InlineData(true, 17, 23, Zone.Exile)]
    [InlineData(false, 20, 20, Zone.Graveyard)]
    public void Creeping_Chill_strikes_again_from_the_library(bool yes, int theirs, int mine, Zone zone)
    {
        var game = Start(new Do("P0", yes: yes));
        var it = Top(game, "Creeping Chill");
        As(game, "Tome Scour", "{U}");
        Assert.Equal((theirs, mine, zone), (Life(game, P1), Life(game), In(game, it)));
        var held = Held(game, "Creeping Chill");
        game.Discard(P0, held);
        Settle(game);
        Assert.Equal((theirs, mine, Zone.Graveyard), (Life(game, P1), Life(game), In(game, held)));
        Play(game, "Creeping Chill", "{3}{B}");
        Assert.Equal((theirs - 3, mine + 3), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(true, true, 20, false, Zone.Graveyard)]
    [InlineData(false, true, 18, true, Zone.Battlefield)]
    [InlineData(true, false, 18, true, Zone.Battlefield)]
    public void Yawgmoth_Demon_eats_an_artifact_or_turns_on_you(bool yes, bool has, int life, bool tapped, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Yawgmoth Demon", "{4}{B}{B}");
        Assert.Equal("6/6 FirstStrike,Flying", Is(game, it));
        var stone = has ? Stone(game) : Charm(game);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(20, Life(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((life, tapped, zone, 20), (Life(game), Tapped(game, it), In(game, stone), Life(game, P1)));
    }

    [Fact]
    public void Ravenous_Demon_becomes_an_archdemon_that_must_be_fed_humans()
    {
        var game = Start();
        var it = Play(game, "Ravenous Demon // Archdemon of Greed", "{3}{B}{B}");
        Assert.Equal("4/4 Black Creature Demon", Looks(game, it));
        var elf = Mine(game, type: "Elf");
        Assert.False(Offered(game, it));
        var (first, second) = (Mine(game, name: "First", type: "Human"), Mine(game, name: "Second", type: "Human"));
        Say(game, "", "First");
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal(("9/9 Black Creature Demon", "Flying,Trample", "Graveyard,Battlefield"), (Looks(game, it), Kw(game, it), Zones(game, first, second)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, second));
        Say(game, "", "no");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, 20, false), (In(game, second), Life(game), Tapped(game, it)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((11, true, Zone.Battlefield, 20), (Life(game), Tapped(game, it), In(game, elf), Life(game, P1)));
    }

    [Theory]
    [InlineData(3, "7/7", 3, 2)]
    [InlineData(5, "9/7", 5, 0)]
    [InlineData(0, "4/7", 0, 5)]
    public void Myr_Battlesphere_taps_myr_for_power_and_damage(int x, string size, int damage, int untapped)
    {
        var game = Start(new Do(number: x, yes: x > 0));
        var it = Play(game, "Myr Battlesphere", "{7}");
        Assert.Equal((4, "4/7"), (Tokens(game).Count(y => Looks(game, y.Id) == "1/1 Colorless Artifact Creature Myr"), PT(game, it)));
        Mine(game, type: "Myr");
        Mine(game);
        Foe(game, type: "Myr");
        Declare(game, it);
        Assert.Equal((20 - damage, size), (Life(game, P1), PT(game, it)));
        Assert.Equal(untapped, game.State.Battlefield.Count(y => y.Controller == P0 && !y.Tapped && Now(game, y.Id).Subtypes.Contains("Myr")));
        Turn(game, P1);
        Assert.Equal("4/7", PT(game, it));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Myr_Battlesphere_hurts_the_planeswalker_it_attacks_even_when_it_is_gone(bool gone)
    {
        var game = Start();
        var it = Enter(game, "Myr Battlesphere");
        var walker = Put(game, Thing("Walker", "{3}", "Planeswalker") with { Loyalty = 9 }, P1);
        Settle(game);
        var loyalty = Counters(game, walker, "loyalty");
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new Tapped(it));
        game.Emit(new AttackersDeclared(P0, [it], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(it, TargetRef.Of(walker))));
        Before(game, () => { if (gone) Bounce(game, it); });
        Assert.Equal((loyalty - 4, 20), (Counters(game, walker, "loyalty"), Life(game, P1)));
    }

    [Theory]
    [InlineData("{1}", "Creature", true, "1-1", "Junk")]
    [InlineData("{1}", "Creature", false, "0-0", "")]
    [InlineData("", "Creature", true, "0-0", "")]
    [InlineData("{1}", "Artifact", true, "0-0", "")]
    public void Customs_Depot_loots_for_creature_spells(string mana, string type, bool yes, string flow, string grave)
    {
        var game = Start(new Do("Junk", yes: yes));
        Play(game, "Customs Depot", "{1}{U}");
        Junk(game);
        var spell = Spell(game, "{1}", type, settle: false);
        Pool(game, mana);
        Top1(game);
        Assert.Equal((flow, grave), (Flow(game), GraveOf(game)));
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, spell));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard, "3-2")]
    [InlineData(false, Zone.Battlefield, "0-0")]
    public void Ogre_Head_Helm_hits_and_trades_itself_for_three_cards(bool yes, Zone zone, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Ogre-Head Helm", "{1}{R}");
        Junk(game);
        Junk(game);
        Assert.Equal("2/2 Red Artifact Creature Equipment Ogre", Looks(game, it));
        Fight(game, [it]);
        Assert.Equal((18, zone, flow), (Life(game, P1), In(game, it), Flow(game)));
    }

    [Fact]
    public void Ogre_Head_Helm_worn_costs_the_wearer()
    {
        var game = Start(new Do("Mine"));
        var (it, mine) = (Put(game, "Ogre-Head Helm"), Mine(game));
        Junk(game);
        OnlyAsASorcery(game, it, "{3}");
        Pay(game, it, "{3}");
        Assert.Equal(("4/4", false, (ObjectId?)mine), (PT(game, mine), Now(game, it).Types.Contains("Creature"), game.State.Object(it).AttachedTo));
        Fight(game, [mine]);
        Assert.Equal((16, "Graveyard,Battlefield", "3-1"), (Life(game, P1), Zones(game, mine, it), Flow(game)));
        Assert.Contains("Creature", Now(game, it).Types);
        var other = Mine(game);
        Begin(game, Step.Main2);
        Pay(game, it, "{3}");
        Assert.Equal("4/4", PT(game, other));
        Say(game, "", "unattach");
        Pay(game, it, "{3}");
        Assert.Equal(("2/2", "2/2"), (PT(game, other), PT(game, it)));
    }

    [Theory]
    [InlineData("P1", "Good", "Good", 2, 0)]
    [InlineData("P1", "no", "", 2, 0)]
    [InlineData("P0", "Own", "Own", 2, 1)]
    public void Oildeep_Gearhulk_swaps_a_card_of_a_players_hand(string who, string pick, string gone, int theirs, int drawn)
    {
        var game = Start(new Do(who, yes: pick != "no", few: pick == "no"));
        Say(game, "card", pick);
        Junk(game, P1);
        Junk(game, P1, "Good");
        Junk(game, name: "Own");
        var it = Play(game, "Oildeep Gearhulk", "{U}{U}{B}{B}");
        Assert.Equal((gone, theirs, drawn == 1 ? "1-1" : "0-0"), (GraveOf(game, who == "P1" ? P1 : P0), Hand(game, P1), Flow(game)));
        Assert.Equal(gone == "Good" ? "1-1" : "0-0", Flow(game, P1));
        Assert.Equal((1, "4/4", true), (Hand(game), PT(game, it), Has(game, it, "Lifelink")));
        Of(game, P1).Picks["target"] = "Oildeep Gearhulk";
        var shock = As(game, "Shock", "{R}", by: P1);
        Assert.Equal((Zone.Graveyard, 0), (In(game, shock), Damage(game, it)));
        Sources(game, "{1}", P1);
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal((2, 1), (Damage(game, it), Spent(game, P1)));
    }

    [Fact]
    public void Relief_Captain_supports_targets_named_as_it_enters()
    {
        var game = Start(new Do("A|B"));
        ObjectId[] ids = [Mine(game, name: "A"), Foe(game, name: "B"), Mine(game, name: "C"), Foe(game, name: "Hexproof", keywords: "Hexproof")];
        var it = Play(game, "Relief Captain", "{2}{W}{W}", settle: false);
        ResolveTop(game);
        game.CheckStateAndTriggers();
        Assert.Equal("A,B,C", Offer(game));
        Bounce(game, ids[1]);
        Say(game, "", "C");
        Settle(game);
        Assert.Equal(("3/3", "2/2", "3/2"), (PT(game, ids[0]), PT(game, ids[2]), PT(game, it)));
    }

    [Fact]
    public void Lead_by_Example_supports_two_targets()
    {
        var game = Start(new Do("A|B"));
        var (a, b) = (Mine(game, name: "A"), Foe(game, name: "B"));
        Play(game, "Lead by Example", "{1}{G}", settle: false);
        Assert.Equal(2, game.State.Stack.Single().Targets.Count);
        Settle(game);
        Assert.Equal("3/3; 3/3", Is(game, a, b));
    }

    [Theory]
    [InlineData(1, true, 20)]
    [InlineData(1, false, 18)]
    [InlineData(5, true, 18)]
    public void Chandra_Torch_of_Defiance_burns_for_a_card_that_could_not_be_cast(int cost, bool yes, int life)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "Chandra, Torch of Defiance");
        Deck(game, $"Ox:{cost}");
        Sources(game, "{1}");
        Pay(game, it, "", "+1");
        Assert.Equal((life, life == 20 ? 1 : 0), (Life(game, P1), On(game, "Ox")));
    }

    [Fact]
    public void Blitzball_Stadium_supports_x_targets()
    {
        var game = Start(new Do("A|B|C"));
        ObjectId[] ids = [Mine(game, name: "A"), Mine(game, name: "B"), Foe(game, name: "C")];
        Say(game, "X", "2");
        As(game, "Blitzball Stadium", "{2}{U}");
        Assert.Equal("3/3; 3/3; 2/2", Is(game, ids));
    }
}
