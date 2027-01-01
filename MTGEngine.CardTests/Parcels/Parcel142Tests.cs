using System.Collections.Immutable;
using System.Text.RegularExpressions;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 142: a hundred and forty cards with an ability that no other card has.</summary>
public sealed class Parcel142Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        /// <summary>The prompt of each choice of objects or players and the names it offered then.</summary>
        public readonly List<(string Prompt, string Names)> Offers = [];

        public readonly Dictionary<string, string> Picks = [];

        /// <summary>Never the same target twice, while there is another.</summary>
        public bool Fresh;

        readonly HashSet<TargetRef> _taken = [];

        /// <summary>The next choices among options that have one of these words, each used once; an option that is the word goes first.</summary>
        public List<string> Words = [];

        /// <summary>The next numbers chosen.</summary>
        public Queue<int> Numbers = [];

        /// <summary>How many to take of whatever is offered.</summary>
        public int? Count;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseNumber && Numbers.TryDequeue(out var next)) return new DecisionResponse(Number: next);
            if (Count is { } count && decision is ChooseTargets some) return DecisionResponse.Of(some.Candidates.Take(count));
            if (decision is ChooseOne options)
                foreach (var word in Words)
                    if (Math.Max(options.Options.FindIndex(x => x.Equals(word, StringComparison.OrdinalIgnoreCase)), options.Options.FindIndex(x => x.Contains(word, StringComparison.OrdinalIgnoreCase))) is >= 0 and var at)
                    {
                        Words.Remove(word);
                        return DecisionResponse.Choose(options.Options.FindIndex(x => x.Equals(word, StringComparison.OrdinalIgnoreCase)) is >= 0 and var same ? same : at);
                    }
            if (decision is ChooseTargets offer) Offers.Add((offer.Prompt, string.Join(",", offer.Candidates.Select(x => Name(state, x)).Order())));
            foreach (var (part, pick) in Picks.OrderByDescending(x => x.Key.Length))
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                    switch (decision)
                    {
                        case ChooseTargets targets:
                            var names = pick.Split('|').ToList();
                            List<TargetRef> taken = [.. targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => Fresh && _taken.Contains(x)).ThenBy(x => names.IndexOf(Name(state, x))).Take(targets.Max)];
                            _taken.UnionWith(taken);
                            return DecisionResponse.Of(taken);
                        case YesNo: return new DecisionResponse(Yes: pick != "no");
                        case ChooseNumber when int.TryParse(pick, out var number): return new DecisionResponse(Number: number);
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
        Of(game, who).Offers.LastOrDefault(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase)).Names;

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

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name));

    static string Tops(Game game, int count, PlayerId? of = null) => Names(game, game.State.Player(of ?? P0).Library.Take(count));

    static string Bottoms(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.TakeLast(count).Select(x => game.State.Object(x).Card.Name).Order());

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

    static string ExileOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Exile.Select(x => game.State.Object(x).Card.Name).Order());

    /// <summary>How many cards were looked at by each scry (or surveil) so far.</summary>
    static string Scried(Game game, PlayerId? of = null, bool surveil = false) =>
        string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == (of ?? P0)).Select(x => x.Top.Count + x.Bottom.Count));

    static string Surveiled(Game game) => Scried(game, surveil: true);

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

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
        if (steps.Length > 0) return;
        Go(game, Step.Untap);
        game.Emit(new StepBegan(Step.Main1, player));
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

    static string WayOf(CastSpell x) => x.Alternative == Game.BackFaceCast ? "back" : x.Alternative == Game.FusedCast ? "fused" : x.Alternative == -1 ? "front" : Game.AlternativeName(x.Alternative);

    static bool For(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card && (way is null || WayOf(x) == way));
    }

    /// <summary>Casts the card from where it is for this mana, in the way named ("with mutate").</summary>
    static ObjectId As(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null, bool settle = true, int left = 0)
    {
        Assert.True(For(game, card, mana, way, by), "not offered");
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card && (way is null || WayOf(x) == way)), by ?? P0);
        Assert.Equal(left, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId As(Game game, string card, string mana, string way = null, PlayerId? by = null, bool settle = true) => As(game, Held(game, card, by), mana, way, by, settle);

    static ObjectId As(Game game, CardDefinition card, string mana, string way = null, PlayerId? by = null, bool settle = true) => As(game, Held(game, card, by), mana, way, by, settle);

    static bool Playable(Game game, ObjectId card, string mana = "", PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    static void Land(Game game, ObjectId card, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        game.Take(game.LegalActions(by ?? P0).OfType<PlayLand>().First(x => x.Card == card), by ?? P0);
        Settle(game);
    }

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

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && !(x is "Haunt" or "Crew" or "Ward" or "Craft" or "Devour" or "Convoke" or "Evoke" or "LivingMetal" or "Delve" or "Myriad" or "Training" or "Toxic" or "Modular" or "Mutate" or "Emerge" or "Disguise" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle" or "Devoid" or "Protection" || x.StartsWith("ProtectionFrom"))).Order());

    /// <summary>"4/4 Flying,Trample": size and every keyword but those that say how it is cast or cycled.</summary>
    static string Is(Game game, params ObjectId[] ids) => string.Join("; ", ids.Select(x => $"{PT(game, x)} {Kw(game, x)}".Trim()));

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "U"));

    static string Counted(Game game, string kind, params ObjectId[] ids) => string.Join(",", ids.Select(x => Counters(game, x, kind)));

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

    static ObjectId Outside(Game game, string name, PlayerId? of = null)
    {
        var id = new ObjectId(GameState.OutsideIds + game.State.OutsideOf(P0).Count() + game.State.OutsideOf(P1).Count());
        game.Emit(new ObjectCreated(new GameObject(id, Named(name), of ?? P0, of ?? P0, Zone.Outside)));
        return id;
    }

    /// <summary>"Foe 3/3 Zombie white {3}" (a green 2/2 Bear unless said), "Rock is Artifact {2}", or a card of the corpus.</summary>
    static CardDefinition Card(string name)
    {
        if (Regex.Match(name, @"^(\S+) is ([\w-]+)(?: (\{\S+))?$") is { Success: true } thing)
            return Thing(thing.Groups[1].Value, thing.Groups[3].Success ? thing.Groups[3].Value : "{2}", thing.Groups[2].Value.Split('-'));
        if (Regex.Match(name, @"^(\S+) (\d+)/(\d+)(?: ([A-Z][\w-]+))?(?: (white|blue|black|red|green|gold|colorless))?(?: (\{\S+))?$") is not { Success: true } made)
            return Named(name);
        var cost = made.Groups[6].Success ? made.Groups[6].Value : made.Groups[5].Value switch { "white" => "{1}{W}", "blue" => "{1}{U}", "black" => "{1}{B}", "red" => "{1}{R}", "gold" => "{R}{G}", "colorless" => "{2}", _ => "{1}{G}" };
        return Cards.Vanilla(made.Groups[1].Value, cost, int.Parse(made.Groups[2].Value), int.Parse(made.Groups[3].Value), made.Groups[4].Success ? made.Groups[4].Value.Split('-') : ["Bear"]);
    }

    static ObjectId Id(Game game, string name) => game.State.All.Concat(game.State.Outside?.Values ?? []).Where(x => x.Card.Name.Split(" // ")[0] == name || x.OriginalCard?.Name == name).OrderBy(x => x.Zone == Zone.Library).Select(x => (ObjectId?)x.Id).FirstOrDefault() ?? throw new InvalidOperationException($"no {name}");

    static int Loyalty(Game game, ObjectId walker) => Counters(game, walker, "loyalty");

    /// <summary>The loyalty ability that begins so ("[+1]"), if it is offered now.</summary>
    static void Loyal(Game game, ObjectId walker, string label, PlayerId? by = null, bool settle = true)
    {
        Pool(game, "", by);
        game.Take(Abilities(game, walker, by).First(x => x.Text.StartsWith(label.Replace('−', '-'))), by ?? P0);
        if (settle) Settle(game);
    }

    static CardDefinition Food(string name = "Pie") => Thing(name, "{1}", "Artifact") with { Subtypes = ["Food"] };

    static CardDefinition Of(string name, string type, string subtype, string cost = "{1}") => Thing(name, cost, type.Split(' ')) with { Subtypes = [subtype] };

    static void Give(Game game, ObjectId id, PlayerId to) => game.Emit(new ControlChanged(id, to));

    static ObjectId? On(Game game, ObjectId attachment) => game.State.Object(attachment).AttachedTo;

    static ObjectId Shelve(Game game, string card, PlayerId? of = null) => Put(game, card, of, Zone.Library);

    static CardDefinition Hero(string name, int power = 2, int toughness = 2, string type = "Human", string cost = "{1}{W}", string keywords = "") =>
        Body(name, power, toughness, type, cost, keywords) with { Supertypes = ["Legendary"] };

    static void Unlock(Game game, ObjectId room, string mana)
    {
        foreach (var less in TooLittle(mana).Append(mana))
        {
            Pool(game, less);
            game.Emit(new PriorityGiven(P0));
            Assert.Equal(less == mana, game.LegalActions(P0).OfType<UnlockDoor>().Any(x => x.Room == room));
        }
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().Single(x => x.Room == room), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
    }

    /// <summary>These attack, and nothing blocks; then the combat is over.</summary>
    static void Raid(Game game, params ObjectId[] attackers)
    {
        Declare(game, attackers);
        Blocks(game);
        Strike(game);
    }

    static ObjectId[] Lands(Game game, int count, string name = "Forest", PlayerId? of = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, name, of))];

    /// <summary>Combat to the end, with these blocks.</summary>
    static void Melee(Game game, ObjectId attacker, params ObjectId[] blockers)
    {
        Declare(game, attacker);
        Blocks(game, [.. blockers.Select(x => (x, attacker))]);
        Strike(game);
    }

    static bool Goaded(Game game, ObjectId id) => game.State.Temporary.Any(x => x.Target == id && x.Restrictions?.Contains("Goaded") == true && x.ActiveIn(game.State));

    /// <summary>The names of a player's permanents.</summary>
    static string Board(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    static ObjectId Token(Game game, PlayerId? of = null, string name = "Tok", int power = 1, int toughness = 1, string cost = "") => Put(game, Body(name, power, toughness, "Goblin", cost) with { IsToken = true }, of ?? P0);

    static CardDefinition Golem(string name = "Golem", int power = 2, int toughness = 2, string cost = "{2}") => Body(name, power, toughness, "Golem", cost) with { Types = ["Artifact", "Creature"] };

    /// <summary>The library is these cards alone.</summary>
    static ObjectId[] Only(Game game, string cards, PlayerId? of = null)
    {
        game.Emit(new LibraryShuffled(of ?? P0, []));
        return Deck(game, cards, of);
    }

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0) && x.EffectOf is not null);

    static List<ObjectId> Copies(Game game, string name) => [.. game.State.Battlefield.Where(x => x.Card.Name == name).Select(x => x.Id)];

    static ObjectId Exiled(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Exile);

    [Theory]
    [InlineData("Artifact+Creature Instant Sorcery", 1)]
    [InlineData("Artifact Creature Instant Instant", 0)]
    public void Inexorable_Blob_attacks_with_another_ooze_when_there_are_four_card_types_in_your_graveyard(string grave, int oozes)
    {
        var game = Start();
        var it = Play(game, "Inexorable Blob", "{2}{G}");
        foreach (var types in grave.Split(' ')) Grave(game, Thing(types, "{1}", types.Split('+')));
        foreach (var type in new[] { "Artifact", "Creature", "Instant", "Sorcery" }) Grave(game, Thing(type, "{1}", type), P1);
        Declare(game, it);
        Assert.Equal(oozes == 1 ? "3/3 Green Creature Ooze" : "", Made(game));
        Assert.All(Tokens(game), x => Assert.Equal((true, true), (x.Tapped, x.Attacking)));
        Blocks(game);
        Strike(game);
        Assert.Equal($"20:{17 - 3 * oozes}", Lives(game));
    }

    [Theory]
    [InlineData(3, "3/1 FirstStrike")]
    [InlineData(2, "3/1")]
    public void Hobgoblin_Captain_has_first_strike_after_attacking_with_a_power_of_six(int other, string now)
    {
        var game = Start();
        Mine(game, 9, 9, "Idle");
        var it = Play(game, "Hobgoblin Captain", "{1}{R}");
        Declare(game, it, Mine(game, other));
        Assert.Equal(now, Is(game, it));
        Turn(game, P1);
        Assert.Equal("3/1", Is(game, it));
    }

    [Theory]
    [InlineData(true, "Elk", "Big,Stone")]
    [InlineData(false, "", "Big,Elk,Stone")]
    public void Savior_of_the_Small_brings_back_a_small_creature_card_in_your_second_main_phase_if_it_is_tapped(bool tapped, string hand, string grave)
    {
        var game = Start(new Do("Big|Stone|Theirs|Elk"));
        var it = Play(game, "Savior of the Small", "{3}{W}");
        Grave(game, Creature("Elk", cost: "{2}{G}")); Grave(game, Creature("Big", cost: "{3}{G}")); Grave(game, Thing("Stone", "{2}", "Artifact")); Grave(game, Creature("Theirs"), P1);
        if (tapped) game.Emit(new Tapped(it));
        Go(game, Step.Main1);
        Assert.Equal("", HandOf(game));
        Go(game, Step.Main2);
        Assert.Equal((hand, grave), (HandOf(game), GraveOf(game)));
    }

    [Fact]
    public void Savior_of_the_Small_does_nothing_in_the_opponents_second_main_phase()
    {
        var game = Start();
        var it = Put(game, "Savior of the Small");
        Grave(game, Creature("Elk"));
        game.Emit(new Tapped(it));
        Turn(game, P1, Step.Main1, Step.Main2);
        Assert.Equal("Elk", GraveOf(game));
    }

    [Theory]
    [InlineData("nothing", 0)]
    [InlineData("land", 0)]
    [InlineData("theirs", 1)]
    [InlineData("token", 1)]
    [InlineData("discard", 0)]
    [InlineData("warp", 1)]
    public void Voidforged_Titan_draws_and_loses_a_life_when_a_nonland_permanent_left_or_a_spell_was_warped(string what, int drawn)
    {
        var game = Start();
        Play(game, "Voidforged Titan", "{4}{B}");
        if (what == "land") Dies(game, Put(game, "Forest"));
        if (what == "theirs") game.MoveToZone(Foe(game), Zone.Hand);
        if (what == "token") Dies(game, Token(game));
        if (what == "discard") game.MoveToZone(Held(game, Bear), Zone.Graveyard);
        if (what == "warp") As(game, "Nova Hellkite", "{2}{R}", "with warp");
        Settle(game);
        var library = Library(game);
        Go(game, Step.End);
        Assert.Equal((drawn, $"{20 - drawn}:20"), (library - Library(game), Lives(game)));
    }

    [Fact]
    public void Voidforged_Titan_waits_for_your_own_end_step_and_forgets_last_turn()
    {
        var game = Start();
        Put(game, "Voidforged Titan");
        Dies(game, Mine(game));
        Turn(game, P1);
        Dies(game, Mine(game));
        Go(game, Step.End);
        Turn(game, P0, Step.Main1, Step.End);
        Assert.Equal((0, "20:20"), (Hand(game), Lives(game)));
    }

    [Fact]
    public void Skullsnap_Nuisance_surveils_for_your_enchantments_and_a_room_fully_unlocked()
    {
        var game = Start();
        var it = Play(game, "Skullsnap Nuisance", "{U}{B}");
        Foe(game);
        Assert.Equal(("1/4 Flying", ""), (Is(game, it), Surveiled(game)));
        Stone(game); Charm(game, P1);
        Settle(game);
        Assert.Equal("", Surveiled(game));
        var room = As(game, "Bottomless Pool // Locker Room", "{U}");
        Assert.Equal("1", Surveiled(game));
        Unlock(game, room, "{4}{U}");
        Assert.Equal(("1,1", ""), (Surveiled(game), Scried(game, P1, true)));
    }

    [Theory]
    [InlineData("P0", 2, 0)]
    [InlineData("P1", 0, 2)]
    public void Scrabbling_Skullcrab_mills_two_from_the_player_you_choose(string who, int mine, int theirs)
    {
        var game = Start(new Do(who));
        Play(game, "Scrabbling Skullcrab", "{U}");
        Foe(game);
        Charm(game, P1); Stone(game);
        Settle(game);
        Assert.Equal((0, 0), (Buried(game), Buried(game, P1)));
        Come(game, Thing("Charm", "{1}", "Enchantment"));
        Assert.Equal((mine, theirs), (Buried(game), Buried(game, P1)));
        var room = As(game, "Bottomless Pool // Locker Room", "{U}");
        Assert.Equal((2 * mine, 2 * theirs), (Buried(game), Buried(game, P1)));
        Unlock(game, room, "{4}{U}");
        Assert.Equal((3 * mine, 3 * theirs), (Buried(game), Buried(game, P1)));
    }

    [Theory]
    [InlineData(true, "Hand")]
    [InlineData(false, "Graveyard")]
    public void Fear_of_Infinity_may_come_back_from_the_graveyard_for_an_enchantment_or_a_room(bool yes, string zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Fear of Infinity", "{1}{U}{B}");
        Assert.Equal("2/2 Flying,Lifelink", Is(game, it));
        Come(game, Thing("Charm", "{1}", "Enchantment"));
        Assert.Equal(Zone.Battlefield, In(game, it));
        Dies(game, it);
        Come(game, Thing("Theirs", "{1}", "Enchantment"), P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Come(game, Thing("Charm", "{1}", "Enchantment"));
        Assert.Equal(zone, In(game, it).ToString());
        if (!yes) return;
        var room = As(game, "Bottomless Pool // Locker Room", "{U}");
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Unlock(game, room, "{4}{U}");
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Fear_of_Infinity_cant_block()
    {
        var game = Start();
        var it = Put(game, "Fear of Infinity", P1);
        var mine = Mine(game, keywords: "Flying");
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (it, mine)));
    }

    [Theory]
    [InlineData("Mine", "Bot,Foe")]
    [InlineData("Stone", "Bot,Relic,Seat of the Synod")]
    public void Daring_Thief_exchanges_a_nonland_permanent_for_one_of_the_same_type_as_it_untaps(string mine, string offered)
    {
        var game = Start(new Do("Forest|" + mine + "|Foe|Relic"));
        var it = Play(game, "Daring Thief", "{2}{U}");
        Put(game, "Forest"); Mine(game); Stone(game); Charm(game);
        Foe(game); Stone(game, P1, "Relic"); Charm(game, P1, "Spell"); Put(game, "Seat of the Synod", P1); Put(game, Golem("Bot"), P1); Put(game, "Plains", P1);
        game.Emit(new Tapped(it));
        game.Emit(new Untapped(it));
        Settle(game);
        var (given, taken) = mine == "Mine" ? ("Mine", "Foe") : ("Stone", "Relic");
        Assert.Equal((1, 0, 1, 0), (On(game, given, P1), On(game, given), On(game, taken), On(game, taken, P1)));
        Assert.Contains(Of(game).Offers, x => x.Names == offered);
        Dies(game, it);
        Turn(game, P1);
        Assert.Equal((1, 1), (On(game, given, P1), On(game, taken)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Daring_Thief_may_exchange_in_its_untap_step(bool yes, int given)
    {
        var game = Start(new Do("Mine|Foe", yes: yes));
        var it = Put(game, "Daring Thief");
        Mine(game); Foe(game);
        game.Emit(new Tapped(it));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((given, given), (On(game, "Mine", P1), On(game, "Foe")));
    }

    [Theory]
    [InlineData("Forest Forest Island Plains", "4/4 3/3 3/3 1/1")]
    [InlineData("Forest Island Plains Swamp Mountain", "5/5 3/3 4/4 1/1")]
    public void Zar_Ojanen_grows_your_creatures_with_toughness_less_than_your_land_types_when_tapped(string lands, string now)
    {
        var game = Start();
        foreach (var land in lands.Split(' ')) game.Emit(new Tapped(Put(game, land)));
        foreach (var land in new[] { "Swamp", "Mountain", "Forest" }) Put(game, land, P1);
        var two = Mine(game);
        var three = Mine(game, 3, 3);
        var foe = Foe(game, 1, 1);
        var it = Play(game, "Zar Ojanen, Scion of Efrava", "{3}{G}{W}");
        Assert.Equal("4/4 2/2 3/3 1/1", PTs(game, it, two, three, foe));
        Declare(game, it);
        Assert.Equal(now, PTs(game, it, two, three, foe));
    }

    [Fact]
    public void Tannuk_deals_a_damage_for_each_land_and_draws_as_it_resolves_the_second_time_in_a_turn()
    {
        var game = Start();
        Play(game, "Tannuk, Memorial Ensign", "{1}{R}{G}");
        List<string> seen = [];
        void Comes(PlayerId who) { Put(game, "Forest", who); Settle(game); seen.Add($"{Lives(game)} {Hand(game)}"); }
        Comes(P1); Comes(P0); Comes(P0); Comes(P0);
        Turn(game, P1);
        Comes(P0); Comes(P0);
        Assert.Equal(["20:20 0", "20:19 0", "20:18 1", "20:17 1", "20:16 1", "20:15 2"], seen);
    }

    [Theory]
    [InlineData("Island", true)]
    [InlineData("Forest", false)]
    public void Guardian_of_Tazeem_taps_a_creature_and_an_island_keeps_it_tapped(string land, bool stays)
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Play(game, "Guardian of Tazeem", "{3}{U}{U}");
        Assert.Equal("4/5 Flying", Is(game, it));
        Mine(game);
        var foe = Foe(game); Foe(game, name: "Other");
        PlayLand(game, land);
        Assert.Equal(("Foe,Other", "T"), (Offer(game), Turned(game, foe)));
        Turn(game, P1, Step.Untap);
        Assert.Equal(stays ? "T" : "U", Turned(game, foe));
        Turn(game, P0, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.Equal("U", Turned(game, foe));
    }

    [Theory]
    [InlineData("Mountain", "P1", "20:18", 0)]
    [InlineData("Forest", "P1", "20:19", 0)]
    [InlineData("Mountain", "Foe", "20:20", 2)]
    [InlineData("Forest", "Foe", "20:20", 1)]
    public void Akoum_Hellkite_deals_one_damage_for_a_land_and_two_for_a_mountain(string land, string at, string lives, int hurt)
    {
        var game = Start(new Do(at));
        var it = Play(game, "Akoum Hellkite", "{4}{R}{R}");
        Assert.Equal("4/4 Flying", Is(game, it));
        var foe = Foe(game, 2, 5);
        Put(game, land, P1);
        Settle(game);
        PlayLand(game, land);
        Assert.Equal((lives, hurt), (Lives(game), Damage(game, foe)));
    }

    [Theory]
    [InlineData("Swamp", "3/4 4/2 2/2")]
    [InlineData("Forest", "3/4 3/2 2/2")]
    public void Guul_Draz_Overseer_strengthens_your_other_creatures_for_a_land_and_more_for_a_swamp(string land, string now)
    {
        var game = Start();
        var it = Play(game, "Guul Draz Overseer", "{4}{B}{B}");
        Assert.True(Has(game, it, "Flying"));
        var (mine, foe) = (Mine(game), Foe(game));
        PlayLand(game, land);
        Assert.Equal(now, PTs(game, it, mine, foe));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("Forest", "7/7 Trample", 2)]
    [InlineData("Swamp", "6/6 Trample", 1)]
    public void Oran_Rief_Hydra_grows_by_a_land_and_twice_by_a_forest(string land, string now, int counters)
    {
        var game = Start();
        var it = Play(game, "Oran-Rief Hydra", "{4}{G}{G}");
        Assert.Equal("5/5 Trample", Is(game, it));
        PlayLand(game, land);
        Assert.Equal((now, counters), (Is(game, it), Counters(game, it)));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Boros_Strike_Captain_exiles_a_card_to_play_in_a_turn_of_three_attackers(int attackers, bool exiled)
    {
        var game = Start();
        var it = As(game, "Boros Strike-Captain", "{1}{R}{W}");
        game.Emit(new SummoningSicknessCleared(P0));
        ObjectId[] all = [it, Mine(game), Mine(game), Mine(game)];
        var ox = Top(game, Creature("Ox", cost: "{2}"));
        Raid(game, all[..attackers]);
        Assert.Equal(exiled ? Zone.Exile : Zone.Library, In(game, ox));
        if (!exiled) return;
        Go(game, Step.Main2);
        Assert.Equal((false, true), (Playable(game, ox, "{1}"), Playable(game, ox, "{2}")));
        Dies(game, it);
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, ox, "{2}"));
        Raid(game, all[1..3]);
        Go(game, Step.Main2);
        Assert.False(Playable(game, ox, "{2}"));
        Turn(game, P1);
        Turn(game, P0);
        Raid(game, all[1..]);
        Go(game, Step.Main2);
        Assert.True(Playable(game, ox, "{2}"));
        As(game, ox, "{2}");
        Assert.Equal(Zone.Battlefield, In(game, ox));
    }

    [Theory]
    [InlineData(true, "", "Foe,Ox")]
    [InlineData(false, "Foe", "Ox")]
    public void Malicious_Affliction_is_copied_for_another_creature_when_one_died_this_turn(bool died, string left, string dead)
    {
        var game = Start(new Do("Night|Ox|Foe"));
        if (died) Dies(game, Mine(game));
        Foe(game); Foe(game, name: "Ox");
        var night = Foe(game, name: "Night", cost: "{1}{B}");
        Of(game).Fresh = true;
        Say(game, "target", "Ox|Foe");
        Play(game, "Malicious Affliction", "{B}{B}");
        Assert.Equal((Zone.Battlefield, left, dead), (In(game, night), Board(game, P1).Replace("Night", "").Trim(','), GraveOf(game, P1)));
        Assert.DoesNotContain("Night", Offer(game));
    }

    [Fact]
    public void Red_Hulk_gets_a_counter_for_damage_and_deals_as_much_as_he_has_to_any_other_target()
    {
        var game = Start(new Do("Red Hulk|P1"));
        var it = Play(game, "Red Hulk", "{4}{R}{R}");
        Assert.Equal("6/7 Reach,Trample", Is(game, it));
        var foe = Foe(game, 2, 9);
        Hit(game, foe, it, 1);
        Assert.Equal(("7/8", "20:19", "Foe,P0,P1"), (PT(game, it), Lives(game), Offer(game)));
        Say(game, "target", "Foe");
        Hit(game, foe, it, 3);
        Assert.Equal(("8/9", "20:19", 2), (PT(game, it), Lives(game), Damage(game, foe)));
    }

    [Fact]
    public void Garruk_Primal_Hunter_makes_beasts_draws_for_the_greatest_power_and_makes_a_wurm_for_each_land()
    {
        var game = Start();
        var it = Play(game, "Garruk, Primal Hunter", "{2}{G}{G}{G}");
        Loyal(game, it, "[+1]");
        Assert.Equal(("3/3 Green Creature Beast", 4), (Made(game), Loyalty(game, it)));
        Mine(game, 5, 1); Foe(game, 8, 8);
        Turn(game, P0);
        Loyal(game, it, "[-3]");
        Assert.Equal((5, 1), (Hand(game), Loyalty(game, it)));
        Count(game, it, "loyalty", 6);
        Lands(game, 2); Put(game, "Island"); Lands(game, 2, of: P1);
        Turn(game, P0);
        Loyal(game, it, "[-6]");
        Assert.Equal((3, 1), (Tokens(game).Count(x => Looks(game, x.Id) == "6/6 Green Creature Wurm"), Loyalty(game, it)));
        Assert.Equal(4, Tokens(game).Count);
    }

    [Fact]
    public void Garruk_Primal_Hunter_draws_nothing_without_creatures()
    {
        var game = Start();
        var it = Play(game, "Garruk, Primal Hunter", "{2}{G}{G}{G}");
        Foe(game);
        Loyal(game, it, "[-3]");
        Assert.Equal((0, Zone.Graveyard), (Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData("three cards", 0, 3)]
    [InlineData("search", 1, 1)]
    public void Library_of_Lat_Nam_gives_you_what_the_opponent_chooses(string chosen, int now, int then)
    {
        var game = Start(null, new Do(says: chosen));
        Shelve(game, "Shock");
        Say(game, "", "Shock");
        Play(game, "Library of Lat-Nam", "{4}{U}");
        Assert.Equal((now, now == 1 ? "Shock" : ""), (Hand(game), HandOf(game)));
        Assert.Contains(Of(game, P1).Asked, x => x is ChooseOne);
        Assert.DoesNotContain(Of(game).Asked, x => x is ChooseOne);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((then, 0), (Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(then, Hand(game));
    }

    [Theory]
    [InlineData("greater", "One,Two,Uno")]
    [InlineData("less", "Six,Two")]
    public void Nightmare_Unmaking_exiles_creatures_by_the_cards_in_your_hand(string mode, string left)
    {
        var game = Start(new Do(says: mode));
        Held(game, Bear); Held(game, Bear);
        for (var i = 0; i < 5; i++) Held(game, Bear, P1);
        Mine(game, 1, 1, "One"); Mine(game, 2, 2, "Two"); Foe(game, 6, 6, "Six"); Foe(game, 1, 9, "Uno");
        Play(game, "Nightmare Unmaking", "{3}{B}{B}");
        Assert.Equal(left, string.Join(",", $"{Board(game)},{Board(game, P1)}".Split(',', StringSplitOptions.RemoveEmptyEntries).Order()));
        Assert.Equal((0, 0), (Buried(game, P1), Buried(game) - 1));
    }

    [Fact]
    public void Open_the_Omenpaths_gives_two_mana_of_one_color_and_two_of_another_for_creatures_and_enchantments()
    {
        var game = Start(new Do(says: "add two"));
        Play(game, "Open the Omenpaths", "{2}{R}");
        var mana = game.P0().RestrictedList.Where(x => x.Color is not null).GroupBy(x => x.Color).ToDictionary(x => x.Key.Value, x => x.Sum(y => y.Amount));
        Assert.Equal([2, 2], mana.Values);
        var (first, second) = ($"{{{ManaCost.Symbol(mana.Keys.First())}}}", $"{{{ManaCost.Symbol(mana.Keys.Last())}}}");
        bool Can(CardDefinition card)
        {
            var id = Held(game, card);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == id);
        }
        var cost = $"{first}{first}{second}{second}";
        var one = cost[..3];
        Assert.Equal((true, true, false, false, false), (Can(Creature("Ox", cost: cost)), Can(Thing("Aura", cost, "Enchantment")), Can(Thing("Rune", one, "Sorcery")), Can(Thing("Rock", one, "Artifact")), Can(Creature("Cat", cost: one + one + one))));
    }

    [Fact]
    public void Open_the_Omenpaths_may_strengthen_your_creatures_instead()
    {
        var game = Start(new Do(says: "+1/+0"));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Open the Omenpaths", "{2}{R}");
        Assert.Equal("3/2 2/2", PTs(game, mine, foe));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Oracle_of_Tragedy_shuffles_up_to_four_bigger_cards_into_your_library_as_it_enters_or_dies(bool dies)
    {
        var game = Start(new Do("Two|A|B|C|D|E", says: dies ? "draw a card" : "shuffle"));
        foreach (var name in new[] { "A", "B", "C", "D", "E" }) Grave(game, name == "A" ? Thing("A", "{3}", "Sorcery") : Creature(name, cost: "{2}{G}"));
        Grave(game, Creature("Two")); Grave(game, Creature("Foe", cost: "{5}"), P1);
        var library = Library(game);
        var it = Play(game, "Oracle of Tragedy", "{1}{U}");
        if (dies)
        {
            Assert.Equal((1, 0, 7), (library - Library(game), Hand(game), Buried(game)));
            Of(game).Words = ["shuffle"];
            library = Library(game);
            Dies(game, it);
        }
        Assert.Equal((4, true), (Library(game) - library, Shuffled(game)));
        Assert.Contains("E", GraveOf(game));
        Assert.Contains("Two", GraveOf(game));
        Assert.Equal("Foe", GraveOf(game, P1));
        Assert.Equal("A,B,C,D,E", Offer(game, "target"));
    }

    [Theory]
    [InlineData("Ox")]
    [InlineData("Mine")]
    public void Grifters_Blade_enters_attached_to_your_creature_of_choice(string chosen)
    {
        var game = Start(new Do("Foe|" + chosen));
        Mine(game); Mine(game, name: "Ox"); Foe(game);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Upkeep, P1));
        var it = Play(game, "Grifter's Blade", "{3}");
        Assert.Equal((Id(game, chosen), "3/3", "Mine,Ox"), (On(game, it), PT(game, Id(game, chosen)), Offer(game)));
    }

    [Fact]
    public void Grifters_Blade_enters_alone_without_a_creature_and_can_be_moved_for_one()
    {
        var game = Start();
        Foe(game);
        var it = Play(game, "Grifter's Blade", "{3}");
        Assert.Null(On(game, it));
        var mine = Mine(game);
        Pay(game, it, "{1}", "equip");
        Assert.Equal((mine, "3/3"), (On(game, it), PT(game, mine)));
    }

    [Theory]
    [InlineData("flying", "3/3 Flying")]
    [InlineData("vigilance", "2/5 Vigilance")]
    [InlineData("defender", "0/12 Defender")]
    public void Corrupted_Shapeshifter_enters_as_one_of_three(string chosen, string now)
    {
        var game = Start(new Do(says: chosen));
        var it = Play(game, "Corrupted Shapeshifter", "{3}{U}");
        Assert.Equal((now, true), (Is(game, it), Now(game, it).Colors.IsEmpty));
        Assert.Equal(3, Of(game).Asked.OfType<ChooseOne>().Single().Options.Count);
        var all = game.State.Battlefield.Count();
        Turn(game, P1);
        Assert.Equal((now, all), (Is(game, it), game.State.Battlefield.Count()));
    }

    [Theory]
    [InlineData(2, "2/2", 1)]
    [InlineData(3, "3/3", 0)]
    [InlineData(0, "", 3)]
    public void Wood_Elemental_is_as_big_as_the_untapped_forests_sacrificed_as_it_entered(int count, string now, int left)
    {
        var game = Start();
        var tapped = Put(game, "Forest");
        game.Emit(new Tapped(tapped));
        Put(game, "Island"); Put(game, "Forest", P1);
        var card = Held(game, "Wood Elemental");
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Lands(game, 3);
        Of(game).Count = count;
        Settle(game);
        Assert.Equal((left, Zone.Battlefield, 1, 1), (On(game, "Forest") - 1, In(game, tapped), On(game, "Island"), On(game, "Forest", P1)));
        if (count == 0) { Assert.Equal(Zone.Graveyard, In(game, card)); return; }
        Assert.Equal(now, PT(game, card));
        Lands(game, 2);
        Settle(game);
        Assert.Equal(now, PT(game, card));
    }

    [Fact]
    public void Giada_gives_each_other_angel_a_counter_for_each_angel_you_already_control()
    {
        var game = Start();
        var it = Play(game, "Giada, Font of Hope", "{1}{W}");
        Assert.Equal("2/2 Flying,Vigilance", Is(game, it));
        var first = As(game, Body("First", type: "Angel", cost: "{1}{W}"), "{1}{W}");
        var second = Come(game, Body("Second", type: "Angel"));
        var (bear, theirs) = (Come(game, Body("Ox")), Come(game, Body("Theirs", type: "Angel"), P1));
        Assert.Equal("1,2,0,0,0", Counted(game, "+1/+1", first, second, bear, theirs, it));
    }

    [Theory]
    [InlineData("Angel", true)]
    [InlineData("Human", false)]
    public void Giada_taps_for_white_mana_for_an_angel_only(string type, bool castable)
    {
        var game = Start();
        var it = Put(game, "Giada, Font of Hope");
        var card = Held(game, Body("Card", type: type, cost: "{W}"));
        Assert.Equal(castable, For(game, card, ""));
        if (!castable) return;
        As(game, card, "");
        Assert.True(Tapped(game, it));
    }

    [Fact]
    public void Displaced_Dinosaurs_makes_dinosaurs_of_your_historic_permanents_as_they_enter()
    {
        var game = Start();
        var early = Stone(game, name: "Early");
        var it = Play(game, "Displaced Dinosaurs", "{5}{G}{G}");
        var stone = As(game, Thing("Stone", "{2}", "Artifact"), "{2}");
        var hero = As(game, Hero("Hero"), "{1}{W}");
        var (ox, theirs) = (Come(game, Body("Ox")), Come(game, Thing("Theirs", "{2}", "Artifact"), P1));
        Assert.Equal(("Colorless Artifact", "7/7 Colorless Artifact Creature Dinosaur", "2/2", "7/7"), (Looks(game, early), Looks(game, stone), PT(game, ox), PT(game, it)));
        Assert.Equal(("7/7 White Creature Dinosaur Human", "Colorless Artifact"), (Looks(game, hero), Looks(game, theirs)));
        var saga = Come(game, Named("The Eldest Reborn"));
        Assert.Equal("7/7 Black Creature Enchantment Dinosaur Saga", Looks(game, saga));
        Dies(game, it);
        Turn(game, P1);
        Assert.Equal("7/7 Colorless Artifact Creature Dinosaur", Looks(game, stone));
    }

    [Fact]
    public void Lydari_Elephant_has_a_random_power_and_toughness_from_three_to_seven()
    {
        var game = Start();
        List<ObjectId> all = [Play(game, "Lydari Elephant", "{4}{G}")];
        for (var i = 0; i < 60; i++) all.Add(Enter(game, "Lydari Elephant"));
        List<string> sizes = [.. all.Select(x => PT(game, x))];
        Assert.Equal(["3", "4", "5", "6", "7"], sizes.Select(x => x[..1]).Distinct().Order());
        Assert.Equal(["3", "4", "5", "6", "7"], sizes.Select(x => x[2..]).Distinct().Order());
        Assert.Contains(sizes, x => x[0] != x[2]);
        Turn(game, P1);
        Assert.Equal(sizes, all.Select(x => PT(game, x)));
    }

    [Fact]
    public void Molten_Sentry_enters_as_one_of_two_by_the_coin()
    {
        var game = Start();
        List<string> all = [Is(game, Play(game, "Molten Sentry", "{3}{R}"))];
        for (var i = 0; i < 20; i++) all.Add(Is(game, Enter(game, "Molten Sentry")));
        Assert.Equal(["2/5 Defender", "5/2 Haste"], all.Distinct().Order());
    }

    [Fact]
    public void Molten_Sentry_copied_as_it_enters_has_a_coin_of_its_own_flipped()
    {
        var game = Start(new Do("Molten Sentry"));
        Enter(game, "Molten Sentry");
        HashSet<string> copies = [];
        for (var i = 0; i < 12; i++)
        {
            var copy = Cast(game, "Clone");
            Assert.True(Has(game, copy, PT(game, copy) == "5/2" ? "Haste" : "Defender"));
            copies.Add(PT(game, copy));
        }
        Assert.Equal(["2/5", "5/2"], copies.Order());
    }

    [Fact]
    public void Giada_doesnt_count_an_angel_that_enters_at_the_same_time()
    {
        var game = Start();
        Put(game, "Giada, Font of Hope");
        var (one, two) = (Grave(game, Body("One", type: "Angel")), Grave(game, Body("Two", type: "Angel")));
        As(game, "Rally the Ancestors", "{2}{W}{W}");
        Assert.Equal("1,1", Counted(game, "+1/+1", one, two));
    }

    [Fact]
    public void Blind_Fury_takes_trample_away_and_doubles_combat_damage_between_creatures()
    {
        var game = Start();
        var (ram, ox, cat) = (Mine(game, 4, 9, "Ram", keywords: "Trample"), Mine(game, 1, 1, "Ox", keywords: "Trample"), Mine(game, 2, 9, "Cat"));
        var (wall, bull) = (Foe(game, 2, 20, "Wall"), Foe(game, 3, 9, "Bull"));
        Declare(game, ram, ox);
        Play(game, "Blind Fury", "{2}{R}{R}");
        Assert.Equal((false, false), (Has(game, ram, "Trample"), Has(game, ox, "Trample")));
        Blocks(game, (wall, ram));
        Strike(game);
        Assert.Equal(("20:19", 8, 4), (Lives(game), Damage(game, wall), Damage(game, ram)));
        Hit(game, cat, bull, 2);
        Assert.Equal(2, Damage(game, bull));
        Turn(game, P1);
        Assert.True(Has(game, ram, "Trample"));
        Declare(game, bull);
        Blocks(game, (cat, bull));
        Strike(game);
        Assert.Equal((3, 2), (Damage(game, cat), Damage(game, bull)));
    }

    [Fact]
    public void Eye_for_an_Eye_deals_the_damage_of_the_next_time_to_the_sources_controller_too()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Play(game, "Eye for an Eye", "{W}{W}");
        Hit(game, other, P0, 1);
        Assert.Equal("19:20", Lives(game));
        Hit(game, foe, P1, 1);
        Assert.Equal("19:19", Lives(game));
        Hit(game, foe, P0, 3);
        Assert.Equal("16:16", Lives(game));
        Hit(game, foe, P0, 3);
        Assert.Equal("13:16", Lives(game));
    }

    [Fact]
    public void Eye_for_an_Eye_may_choose_a_spell_on_the_stack()
    {
        var game = Start(new Do("Lightning Bolt"), new Do("P0"));
        Foe(game);
        Cast(game, "Lightning Bolt", P1, settle: false);
        Play(game, "Eye for an Eye", "{W}{W}");
        Assert.Equal("17:17", Lives(game));
    }

    [Fact]
    public void Eye_for_an_Eye_lasts_only_this_turn()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Play(game, "Eye for an Eye", "{W}{W}");
        Turn(game, P1);
        Hit(game, foe, P0, 3);
        Assert.Equal("17:20", Lives(game));
    }

    [Fact]
    public void Necromancers_Magemark_strengthens_your_enchanted_creatures_and_returns_them_to_hand()
    {
        var game = Start(new Do("Mine"));
        var (mine, ox, bare, foe) = (Mine(game), Mine(game, name: "Ox"), Mine(game, name: "Bare"), Foe(game));
        var lent = Put(game, Body("Lent"), P1);
        Give(game, lent, P0);
        foreach (var it in new[] { ox, foe, lent }) Wear(game, "Pacifism", it, P1);
        var mark = Play(game, "Necromancer's Magemark", "{2}{B}");
        Assert.Equal((mine, "3/3 3/3 2/2 2/2 3/3"), (On(game, mark), PTs(game, mine, ox, bare, foe, lent)));
        foreach (var it in new[] { ox, bare, foe, lent }) Dies(game, it);
        Assert.Equal("Hand,Graveyard,Graveyard,Hand", Zones(game, ox, bare, foe, lent));
        Assert.Equal(("Ox", "Lent"), (HandOf(game), HandOf(game, P1)));
        game.DestroyTogether([mine]);
        Settle(game);
        Assert.Equal((Zone.Hand, Zone.Graveyard), (In(game, mine), In(game, mark)));
    }

    [Fact]
    public void Abandoned_Sarcophagus_lets_you_cast_cycled_cards_and_exiles_those_that_werent_cycled()
    {
        var game = Start();
        Play(game, "Abandoned Sarcophagus", "{3}");
        var (beast, plain, thrown) = (Held(game, "Desert Cerodon"), Held(game, Body("Ox")), Held(game, "Desert Cerodon"));
        var theirs = Held(game, "Desert Cerodon", P1);
        Pay(game, beast, "{R}", "cycling");
        Assert.Equal((Zone.Graveyard, 1, true, false), (In(game, beast), Hand(game) - 2, For(game, beast, "{5}{R}"), For(game, beast, "{4}{R}")));
        foreach (var it in new[] { plain, thrown, theirs }) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal("Graveyard,Exile,Graveyard", Zones(game, plain, thrown, theirs));
        Assert.Equal((false, false), (For(game, plain, "{1}{G}"), For(game, theirs, "{5}{R}", by: P1)));
        As(game, beast, "{5}{R}");
        Assert.Equal(Zone.Battlefield, In(game, beast));
        Dies(game, beast);
        Assert.Equal(Zone.Exile, In(game, beast));
    }

    [Fact]
    public void Abandoned_Sarcophagus_knows_landcycling_too()
    {
        var game = Start();
        Put(game, "Abandoned Sarcophagus");
        Shelve(game, "Island");
        var (cycled, thrown) = (Held(game, "Shoreline Ranger"), Held(game, "Shoreline Ranger"));
        Use(game, cycled, "cycling");
        Dies(game, thrown);
        Assert.Equal(("Graveyard,Exile", true), (Zones(game, cycled, thrown), For(game, cycled, "{5}{U}")));
    }

    [Fact]
    public void Leyline_of_the_Void_exiles_what_would_go_to_an_opponents_graveyard_from_anywhere()
    {
        var game = Start();
        Play(game, "Leyline of the Void", "{2}{B}{B}");
        var (foe, thrown, mine, lent) = (Foe(game), Held(game, Bear, P1), Mine(game), Put(game, Body("Lent"), P1));
        Give(game, lent, P0);
        Dies(game, foe); Dies(game, mine); Dies(game, lent);
        Say(game, "target", "P1");
        Cast(game, "Mind Rot");
        Assert.Equal("Exile,Exile,Graveyard,Exile", Zones(game, foe, thrown, mine, lent));
        Cast(game, "Tome Scour");
        Assert.Equal((0, 8), (Buried(game, P1), game.State.Player(P1).Exile.Count));
        Cast(game, "Shock", P1);
        Assert.Equal((0, 9), (Buried(game, P1), game.State.Player(P1).Exile.Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Leyline_of_the_Void_may_begin_the_game_on_the_battlefield(bool yes)
    {
        IDecisionMaker[] agents = [new Do(yes: yes), new Do()];
        var game = Game.Start([Cards.DeckOf("A", (Named("Leyline of the Void"), 1), (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 41))], agents, seed: 1, handSize: 1, shuffle: false);
        Assert.Equal(yes ? 1 : 0, On(game, "Leyline of the Void"));
    }

    [Fact]
    public void Fiendish_Duo_doubles_all_damage_to_an_opponent()
    {
        var game = Start();
        var it = Play(game, "Fiendish Duo", "{4}{R}{R}");
        Assert.Equal("5/5 FirstStrike", Is(game, it));
        var foe = Foe(game, 2, 20);
        Hit(game, foe, P1, 1, false);
        Assert.Equal("20:18", Lives(game));
        Hit(game, it, P0, 3);
        Hit(game, it, foe, 3);
        Assert.Equal(("17:18", 3), (Lives(game), Damage(game, foe)));
        Raid(game, it);
        Assert.Equal("17:8", Lives(game));
    }

    [Theory]
    [InlineData("Shock", "Red", "20:18")]
    [InlineData("Shock", "Blue", "18:20")]
    [InlineData("Wand", "Red", "18:20")]
    public void Harsh_Judgment_turns_a_spell_of_the_chosen_color_on_its_controller(string source, string color, string lives)
    {
        var game = Start(new Do(says: color), new Do("P0"));
        Play(game, "Harsh Judgment", "{2}{W}{W}");
        if (source == "Shock") Cast(game, "Shock", P1);
        else Hit(game, Foe(game, cost: "{R}"), P0, 2, false);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Harsh_Judgment_guards_you_alone_from_sorceries_too()
    {
        var game = Start(new Do(says: "Red"), new Do("Mine"));
        Play(game, "Harsh Judgment", "{2}{W}{W}");
        var mine = Mine(game, 2, 5);
        Cast(game, "Shock", P1);
        Assert.Equal((2, "20:20"), (Damage(game, mine), Lives(game)));
        Say(game, "target", "P0", P1);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Cast(game, "Lava Axe", P1);
        Assert.Equal("20:15", Lives(game));
    }

    [Fact]
    public void Reed_Richards_draws_four_for_the_first_card_each_turn_but_that_of_your_draw_step()
    {
        var game = Start();
        var it = Play(game, "Reed Richards, Smartest Man", "{5}{U}");
        Assert.Equal("2/4 Reach", Is(game, it));
        List<int> hands = [];
        void Drew(int count) { Draws(game, count); hands.Add(Hand(game)); }
        Drew(1); Drew(1);
        Turn(game, P1);
        Drew(2);
        Turn(game, P0, Step.Upkeep, Step.Draw);
        hands.Add(Hand(game));
        Drew(1); Drew(1);
        Assert.Equal([4, 5, 10, 11, 15, 16], hands);
        Draws(game, 1, P1);
        Assert.Equal(1, Hand(game, P1));
        Turn(game, P1);
        Assert.Equal(16, Hand(game));
    }

    [Theory]
    [InlineData("Cat", "2/2 Green Creature Cat, 2/2 Green Creature Cat", "Haste")]
    [InlineData("Dog", "3/1 Green Creature Dog, 3/1 Green Creature Dog", "Vigilance")]
    public void Jinnie_Fay_may_make_cats_or_dogs_of_your_tokens(string chosen, string made, string keyword)
    {
        var game = Start(new Do(says: chosen));
        var it = As(game, "Jinnie Fay, Jetmir's Second", "{R}{G}{W}");
        Assert.Equal("3/3", PT(game, it));
        Cast(game, "Raise the Alarm");
        Assert.Equal(made, Made(game));
        Assert.All(Tokens(game), x => Assert.Equal(keyword, Kw(game, x.Id)));
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal("1/1 White Creature Soldier, 1/1 White Creature Soldier", Made(game, P1));
    }

    [Fact]
    public void Jinnie_Fay_and_Quina_keep_tokens_tapped_and_attacking()
    {
        foreach (var name in new[] { "Jinnie Fay, Jetmir's Second", "Quina, Qu Gourmet" })
        {
            var game = Start(new Do(says: "Cat"));
            Put(game, name);
            var it = Put(game, "Inexorable Blob");
            foreach (var types in new[] { "Artifact", "Creature", "Instant", "Sorcery" }) Grave(game, Thing(types, "{1}", types));
            Declare(game, it);
            Assert.Equal(name[0] == 'J' ? "2/2 Green Creature Cat" : "1/1 Green Creature Frog, 3/3 Green Creature Ooze", Made(game));
            Assert.All(Tokens(game), x => Assert.Equal((true, true), (x.Tapped, x.Attacking)));
        }
    }

    [Theory]
    [InlineData("Quina, Qu Gourmet", "1/1 Green Creature Frog, 4/4 White Creature Angel")]
    [InlineData("Chatterfang, Squirrel General", "1/1 Green Creature Squirrel, 4/4 White Creature Angel")]
    [InlineData("Peregrin Took", "4/4 White Creature Angel, Colorless Artifact Food")]
    public void Quina_and_others_have_their_token_tapped_attacking_and_exiled_with_the_angel_of_Geist_of_Saint_Traft(string name, string made)
    {
        var game = Start();
        Put(game, name);
        Declare(game, Put(game, "Geist of Saint Traft"));
        Assert.Equal(made, Made(game));
        Assert.All(Tokens(game), x => Assert.Equal((true, x.Card.IsCreature), (x.Tapped, x.Attacking)));
        Go(game, Step.EndCombat);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Jinnie_Fay_may_leave_your_tokens_as_they_are()
    {
        var game = Start(new Do(yes: false));
        Put(game, "Jinnie Fay, Jetmir's Second");
        Cast(game, "Raise the Alarm");
        Assert.Equal("1/1 White Creature Soldier, 1/1 White Creature Soldier", Made(game));
    }

    [Fact]
    public void Moonlit_Meditation_may_copy_the_enchanted_permanent_for_the_first_tokens_each_turn()
    {
        var game = Start(new Do("Ox"));
        Foe(game);
        var ox = Mine(game, 4, 5, "Ox");
        var it = Play(game, "Moonlit Meditation", "{2}{U}");
        Assert.Equal(ox, On(game, it));
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal((3, 0), (On(game, "Ox") + Tokens(game, P1).Count, Tokens(game).Count));
        Cast(game, "Raise the Alarm");
        Assert.Equal("4/5 Green Creature Bear, 4/5 Green Creature Bear", Made(game));
        Cast(game, "Raise the Alarm");
        Assert.Equal((3, 4), (On(game, "Ox"), Tokens(game).Count));
        Turn(game, P1);
        Cast(game, "Raise the Alarm");
        Assert.Equal(5, On(game, "Ox"));
    }

    [Fact]
    public void Moonlit_Meditation_declined_is_gone_for_the_turn()
    {
        var game = Start(new Do("Ox", yes: false));
        Mine(game, 4, 5, "Ox");
        Play(game, "Moonlit Meditation", "{2}{U}");
        Cast(game, "Raise the Alarm");
        var asked = Of(game).Asked.OfType<YesNo>().Count();
        Assert.Equal(1, asked);
        Cast(game, "Raise the Alarm");
        Assert.Equal((1, 4, asked), (On(game, "Ox"), Tokens(game).Count, Of(game).Asked.OfType<YesNo>().Count()));
    }

    [Fact]
    public void Izzet_Generatorium_gives_one_more_energy_and_draws_once_four_were_paid_this_turn()
    {
        var game = Start();
        var it = Play(game, "Izzet Generatorium", "{U}{R}");
        var (virtuoso, whale) = (Play(game, "Whirler Virtuoso", "{1}{U}{R}"), Play(game, "Aethertide Whale", "{4}{U}{U}"));
        Assert.Equal(11, game.P0().Energy);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Cast(game, "Attune with Aether", P1);
        Assert.Equal(2, game.State.Player(P1).Energy);
        Use(game, virtuoso, "thopter");
        Assert.Equal((8, false), (game.P0().Energy, Offered(game, it, text: "draw")));
        Use(game, whale, "return");
        Assert.Equal((4, 1), (game.P0().Energy, Hand(game)));
        var hand = Hand(game);
        Pay(game, it, "{T}", "draw");
        Assert.Equal(hand + 1, Hand(game));
        Turn(game, P0);
        Assert.False(Offered(game, it, text: "draw"));
        Use(game, whale = Put(game, "Aethertide Whale"), "return");
        Assert.Equal((7, true), (game.P0().Energy, Offered(game, it, text: "draw")));
    }

    [Theory]
    [InlineData("P1")]
    [InlineData("P0")]
    public void Wheel_of_Sun_and_Moon_puts_the_enchanted_players_cards_under_their_library(string who)
    {
        var game = Start(new Do(who));
        var it = As(game, "Wheel of Sun and Moon", "{G}{W}");
        var (player, other) = who == "P1" ? (P1, P0) : (P0, P1);
        var (body, hand, free) = (Put(game, Body("Ox"), player), Held(game, Body("Cat"), player), Put(game, Body("Bull"), other));
        var token = Token(game, player);
        var library = Library(game, player);
        foreach (var id in new[] { body, hand, free, token }) Dies(game, id);
        Assert.Equal((library + 2, "Cat,Ox", 0, Zone.Graveyard), (Library(game, player), Bottoms(game, 2, player), Buried(game, player), In(game, free)));
        Cast(game, "Opt", player);
        Assert.Contains("Opt", Bottoms(game, 2, player));
        if (who == "P0")
        {
            Dies(game, it);
            Assert.Equal(Zone.Library, In(game, it));
        }
    }

    [Fact]
    public void Quina_adds_a_frog_to_your_tokens_and_grows_by_a_frog_sacrificed()
    {
        var game = Start(new Do("Soldier|Frog"));
        var it = Play(game, "Quina, Qu Gourmet", "{2}{G}");
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal((2, 0), (Tokens(game, P1).Count, Tokens(game).Count));
        Cast(game, "Raise the Alarm");
        Assert.Equal("1/1 Green Creature Frog, 1/1 White Creature Soldier, 1/1 White Creature Soldier", Made(game));
        Pay(game, it, "{2}", "sacrifice a frog");
        Assert.Equal(("3/4", "1/1 White Creature Soldier, 1/1 White Creature Soldier"), (PT(game, it), Made(game)));
        Assert.False(Offered(game, it, "{2}", "sacrifice a frog"));
    }

    [Theory]
    [InlineData("life")]
    [InlineData("library")]
    public void Lichs_Mirror_shuffles_all_you_own_away_instead_of_losing(string why)
    {
        var game = Start();
        var it = Play(game, "Lich's Mirror", "{5}");
        var (lent, taken, land, foe) = (Put(game, Body("Lent"), P0), Put(game, Body("Taken"), P1), Put(game, "Island"), Foe(game));
        Give(game, lent, P1); Give(game, taken, P0);
        Held(game, Bear); Token(game);
        foreach (var _ in new int[5]) Grave(game, Bear);
        var away = Exiled(game, Body("Away"));
        Hit(game, foe, P0, 5);
        if (why == "life") Hit(game, foe, P0, 17);
        else { Only(game, "Ox:1"); Draws(game, 2); }
        // Forty forests, or one card that was drawn: and the mirror, a creature, a land, a card of the hand and five of the graveyard; then seven are drawn.
        Assert.Equal((20, 7, (why == "life" ? 40 : 1) + 9 - 7), (Life(game), Hand(game), Library(game)));
        Assert.Equal((0, "Taken", "Foe", false), (Buried(game), Board(game), Board(game, P1), game.State.Over));
        Assert.Equal(Zone.Exile, In(game, away));
        Hit(game, foe, P0, 20);
        Assert.True(game.State.Over);
    }

    [Fact]
    public void Chaos_Warp_on_a_token_reveals_the_top_card_and_never_the_token()
    {
        var game = Start(new Do("Tok"));
        for (var i = 0; i < 8; i++)
        {
            Only(game, "Ox:1", P1);
            Token(game, P1);
            Cast(game, "Chaos Warp");
            Assert.Equal((i + 1, 0, 0), (On(game, "Ox", P1), On(game, "Tok", P1), Library(game, P1)));
        }
    }

    [Fact]
    public void Plated_Pegasus_takes_one_from_the_damage_of_every_spell_to_each()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Upkeep, P1));
        var it = Play(game, "Plated Pegasus", "{2}{W}");
        Assert.Equal("1/2 Flash,Flying", Is(game, it));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 2, 9));
        Cast(game, "Pyroclasm");
        Assert.Equal((1, 1, 1), (Damage(game, it), Damage(game, mine), Damage(game, foe)));
        Cast(game, "Shock"); Cast(game, "Shock"); Cast(game, "Shock", P1);
        Assert.Equal("19:18", Lives(game));
        Hit(game, foe, mine, 2);
        Assert.Equal(3, Damage(game, mine));
    }

    [Fact]
    public void Freyalises_Winds_gives_wind_counters_that_must_be_removed_before_a_permanent_untaps()
    {
        var game = Start();
        Play(game, "Freyalise's Winds", "{2}{G}{G}");
        var (foe, mine, land) = (Foe(game), Mine(game), Put(game, "Forest"));
        var still = Mine(game, name: "Still");
        foreach (var id in new[] { foe, mine, land }) game.Emit(new Tapped(id));
        Settle(game);
        Assert.Equal("1,1,1,0", Counted(game, "wind", foe, mine, land, still));
        Count(game, mine, "wind", 2);
        Turn(game, P1, Step.Untap);
        Assert.Equal(("TTT", "0,3,1"), (Turned(game, foe, mine, land), Counted(game, "wind", foe, mine, land)));
        Turn(game, P0, Step.Untap);
        Assert.Equal(("TTT", "0,0,0"), (Turned(game, foe, mine, land), Counted(game, "wind", foe, mine, land)));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal("UUU", Turned(game, foe, mine, land));
    }

    [Fact]
    public void Freyalises_Winds_give_a_counter_to_a_land_tapped_for_mana()
    {
        var game = Start();
        Put(game, "Freyalise's Winds");
        var land = Put(game, "Forest");
        As(game, Body("Ox", cost: "{G}"), "");
        Assert.Equal(("T", "1"), (Turned(game, land), Counted(game, "wind", land)));
    }

    [Fact]
    public void Freyalises_Winds_dont_hinder_other_ways_to_untap()
    {
        var game = Start();
        Put(game, "Freyalise's Winds");
        var mine = Mine(game);
        game.Emit(new Tapped(mine));
        Settle(game);
        game.Emit(new Untapped(mine));
        Assert.Equal(("U", "1"), (Turned(game, mine), Counted(game, "wind", mine)));
        // It is untapped as the untap step comes: nothing would untap, and the counter stays.
        Turn(game, P0, Step.Untap);
        Assert.Equal("1", Counted(game, "wind", mine));
    }

    [Fact]
    public void Firestorm_Phoenix_returns_revealed_and_waits_for_its_owners_next_turn()
    {
        var game = Start();
        var it = Play(game, "Firestorm Phoenix", "{4}{R}{R}");
        Assert.Equal("3/2 Flying", Is(game, it));
        game.DestroyTogether([it]);
        Settle(game);
        Assert.Equal((Zone.Hand, true), (In(game, it), game.State.Object(it).IsKnownTo(P1)));
        var other = Held(game, "Firestorm Phoenix");
        var ox = Held(game, Body("Ox"));
        Assert.Equal((false, true, true), (Playable(game, it, "{4}{R}{R}"), Playable(game, other, "{4}{R}{R}"), Playable(game, ox, "{1}{G}")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(Playable(game, it, "{4}{R}{R}"));
        As(game, it, "{4}{R}{R}");
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("P1", "20:15", 0)]
    [InlineData("Ox", "20:20", 5)]
    public void Phyrexian_Vindicator_turns_all_damage_dealt_to_it_on_any_other_target(string at, string lives, int hurt)
    {
        var game = Start(new Do("Phyrexian Vindicator|" + at));
        var it = Play(game, "Phyrexian Vindicator", "{W}{W}{W}{W}");
        Assert.Equal("5/5 Flying", Is(game, it));
        var (foe, ox) = (Foe(game), Foe(game, 1, 9, "Ox"));
        Hit(game, foe, it, 5);
        Assert.Equal((0, lives, hurt, "Foe,Ox,P0,P1"), (Damage(game, it), Lives(game), Damage(game, ox), Offer(game)));
    }

    [Fact]
    public void Phyrexian_Vindicator_deals_once_for_combat_damage_of_two_blockers()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Phyrexian Vindicator");
        Melee(game, it, Foe(game, 3, 3, keywords: "Flying"), Foe(game, 4, 4, "Ox", keywords: "Reach"));
        Assert.Equal((0, "20:13"), (Damage(game, it), Lives(game)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Ugins_Nexus_makes_players_skip_extra_turns(bool there, int active)
    {
        var game = Start(new Do("P0"));
        if (there) Play(game, "Ugin's Nexus", "{5}");
        Cast(game, "Time Warp");
        Assert.Equal([P0], game.ExtraTurns);
        game.Run(2);
        Assert.Equal((2, new PlayerId(active)), (game.State.Turn, game.State.ActivePlayer));
    }

    [Fact]
    public void Ugins_Nexus_is_exiled_from_the_battlefield_for_an_extra_turn()
    {
        var game = Start();
        var (it, card) = (Put(game, "Ugin's Nexus"), Held(game, "Ugin's Nexus"));
        Dies(game, card);
        Assert.Equal((Zone.Graveyard, 0), (In(game, card), game.ExtraTurns.Count));
        Dies(game, it);
        Assert.Equal((Zone.Exile, P0), (In(game, it), Assert.Single(game.ExtraTurns)));
        game.Run(2);
        Assert.Equal(P0, game.State.ActivePlayer);
    }

    [Fact]
    public void Ugins_Nexus_gives_a_turn_for_the_second_one_too()
    {
        var game = Start();
        Put(game, "Ugin's Nexus");
        Play(game, "Ugin's Nexus", "{5}");
        Assert.Equal((1, "Ugin's Nexus", 1), (On(game, "Ugin's Nexus"), ExileOf(game), game.ExtraTurns.Count));
    }

    [Fact]
    public void Artificial_Evolution_changes_a_creature_type_in_a_permanents_text_for_good()
    {
        var game = Start(new Do("Goblin King"));
        var (king, goblin, elf) = (Put(game, "Goblin King", P1), Foe(game, 1, 1, "Goblin", "Goblin"), Foe(game, 1, 1, "Elf", "Elf"));
        Of(game).Words = ["Goblin", "Elf"];
        Play(game, "Artificial Evolution", "{U}");
        Assert.Equal(("2/2 Red Creature Elf", "1/1", "2/2 Mountainwalk"), (Looks(game, king), PT(game, goblin), Is(game, elf)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(("1/1", "2/2"), (PT(game, goblin), PT(game, elf)));
        Assert.DoesNotContain("Wall", Of(game).Asked.OfType<ChooseOne>().Last().Options);
    }

    [Fact]
    public void Artificial_Evolution_changes_the_tokens_of_a_spell()
    {
        var game = Start(new Do("Dragon Fodder"));
        Of(game).Words = ["Goblin", "Elf"];
        Cast(game, "Dragon Fodder", settle: false);
        Play(game, "Artificial Evolution", "{U}");
        Assert.Equal("1/1 Red Creature Elf, 1/1 Red Creature Elf", Made(game));
    }

    [Fact]
    public void New_Blood_can_make_vampires_of_the_tokens_a_creature_creates()
    {
        var game = Start(new Do("Selesnya Evangel|Thrall"));
        var it = Put(game, "Selesnya Evangel", P1);
        Mine(game, name: "Thrall", type: "Vampire"); Mine(game, name: "Ox");
        Of(game).Words = ["Saproling"];
        As(game, "New Blood", "{2}{B}{B}");
        game.Emit(new SummoningSicknessCleared(P0));
        Say(game, "", "Ox");
        Use(game, it);
        Assert.Equal("1/1 Green Creature Vampire", Made(game));
    }

    [Fact]
    public void Worlds_Within_Worlds_exchanges_the_creatures_on_the_battlefield_for_those_in_hand()
    {
        var game = Start(new Do("Cat|Cow"));
        Mine(game); Token(game); Foe(game); Stone(game);
        Held(game, Body("Cat")); Held(game, Body("Cow")); Held(game, Body("Kept")); Held(game, Thing("Rock", "{2}", "Artifact"));
        Held(game, Body("Dog"), P1);
        var lent = Put(game, Body("Lent"), P1);
        Give(game, lent, P0);
        var it = Play(game, "Worlds Within Worlds", "{5}{G}{U}");
        Assert.Equal(("Cat,Cow,Stone", "Dog", "Kept,Mine,Rock", "Foe,Lent", Zone.Exile), (Board(game), Board(game, P1), HandOf(game), HandOf(game, P1), In(game, it)));
        Assert.Equal("Cat,Cow,Kept", Offer(game));
    }

    [Theory]
    [InlineData("Mine|Lent|Theirs", "Lent,Mine", "Stone,Theirs")]
    [InlineData("", "", "Mine,Stone,Theirs")]
    public void Leave_returns_any_number_of_permanents_you_own(string wants, string hand, string left)
    {
        var game = Start(new Do(wants, few: true));
        Say(game, "target", wants);
        Mine(game); Stone(game);
        var (lent, theirs) = (Put(game, Body("Lent"), P0), Put(game, Body("Theirs"), P1));
        Give(game, lent, P1); Give(game, theirs, P0);
        As(game, "Leave // Chance", "{1}{W}");
        Assert.Equal((hand, left), (HandOf(game), Board(game)));
        Assert.Equal("Lent,Mine,Stone", Offer(game, "target"));
    }

    [Theory]
    [InlineData("A|B", "C", 2)]
    [InlineData("", "A,B,C", 0)]
    public void Chance_discards_any_number_and_draws_that_many_from_the_graveyard(string thrown, string kept, int drawn)
    {
        var game = Start();
        Say(game, "", thrown);
        foreach (var name in new[] { "A", "B", "C" }) Held(game, Body(name));
        var it = Held(game, "Leave // Chance");
        Assert.False(For(game, it, "{3}{R}", "back"));
        game.MoveToZone(it, Zone.Graveyard);
        foreach (var less in TooLittle("{3}{R}")) Assert.False(For(game, it, less));
        Assert.False(For(game, it, "{3}{W}", "front"));
        As(game, it, "{3}{R}", "back");
        Assert.Equal((kept, drawn, Zone.Exile), (HandOf(game).Replace(",Forest", ""), HandOf(game).Split(',').Count(x => x == "Forest"), In(game, it)));
    }

    [Theory]
    [InlineData("A|B|C|D", 3)]
    [InlineData("B", 1)]
    public void Aberrant_Return_brings_up_to_three_creatures_from_any_graveyard_with_a_counter_each(string wants, int count)
    {
        var game = Start();
        Say(game, "target", wants);
        List<ObjectId> all = [Grave(game, Body("A")), Grave(game, Body("B", 3, 3), P1), Grave(game, Body("C")), Grave(game, Body("D"))];
        Grave(game, Thing("Rock", "{1}", "Artifact"));
        Play(game, "Aberrant Return", "{4}{B}{B}");
        List<ObjectId> back = [.. all.Where(x => In(game, x) == Zone.Battlefield)];
        Assert.Equal((count, count, "2/2", "A,B,C,D"), (back.Count, back.Count(x => game.State.Object(x).Controller == P0 && Counters(game, x, "-1/-1") == 1), PT(game, all[1]), Offer(game, "target")));
    }

    [Fact]
    public void Aberrant_Return_needs_a_target()
    {
        var game = Start();
        var it = Held(game, "Aberrant Return");
        Grave(game, Thing("Rock", "{1}", "Artifact"));
        Assert.False(For(game, it, "{4}{B}{B}"));
        Grave(game, Body("Ox"), P1);
        Assert.True(For(game, it, "{4}{B}{B}"));
    }

    [Fact]
    public void Rally_the_Ancestors_returns_your_small_creatures_until_your_next_upkeep()
    {
        var game = Start();
        ObjectId[] all = [Grave(game, Creature("One", cost: "{G}")), Grave(game, Creature("Two")), Grave(game, Creature("Three", cost: "{2}{G}")), Grave(game, Creature("Foe"), P1), Grave(game, Thing("Rock", "{1}", "Artifact"))];
        var it = As(game, "Rally the Ancestors", "{2}{W}{W}");
        Assert.Equal(("Battlefield,Battlefield,Graveyard,Graveyard,Graveyard", Zone.Exile), (Zones(game, all), In(game, it)));
        var mine = Mine(game);
        Turn(game, P1, Step.Upkeep, Step.Main1, Step.End);
        Assert.Equal("Battlefield,Battlefield", Zones(game, all[..2]));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("Exile,Exile,Battlefield", Zones(game, all[0], all[1], mine));
    }

    [Fact]
    public void Dusk_destroys_creatures_with_power_three_or_more_and_Dawn_returns_those_of_two_or_less()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, 3, 1, "Ram"), Mine(game, 2, 9, "Ox"), Foe(game, 4, 4)];
        var it = Put(game, "Dusk // Dawn", P0, Zone.Hand);
        As(game, it, "{2}{W}{W}", "front");
        Assert.Equal(("Graveyard,Battlefield,Graveyard", Zone.Graveyard), (Zones(game, all), In(game, it)));
        Grave(game, Body("A", 2, 7)); Grave(game, Body("B", 0, 1)); Grave(game, Thing("Rock", "{1}", "Artifact")); Grave(game, Body("C", 1, 1), P1);
        foreach (var less in TooLittle("{3}{W}{W}")) Assert.False(For(game, it, less));
        As(game, it, "{3}{W}{W}", "back");
        Assert.Equal(("A,B", "Ram,Rock", Zone.Exile), (HandOf(game), GraveOf(game), In(game, it)));
    }

    [Fact]
    public void Retether_returns_your_auras_onto_creatures_only()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        game.Emit(new Tapped(Put(game, "Forest")));
        ObjectId[] auras = [Grave(game, "Holy Strength"), Grave(game, "Pacifism"), Grave(game, "Wild Growth"), Grave(game, "Pacifism", P1), Grave(game, Thing("Charm", "{1}", "Enchantment"))];
        Say(game, "Holy Strength", "Mine");
        Play(game, "Retether", "{3}{W}");
        Assert.Equal("Battlefield,Battlefield,Graveyard,Graveyard,Graveyard", Zones(game, auras));
        Assert.All(auras[..2], x => Assert.Contains(On(game, x).Value, new[] { mine, foe }));
        Assert.Equal((P0, foe), (game.State.Object(auras[1]).Controller, On(game, auras[1])));
    }

    [Fact]
    public void Retether_leaves_auras_in_the_graveyard_when_there_is_no_creature()
    {
        var game = Start();
        game.Emit(new Tapped(Put(game, "Forest")));
        var (aura, growth) = (Grave(game, "Holy Strength"), Grave(game, "Wild Growth"));
        Play(game, "Retether", "{3}{W}");
        Assert.Equal("Graveyard,Graveyard", Zones(game, aura, growth));
    }

    [Theory]
    [InlineData(true, "Island,Ox", 3)]
    [InlineData(false, "Forest,Cat", 0)]
    public void Druidic_Ritual_may_mill_three_and_returns_a_creature_and_a_land(bool mill, string back, int milled)
    {
        var game = Start(new Do("Ox|Island", yes: mill));
        Grave(game, Body("Cat")); Grave(game, "Forest"); Grave(game, Thing("Rock", "{1}", "Artifact"));
        Deck(game, "Ox:2 Island Rune:1:Instant");
        var library = Library(game);
        Play(game, "Druidic Ritual", "{2}{G}");
        Assert.Equal((milled, string.Join(",", back.Split(',').Order())), (library - Library(game), HandOf(game)));
    }

    [Theory]
    [InlineData("creature", "tap", "TUUU")]
    [InlineData("artifact", "tap", "UTUU")]
    [InlineData("land", "tap", "UUTU")]
    [InlineData("land", "untap", "UUUU")]
    public void Turnabout_taps_or_untaps_all_of_a_type_a_player_controls(string type, string how, string now)
    {
        var game = Start(new Do("P1"));
        ObjectId[] all = [Foe(game), Stone(game, P1), Put(game, "Plains", P1), Mine(game)];
        var (land, creature) = (Put(game, "Island", P1), Foe(game, name: "Ox"));
        foreach (var id in new[] { land, creature }) game.Emit(new Tapped(id));
        Of(game).Words = [type, how];
        Play(game, "Turnabout", "{2}{U}{U}");
        Assert.Equal(now + (how == "untap" ? "UT" : "TT"), Turned(game, all) + Turned(game, land, creature));
    }

    [Theory]
    [InlineData("Elk", "{2}{W}", 5)]
    [InlineData("Ox", "{2}{G}", 5)]
    public void Talaras_Bane_discards_a_green_or_white_creature_for_its_toughness_in_life(string name, string cost, int life)
    {
        var game = Start(new Do("Rat|Charm|" + name));
        Held(game, Body(name, 1, 5, cost: cost), P1); Held(game, Body("Cub", 1, 1), P1); Held(game, Body("Rat", cost: "{B}"), P1); Held(game, Thing("Charm", "{G}", "Instant"), P1);
        Play(game, "Talara's Bane", "{1}{B}");
        Assert.Equal(($"{20 + life}:20", name, string.Join(",", new[] { "Cub", name }.Order())), (Lives(game), GraveOf(game, P1), Offer(game)));
    }

    [Fact]
    public void Talaras_Bane_does_nothing_without_such_a_creature()
    {
        var game = Start();
        Held(game, Body("Rat", 2, 2, cost: "{B}"), P1);
        Play(game, "Talara's Bane", "{1}{B}");
        Assert.Equal(("20:20", 1), (Lives(game), Hand(game, P1)));
    }

    [Fact]
    public void Divine_Reckoning_leaves_each_player_one_creature_and_flashes_back()
    {
        var game = Start(new Do("Foe|Ox"), new Do("Mine|Bull"));
        Mine(game); Mine(game, name: "Ox"); Foe(game); Foe(game, name: "Bull"); Stone(game);
        var it = Play(game, "Divine Reckoning", "{2}{W}{W}");
        Assert.Equal(("Ox,Stone", "Bull"), (Board(game), Board(game, P1)));
        Mine(game);
        Say(game, "", "Mine");
        foreach (var less in TooLittle("{5}{W}{W}")) Assert.False(For(game, it, less));
        As(game, it, "{5}{W}{W}", "with flashback");
        Assert.Equal(("Mine,Stone", "Bull", Zone.Exile), (Board(game), Board(game, P1), In(game, it)));
    }

    [Fact]
    public void The_Nipton_Lottery_takes_a_random_creature_for_the_turn_and_destroys_the_others()
    {
        var game = Start();
        ObjectId[] all = [Foe(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C", keywords: "Hexproof")];
        foreach (var id in all) game.Emit(new Tapped(id));
        Stone(game);
        Play(game, "The Nipton Lottery", "{2}{B}{R}");
        var won = Assert.Single(all, x => In(game, x) == Zone.Battlefield);
        Assert.Equal((P0, "U", true), (game.State.Object(won).Controller, Turned(game, won), Has(game, won, "Haste")));
        Assert.Equal((1, 2), (On(game, "Stone"), Buried(game, P1)));
        Turn(game, P1);
        Assert.Equal((P1, false), (game.State.Object(won).Controller, Has(game, won, "Haste")));
    }

    [Fact]
    public void Fast_gives_haste_and_lets_only_vehicles_and_hasty_creatures_block()
    {
        var game = Start(new Do("Mine"));
        var (slow, hasty, copter) = (Foe(game, name: "Slow"), Foe(game, name: "Hasty", keywords: "Haste"), Put(game, "Smuggler's Copter", P1));
        Use(game, copter, "crew", P1);
        game.Emit(new Untapped(slow)); game.Emit(new Untapped(hasty));
        var mine = Mine(game, 2, 20);
        As(game, "Fast // Furious", "{1}{R}", "front");
        Assert.True(Has(game, mine, "Haste"));
        Declare(game, mine);
        Assert.Equal("Hasty,Smuggler's Copter", string.Join(",", Blocks(game, (slow, mine), (hasty, mine), (copter, mine)).Split(',').Order()));
        Turn(game, P1);
        Assert.False(Has(game, mine, "Haste"));
    }

    [Fact(Skip = "fault: the other half, Furious, is missing from the card database")]
    public void Fast_can_be_fused_with_Furious()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game, 2, 20), Foe(game));
        As(game, "Fast // Furious", "{3}{R}{R}", "fused");
        Assert.Equal((true, "5/20"), (Has(game, mine, "Haste"), PT(game, mine)));
        As(game, "Fast // Furious", "{2}{R}", "back");
        Assert.Equal("8/20 2/2", PTs(game, mine, foe));
    }

    [Theory]
    [InlineData("{3}{U}{U}", 3, 1, "TTTTTT", 7)]
    [InlineData("{9}{U}{U}", 9, 1, "TTTTTT", 7)]
    [InlineData("{10}{U}{U}", 10, 0, "UUUUUT", 10)]
    public void Finale_of_Revelation_draws_x_and_much_more_from_ten_on(string mana, int drawn, int buried, string lands, int kept)
    {
        var game = Start();
        ObjectId[] all = Lands(game, 6);
        foreach (var id in all) game.Emit(new Tapped(id));
        Grave(game, Bear);
        var it = As(game, "Finale of Revelation", mana);
        Assert.Equal((drawn, buried, Zone.Exile, 41 - drawn - buried), (Hand(game), Buried(game), In(game, it), Library(game)));
        Assert.Equal(lands, string.Concat(Turned(game, all).OrderDescending()));
        Turn(game, P1);
        Assert.Equal(Math.Min(kept, drawn), Hand(game));
    }

    [Theory]
    [InlineData("Foe", true, true, 1)]
    [InlineData("Relic", true, false, 0)]
    [InlineData("", true, true, 1)]
    [InlineData("Stone", true, true, 0)]
    public void Banishing_Slash_destroys_up_to_one_and_makes_a_samurai_beside_an_artifact_and_an_enchantment(string target, bool stone, bool charm, int made)
    {
        var game = Start();
        Say(game, "target", target);
        var foe = Foe(game); Foe(game, name: "Awake");
        game.Emit(new Tapped(foe));
        Stone(game, P1, "Relic"); Charm(game, P1, "Spell");
        if (stone) Stone(game);
        if (charm) Charm(game);
        Play(game, "Banishing Slash", "{W}{W}");
        Assert.Equal(made == 1 ? "2/2 White Creature Samurai" : "", Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Vigilance")));
        Assert.Equal(target is "Foe" or "Relic" ? target : "", GraveOf(game, P1));
        Assert.Equal("Foe,Relic,Spell" + (stone ? ",Stone" : ""), Offer(game, "target").Replace("Charm,", ""));
    }

    [Theory]
    [InlineData(2, "4/4", 4, 3)]
    [InlineData(3, "3/2", 3, 3)]
    [InlineData(1, "1/2", 1, 3)]
    public void Savage_Swipe_strengthens_a_creature_of_power_two_before_the_fight(int power, string now, int hurt, int back)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game, power, 2), Foe(game, 3, 9));
        Play(game, "Savage Swipe", "{G}", settle: false);
        var before = PT(game, mine);
        ResolveTop(game);
        Assert.Equal(($"{power}/2", hurt), (before, Damage(game, foe)));
        if (power == 2) Assert.Equal((now, back), (PT(game, mine), Damage(game, mine)));
        else Assert.Equal(Zone.Graveyard, In(game, mine));
        Turn(game, P1);
        if (power == 2) Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Savage_Swipe_still_strengthens_when_the_other_creature_is_gone()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game, 3, 9));
        Play(game, "Savage Swipe", "{G}", settle: false);
        game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal(("4/4", 0), (PT(game, mine), Damage(game, mine)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Land_Grant_is_free_for_showing_a_hand_without_lands_and_finds_a_forest(bool land)
    {
        var game = Start(new Do("Tropical Island"));
        var ox = Held(game, Body("Ox"));
        if (land) Held(game, "Island");
        Shelve(game, "Tropical Island"); Shelve(game, "Island");
        if (land)
        {
            var it = Held(game, "Land Grant");
            Assert.False(For(game, it, "{1}"));
            Play(game, "Land Grant", "{1}{G}");
            Assert.Equal("Island,Land Grant,Ox,Tropical Island", HandOf(game));
            return;
        }
        As(game, "Land Grant", "");
        Assert.Equal(("Ox,Tropical Island", true), (HandOf(game), Shuffled(game)));
        Assert.Contains(game.Log, x => x is Revealed shown && shown.Objects.Contains(ox));
        Assert.DoesNotContain("Island", Offer(game).Split(','));
    }

    [Theory]
    [InlineData(1, 4, false, 17, 3)]
    [InlineData(4, 4, false, 20, 0)]
    [InlineData(5, 4, false, 20, 0)]
    [InlineData(1, 4, true, 14, 6)]
    public void Spiteful_Repossession_deals_the_difference_in_lands_and_makes_a_treasure_for_each_damage(int mine, int theirs, bool doubled, int life, int treasures)
    {
        var game = Start();
        foreach (var id in Lands(game, mine)) game.Emit(new Tapped(id));
        Lands(game, theirs, "Plains", P1);
        if (doubled) Put(game, "Furnace of Rath");
        Play(game, "Spiteful Repossession", "{4}{R}");
        Assert.Equal((life, 20, treasures, 0), (Life(game, P1), Life(game), On(game, "Treasure"), On(game, "Treasure", P1)));
    }

    [Theory]
    [InlineData(15, "P1", "15:16", "Hand")]
    [InlineData(16, "P1", "16:16", "Graveyard")]
    [InlineData(19, "Jace Beleren", "19:20", "Hand")]
    [InlineData(20, "Jace Beleren", "20:20", "Graveyard")]
    public void Pulse_of_the_Forge_returns_while_the_other_has_more_life(int life, string target, string lives, string zone)
    {
        var game = Start(new Do(target));
        var jace = Put(game, "Jace Beleren", P1);
        game.Emit(new CountersChanged(jace, "loyalty", 9 - Loyalty(game, jace)));
        Gain(game, life - 20);
        var it = Play(game, "Pulse of the Forge", "{1}{R}{R}");
        Assert.Equal((lives, zone, target == "P1" ? 9 : 5), (Lives(game), In(game, it).ToString(), Loyalty(game, jace)));
        Assert.Equal("Jace Beleren,P0,P1", Offer(game));
    }

    [Theory]
    [InlineData("{2}{B}", 2)]
    [InlineData("{6}{B}", 6)]
    public void Zero_Point_Ballad_destroys_by_toughness_and_from_six_on_gives_you_one_of_the_dead(string mana, int lost)
    {
        var game = Start(new Do("Old|Foe"));
        Grave(game, Body("Old")); Stone(game); Foe(game, 1, 2); Mine(game, 1, 1, "Small"); Mine(game, 1, 7, "Big"); Foe(game, 1, 7, "Large");
        As(game, "Zero Point Ballad", mana);
        Assert.Equal($"{20 - lost}:20", Lives(game));
        if (lost == 2) Assert.Equal(("Big,Stone", "Large", "Old,Small,Zero Point Ballad"), (Board(game), Board(game, P1), GraveOf(game)));
        else Assert.Equal(("Big,Foe,Stone", "Large", "Foe,Small"), (Board(game), Board(game, P1), Offer(game)));
    }

    [Theory]
    [InlineData("Elf", 1)]
    [InlineData("Ox", 0)]
    public void Soul_Search_exiles_a_nonland_card_and_makes_a_spirit_for_a_cheap_one(string chosen, int spirits)
    {
        var game = Start(new Do("Plains|" + chosen));
        Held(game, Body("Elf", cost: "{G}"), P1); Held(game, Body("Ox"), P1); Held(game, "Plains", P1);
        Play(game, "Soul Search", "{W}{B}");
        Assert.Equal((chosen, "Elf,Ox"), (ExileOf(game, P1), Offer(game)));
        Assert.Equal(spirits == 1 ? "1/1 White Black Creature Spirit" : "", Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    [Fact]
    public void Soul_Search_makes_no_spirit_without_a_card()
    {
        var game = Start();
        Held(game, "Plains", P1);
        Play(game, "Soul Search", "{W}{B}");
        Assert.Equal((0, 1), (Tokens(game).Count, Hand(game, P1)));
    }

    [Theory]
    [InlineData(3, "Exile")]
    [InlineData(4, "Exile")]
    [InlineData(5, "Battlefield")]
    public void Titans_Presence_exiles_a_creature_no_stronger_than_the_colorless_one_you_reveal(int power, string zone)
    {
        var game = Start(new Do("Foe|Golem"));
        var it = Held(game, "Titan's Presence");
        var foe = Foe(game, power, 9);
        Held(game, Body("Ox", 9, 9));
        Assert.False(For(game, it, "{3}"));
        game.MoveToZone(it, Zone.Library);
        var golem = Held(game, Golem(power: 4)); Held(game, Golem("Bot", 1));
        Play(game, "Titan's Presence", "{3}");
        Assert.Equal((zone, Zone.Hand), (In(game, foe).ToString(), In(game, golem)));
        Assert.Contains(game.Log, x => x is Revealed shown && shown.Objects.Contains(golem));
        Assert.Contains(Of(game).Offers, x => x.Names == "Bot,Golem");
    }

    [Theory]
    [InlineData(true, "", "A,B")]
    [InlineData(false, "A", "B")]
    public void Ego_Drain_discards_a_nonland_card_and_costs_you_one_without_a_faerie(bool faerie, string exiled, string hand)
    {
        var game = Start(new Do("Plains|Ox|A"));
        if (faerie) Mine(game, type: "Faerie");
        else Foe(game, type: "Faerie");
        Held(game, Body("A")); Held(game, Body("B"));
        Held(game, Body("Elk"), P1); Held(game, Body("Ox"), P1); Held(game, "Plains", P1);
        Play(game, "Ego Drain", "{B}");
        Assert.Equal(("Ox", exiled, hand), (GraveOf(game, P1), ExileOf(game), HandOf(game)));
        Assert.Contains(Of(game).Offers, x => x.Names == "Elk,Ox");
    }

    [Theory]
    [InlineData("draws two|destroy", 2, 1, 0)]
    [InlineData("destroy|5 damage", 0, 0, 0)]
    [InlineData("5 damage|draws two", 0, 1, 5)]
    public void Flame_of_Anor_has_one_mode_without_a_wizard(string modes, int drawn, int relics, int hurt)
    {
        var game = Start(new Do("P0|Relic|Foe"));
        var foe = Foe(game, 2, 9);
        Foe(game, type: "Wizard", name: "Wiz");
        Stone(game, P1, "Relic");
        Of(game).Words = [.. modes.Split('|')];
        Play(game, "Flame of Anor", "{1}{U}{R}");
        Assert.Equal((drawn, relics, hurt), (Hand(game), On(game, "Relic", P1), Damage(game, foe)));
    }

    [Fact]
    public void Flame_of_Anor_has_two_modes_with_a_wizard_even_if_it_is_gone_by_then()
    {
        var game = Start(new Do("P0|Relic|Foe"));
        var foe = Foe(game, 2, 9);
        var wizard = Mine(game, type: "Wizard");
        Stone(game, P1, "Relic");
        Of(game).Words = ["draws two", "5 damage", "destroy"];
        Play(game, "Flame of Anor", "{1}{U}{R}", settle: false);
        game.MoveToZone(wizard, Zone.Graveyard);
        Settle(game);
        Assert.Equal((2, 1, 5), (Hand(game), On(game, "Relic", P1), Damage(game, foe)));
    }

    [Theory]
    [InlineData("none", 2)]
    [InlineData("mine", 4)]
    [InlineData("theirs", 2)]
    [InlineData("gone", 4)]
    [InlineData("late", 2)]
    public void Steer_Clear_deals_four_if_you_controlled_a_mount_as_you_cast_it(string mount, int hurt)
    {
        var game = Start(new Do("Idle|Blocker|Attacker"));
        var (attacker, blocker) = (Mine(game, 1, 9, "Attacker"), Foe(game, 1, 9, "Blocker"));
        Foe(game, name: "Idle");
        var horse = mount is "mine" or "gone" ? Mine(game, 1, 1, "Horse", "Mount") : default;
        if (mount == "theirs") Foe(game, 1, 1, "Horse", "Mount");
        Assert.False(For(game, Held(game, "Steer Clear"), "{W}"));
        Declare(game, attacker);
        Blocks(game, (blocker, attacker));
        Play(game, "Steer Clear", "{W}", settle: false);
        if (mount == "gone") game.MoveToZone(horse, Zone.Graveyard);
        if (mount == "late") Mine(game, 1, 1, "Horse", "Mount");
        Settle(game);
        Assert.Equal((hurt, "Attacker,Blocker"), (Damage(game, blocker), Offer(game)));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 3)]
    public void Brood_Birthing_makes_three_spawn_beside_another_and_else_one(int spawn, int made)
    {
        var game = Start();
        Foe(game, type: "Eldrazi Spawn");
        Mine(game, type: "Eldrazi");
        if (spawn == 1) Mine(game, type: "Eldrazi Spawn", name: "Spawn");
        Play(game, "Brood Birthing", "{1}{R}");
        Assert.Equal(string.Join(", ", Enumerable.Repeat("0/1 Colorless Creature Eldrazi Spawn", made)), Made(game));
        var ox = Held(game, Thing("Rock", $"{{{made}}}", "Artifact"));
        Assert.True(For(game, ox, ""));
        As(game, ox, "");
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void Scarring_Memories_has_flash_beside_an_attacking_legendary_creature(bool legendary, bool attacks, bool castable)
    {
        var game = Start(null, new Do("Ox|B"));
        var hero = legendary ? Put(game, Hero("Hero"), P0) : Mine(game);
        var other = Mine(game, name: "Other");
        Foe(game); Foe(game, name: "Ox"); Held(game, Body("A"), P1); Held(game, Body("B"), P1);
        var it = Held(game, "Scarring Memories");
        Declare(game, attacks ? hero : other);
        Assert.Equal(castable, For(game, it, "{3}{B}"));
        if (!castable)
        {
            game.Emit(new CombatEnded());
            Go(game, Step.Main2);
        }
        foreach (var less in TooLittle("{3}{B}")) Assert.False(For(game, it, less));
        As(game, it, "{3}{B}");
        Assert.Equal(("Foe", "A", "20:17"), (Board(game, P1), HandOf(game, P1), Lives(game)));
    }

    [Fact]
    public void Spry_and_Mighty_draws_the_difference_in_power_and_strengthens_both_by_it()
    {
        var game = Start(new Do("Foe|Mine|Ram"));
        var (mine, ram, ox, foe) = (Mine(game, 2, 2), Mine(game, 5, 3, "Ram"), Mine(game, 1, 1, "Ox"), Foe(game));
        Play(game, "Spry and Mighty", "{4}{G}");
        Assert.Equal((3, "5/5 Trample; 8/6 Trample; 1/1; 2/2"), (Hand(game), Is(game, mine, ram, ox, foe)));
        Turn(game, P1);
        Assert.Equal("2/2; 5/3", Is(game, mine, ram));
    }

    [Fact]
    public void Spry_and_Mighty_does_nothing_with_one_creature()
    {
        var game = Start();
        var mine = Mine(game, 4, 4); Foe(game);
        Play(game, "Spry and Mighty", "{4}{G}");
        Assert.Equal((0, "4/4"), (Hand(game), Is(game, mine)));
    }

    [Theory]
    [InlineData("Lent", true)]
    [InlineData("Token", false)]
    public void Flood_of_Tears_may_put_a_permanent_down_after_four_nontokens_of_yours_returned(string fourth, bool put)
    {
        var game = Start(new Do("Trick|Ox"));
        Mine(game, name: "Ox"); Stone(game); Charm(game);
        var forest = Put(game, "Forest");
        game.Emit(new Tapped(forest));
        if (fourth == "Token") Token(game);
        else Give(game, Put(game, Body("Lent"), P1), P0);
        Foe(game); Foe(game); Held(game, Trick());
        Play(game, "Flood of Tears", "{4}{U}{U}");
        Assert.Equal((put ? "Forest,Ox" : "Forest", "", put ? "Charm,Stone,Trick" : "Charm,Ox,Stone,Trick"), (Board(game), Board(game, P1), HandOf(game)));
        Assert.Equal(put ? 3 : 2, Hand(game, P1));
        if (put) Assert.Equal("Charm,Ox,Stone", Offer(game));
    }

    [Theory]
    [InlineData(2, "none", true)]
    [InlineData(3, "none", false)]
    [InlineData(4, "mine", true)]
    [InlineData(5, "mine", false)]
    [InlineData(4, "theirs", false)]
    [InlineData(4, "token", true)]
    public void Fatal_Push_destroys_up_to_two_or_with_revolt_up_to_four(int value, string left, bool dead)
    {
        var game = Start(new Do("Foe"));
        if (left == "mine") game.MoveToZone(Put(game, "Forest"), Zone.Hand);
        if (left == "theirs") Dies(game, Foe(game, name: "Ox"));
        if (left == "token") Dies(game, Token(game));
        var foe = Foe(game, cost: $"{{{value}}}");
        Play(game, "Fatal Push", "{B}");
        Assert.Equal(dead ? Zone.Graveyard : Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData(true, "3/10", 3)]
    [InlineData(false, "2/9", 2)]
    public void Malamet_Battle_Glyph_gives_a_creature_that_entered_this_turn_a_counter_before_the_fight(bool now, string size, int hurt)
    {
        var game = Start(new Do("Mine|Foe"));
        var mine = Mine(game, 2, 9);
        if (!now) { Turn(game, P1); Turn(game, P0); }
        var foe = Foe(game, 1, 9);
        Play(game, "Malamet Battle Glyph", "{G}");
        Assert.Equal((size, 1, hurt), (PT(game, mine), Damage(game, mine), Damage(game, foe)));
    }

    [Theory]
    [InlineData("theirs", true)]
    [InlineData("mine", false)]
    [InlineData("earlier", false)]
    [InlineData("charm", false)]
    public void Baloth_Cage_Trap_costs_two_when_an_opponents_artifact_entered_this_turn(string what, bool cheap)
    {
        var game = Start();
        if (what == "charm") Charm(game, P1);
        else Stone(game, what == "mine" ? P0 : P1);
        Settle(game);
        if (what == "earlier") Turn(game, P1);
        var it = Held(game, "Baloth Cage Trap");
        Assert.Equal((cheap, false, true), (For(game, it, "{1}{G}"), For(game, it, "{G}") || For(game, it, "{2}"), For(game, it, "{3}{G}{G}")));
        As(game, it, cheap ? "{1}{G}" : "{3}{G}{G}");
        Assert.Equal("4/4 Green Creature Beast", Made(game));
    }

    [Theory]
    [InlineData("two", true)]
    [InlineData("twice", false)]
    [InlineData("artifact", false)]
    [InlineData("them", false)]
    [InlineData("own", true)]
    public void Inferno_Trap_costs_one_when_two_creatures_dealt_you_damage_this_turn(string what, bool cheap)
    {
        var game = Start(new Do("Ox"));
        var (foe, other, stone, ox) = (Foe(game), what == "own" ? Mine(game) : Foe(game, name: "Other"), Stone(game, P1), Foe(game, 1, 9, "Ox"));
        var hurt = what == "them" ? P1 : P0;
        Hit(game, foe, hurt, 1);
        Hit(game, what == "twice" ? foe : what == "artifact" ? stone : other, hurt, 1, false);
        var it = Held(game, "Inferno Trap");
        Assert.Equal((cheap, false, true), (For(game, it, "{R}"), For(game, it, "{1}"), For(game, it, "{3}{R}")));
        As(game, it, cheap ? "{R}" : "{3}{R}");
        Assert.Equal(4, Damage(game, ox));
        Turn(game, P1);
        Assert.False(For(game, Held(game, "Inferno Trap"), "{R}"));
    }

    [Theory]
    [InlineData(10, 3)]
    [InlineData(9, 2)]
    public void Secrets_of_the_Golden_City_draws_three_with_the_citys_blessing(int lands, int drawn)
    {
        var game = Start();
        foreach (var id in Lands(game, lands)) game.Emit(new Tapped(id));
        Play(game, "Secrets of the Golden City", "{1}{U}{U}");
        Assert.Equal((drawn, lands == 10), (Hand(game), game.P0().CitysBlessing));
        game.DestroyTogether([.. Copies(game, "Forest")]);
        Play(game, "Secrets of the Golden City", "{1}{U}{U}");
        Assert.Equal(2 * drawn, Hand(game));
    }

    [Theory]
    [InlineData("Mount", 1, "3/10", 3)]
    [InlineData("Bear", 0, "2/9", 3)]
    public void Throw_from_the_Saddle_strengthens_a_creature_that_then_deals_its_power(string type, int counters, string later, int hurt)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game, 2, 9, type: type), Foe(game, 5, 9));
        Play(game, "Throw from the Saddle", "{1}{G}");
        Assert.Equal(("3/10", counters, hurt, 0), (PT(game, mine), Counters(game, mine), Damage(game, foe), Damage(game, mine)));
        Turn(game, P1);
        Assert.Equal(later, PT(game, mine));
    }

    [Theory]
    [InlineData("plain", 0, "2/2")]
    [InlineData("legend", 1, "3/3")]
    [InlineData("enchantment", 1, "3/3")]
    public void Regents_Authority_gives_a_counter_to_a_legend_or_an_enchantment_creature(string what, int counters, string later)
    {
        var game = Start(new Do("It"));
        var it = Put(game, what switch { "legend" => Hero("It"), "enchantment" => Body("It") with { Types = ["Enchantment", "Creature"] }, _ => Body("It") }, P0);
        Play(game, "Regent's Authority", "{W}");
        Assert.Equal(("4/4", counters), (PT(game, it), Counters(game, it)));
        Turn(game, P1);
        Assert.Equal(later, PT(game, it));
    }

    [Theory]
    [InlineData("Ox", "Ox")]
    [InlineData("", "Cat,Plains")]
    public void Nightsnare_takes_the_card_you_choose_or_two_of_theirs(string chosen, string discarded)
    {
        var game = Start(new Do(yes: chosen != ""), new Do("Cat|Plains"));
        if (chosen != "") Say(game, "choose", chosen);
        foreach (var name in new[] { "Ox", "Cat" }) Held(game, Body(name), P1);
        Held(game, "Plains", P1);
        Play(game, "Nightsnare", "{3}{B}");
        Assert.Equal(discarded, GraveOf(game, P1));
    }

    [Theory]
    [InlineData(true, true, true, "20:20", 0)]
    [InlineData(false, true, true, "20:18", 1)]
    [InlineData(true, false, false, "20:16", 2)]
    [InlineData(false, false, false, "20:14", 3)]
    public void Invoke_Despair_takes_a_creature_an_enchantment_and_a_planeswalker_or_life(bool creature, bool enchantment, bool walker, string lives, int drawn)
    {
        var game = Start(null, new Do("Ox"));
        if (creature) { Foe(game); Foe(game, name: "Ox"); }
        if (enchantment) Charm(game, P1);
        if (walker) Put(game, "Jace Beleren", P1);
        Stone(game, P1, "Relic"); Mine(game); Charm(game);
        Play(game, "Invoke Despair", "{1}{B}{B}{B}{B}");
        Assert.Equal((lives, drawn, creature ? "Foe,Relic" : "Relic", "Charm,Mine"), (Lives(game), Hand(game), Board(game, P1), Board(game)));
    }

    [Theory]
    [InlineData("P1", "20:18", 0, 1)]
    [InlineData("P0", "18:20", 0, 1)]
    [InlineData("Foe", "20:20", 2, 0)]
    public void Play_with_Fire_scries_when_it_hurts_a_player(string at, string lives, int hurt, int scried)
    {
        var game = Start(new Do(at));
        var foe = Foe(game, 2, 9);
        Play(game, "Play with Fire", "{R}");
        Assert.Equal((lives, hurt, scried == 1 ? "1" : "", ""), (Lives(game), Damage(game, foe), Scried(game), Scried(game, P1)));
    }

    [Fact]
    public void Play_with_Fire_doesnt_scry_when_the_damage_is_prevented()
    {
        var game = Start(new Do("P1"));
        Put(game, "Plated Pegasus", P1); Put(game, "Plated Pegasus", P1);
        Play(game, "Play with Fire", "{R}");
        Assert.Equal(("20:20", ""), (Lives(game), Scried(game)));
    }

    [Theory]
    [InlineData("Ox", "Ox", "A")]
    [InlineData("Rat", "Rat", "")]
    [InlineData("", "", "")]
    public void Specters_Shriek_exiles_a_card_and_costs_you_one_for_a_nonblack_one(string chosen, string theirs, string mine)
    {
        var game = Start(new Do("A", yes: chosen != ""));
        if (chosen != "") Say(game, "choose", chosen);
        Held(game, Body("A")); Held(game, Body("B"));
        Held(game, Body("Ox"), P1); Held(game, Body("Rat", cost: "{B}"), P1); Held(game, "Plains", P1);
        Play(game, "Specter's Shriek", "{B}");
        Assert.Equal((theirs, mine, 0), (ExileOf(game, P1), ExileOf(game), Buried(game, P1)));
    }

    [Fact]
    public void Deflecting_Palm_prevents_the_next_damage_of_a_source_and_deals_it_to_its_controller()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Play(game, "Deflecting Palm", "{R}{W}");
        Hit(game, other, P0, 1);
        Hit(game, foe, P1, 1);
        Assert.Equal("19:19", Lives(game));
        Hit(game, foe, P0, 4);
        Assert.Equal("19:15", Lives(game));
        Hit(game, foe, P0, 4);
        Assert.Equal("15:15", Lives(game));
    }

    [Theory]
    [InlineData("Lightning Bolt", "20:17")]
    [InlineData("Chain Lightning", "20:17")]
    public void Deflecting_Palm_turns_a_spell_on_the_stack(string spell, string lives)
    {
        var game = Start(new Do(spell, yes: false), new Do("P0"));
        Foe(game);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Cast(game, spell, P1, settle: false);
        Play(game, "Deflecting Palm", "{R}{W}");
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Come_Back_Wrong_gives_you_the_creature_until_your_next_end_step()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Come Back Wrong", "{2}{B}");
        Assert.Equal((Zone.Battlefield, P0, Zone.Graveyard), (In(game, foe), game.State.Object(foe).Controller, In(game, it)));
        Go(game, Step.End);
        Assert.Equal((Zone.Graveyard, "Foe"), (In(game, foe), GraveOf(game, P1)));
    }

    [Theory]
    [InlineData("indestructible")]
    [InlineData("token")]
    public void Come_Back_Wrong_gives_nothing_when_no_card_dies(string what)
    {
        var game = Start(new Do("Foe|Tok"));
        Grave(game, Body("Old"), P1);
        if (what == "token") Token(game, P1);
        else Foe(game, keywords: "Indestructible");
        Play(game, "Come Back Wrong", "{2}{B}");
        Assert.Equal(("", what == "token" ? "" : "Foe", "Old"), (Board(game), Board(game, P1), GraveOf(game, P1)));
    }

    [Fact]
    public void Come_Back_Wrong_cast_in_your_end_step_waits_for_the_next_of_yours()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Go(game, Step.End);
        Cast(game, Named("Come Back Wrong") with { Types = ["Instant"] });
        Turn(game, P1, Step.Main1, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Turn(game, P0, Step.Main1, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Secrets_of_the_Key_investigates_twice_from_the_graveyard()
    {
        var game = Start();
        var it = Play(game, "Secrets of the Key", "{U}");
        Assert.Equal((1, Zone.Graveyard), (On(game, "Clue"), In(game, it)));
        foreach (var less in TooLittle("{3}{U}")) Assert.False(For(game, it, less));
        As(game, it, "{3}{U}", "with flashback");
        Assert.Equal((3, Zone.Exile), (On(game, "Clue"), In(game, it)));
        Pay(game, Copies(game, "Clue")[0], "{2}", "draw");
        Assert.Equal((2, 1), (On(game, "Clue"), Hand(game)));
    }

    [Theory]
    [InlineData("Bear Ape", "Bear Cat", true)]
    [InlineData("Ape", "Cat", false)]
    public void Synchronized_Eviction_costs_less_beside_two_creatures_of_a_type_and_puts_a_permanent_second_from_the_top(string one, string two, bool cheap)
    {
        var game = Start(new Do("Plains|Relic"));
        Mine(game, type: one); Mine(game, type: two, name: "Ox"); Foe(game, type: "Ape"); Foe(game, type: "Ape");
        Stone(game, P1, "Relic"); Put(game, "Plains", P1);
        Deck(game, "First:1 Next:1", P1);
        var it = Held(game, "Synchronized Eviction");
        Assert.Equal((cheap, false), (For(game, it, "{2}{U}"), For(game, it, "{1}{U}")));
        As(game, it, cheap ? "{2}{U}" : "{4}{U}");
        Assert.Equal(("First,Relic,Next", "Foe,Foe,Mine,Ox,Relic"), (Tops(game, 3, P1), Offer(game)));
    }

    [Theory]
    [InlineData("creature", true)]
    [InlineData("milled", true)]
    [InlineData("artifact", false)]
    [InlineData("theirs", false)]
    [InlineData("token", false)]
    [InlineData("earlier", false)]
    public void Macabre_Reconstruction_costs_less_after_a_creature_card_went_to_your_graveyard(string what, bool cheap)
    {
        var game = Start(new Do("Rock|A|B"));
        foreach (var card in new[] { Body("A"), Body("B"), Body("C"), Thing("Rock", "{1}", "Artifact") }) Grave(game, card);
        Turn(game, P1);
        if (what == "earlier") Dies(game, Held(game, Body("D")));
        Turn(game, P0);
        if (what == "creature") Dies(game, Mine(game));
        if (what == "milled") game.MoveToZone(Top(game, Body("D")), Zone.Graveyard);
        if (what == "artifact") Dies(game, Stone(game));
        if (what == "theirs") Dies(game, Foe(game));
        if (what == "token") Dies(game, Token(game));
        var it = Held(game, "Macabre Reconstruction");
        Assert.Equal((cheap, false), (For(game, it, "{1}{B}"), For(game, it, "{B}")));
        As(game, it, cheap ? "{1}{B}" : "{3}{B}");
        Assert.Equal("A,B", HandOf(game));
    }

    [Theory]
    [InlineData("attacked", true)]
    [InlineData("quiet", false)]
    [InlineData("before", false)]
    [InlineData("walker", false)]
    public void Avenge_costs_less_after_an_attack_on_you_in_their_last_turn_and_gains_life_for_the_dead(string what, bool cheap)
    {
        var game = Start();
        var foe = Foe(game, 1, 1);
        var jace = what == "walker" ? Put(game, "Jace Beleren") : default;
        Turn(game, P1);
        if (what is "attacked" or "before") Raid(game, foe);
        if (what == "walker")
        {
            game.Emit(new StepBegan(Step.DeclareAttackers, P1));
            game.Emit(new AttackersDeclared(P1, [foe], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(foe, TargetRef.Of(jace))));
            game.Emit(new CombatEnded());
        }
        Turn(game, P0);
        if (what == "before") { Turn(game, P1); Turn(game, P0); }
        Mine(game); Mine(game, keywords: "Indestructible", name: "Rock");
        var life = Life(game);
        var it = Held(game, "Avenge");
        Assert.Equal((cheap, false), (For(game, it, "{2}{W}{W}"), For(game, it, "{1}{W}{W}")));
        As(game, it, cheap ? "{2}{W}{W}" : "{4}{W}{W}");
        Assert.Equal((2, "", "Rock"), (Life(game) - life, Board(game, P1), Board(game).Replace("Jace Beleren,", "")));
    }

    [Theory]
    [InlineData("mine", true)]
    [InlineData("theirs", false)]
    [InlineData("none", false)]
    public void Wilt_in_the_Heat_costs_less_after_a_card_left_your_graveyard_and_exiles_what_it_kills(string what, bool cheap)
    {
        var game = Start(new Do("Foe"));
        if (what != "none") game.MoveToZone(Grave(game, Body("Ox"), what == "mine" ? P0 : P1), Zone.Exile);
        var foe = Foe(game, 2, 6);
        var it = Held(game, "Wilt in the Heat");
        Assert.Equal((cheap, false), (For(game, it, "{R}{W}"), For(game, it, "{R}") || For(game, it, "{2}{R}")));
        As(game, it, cheap ? "{R}{W}" : "{2}{R}{W}");
        Assert.Equal(5, Damage(game, foe));
        Hit(game, foe, foe, 1);
        Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void Closing_Statement_costs_less_in_your_end_step(int whose, bool cheap)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Held(game, "Closing Statement");
        Assert.False(For(game, it, "{1}{W}{B}"));
        game.Emit(new TurnBegan(2, new PlayerId(whose)));
        game.Emit(new StepBegan(Step.End, new PlayerId(whose)));
        Assert.Equal((cheap, false), (For(game, it, "{1}{W}{B}"), For(game, it, "{W}{B}")));
        As(game, it, cheap ? "{1}{W}{B}" : "{3}{W}{B}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, foe), Counters(game, mine)));
    }

    [Fact]
    public void Closing_Statement_destroys_a_planeswalker_and_the_counter_is_optional()
    {
        var game = Start(new Do("Jace Beleren"));
        var jace = Put(game, "Jace Beleren", P1);
        Play(game, "Closing Statement", "{3}{W}{B}");
        Assert.Equal(Zone.Graveyard, In(game, jace));
    }

    [Theory]
    [InlineData("Stone Rain", "Forest", true)]
    [InlineData("Stone Rain", "Plains", false)]
    [InlineData("Divination", "", false)]
    public void Teferis_Response_counters_a_spell_aimed_at_your_land_and_draws_two(string spell, string at, bool can)
    {
        var game = Start(null, new Do(at));
        var land = Put(game, "Forest");
        game.Emit(new Tapped(land));
        Put(game, "Plains", P1);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        var theirs = Cast(game, spell, P1, settle: false);
        var it = Held(game, "Teferi's Response");
        Assert.Equal(can, For(game, it, "{1}{U}"));
        if (!can) return;
        foreach (var less in TooLittle("{1}{U}")) Assert.False(For(game, it, less));
        As(game, it, "{1}{U}");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, 2), (In(game, theirs), In(game, land), Hand(game)));
    }

    [Theory]
    [InlineData("Forest", 1)]
    [InlineData("Foe", 0)]
    public void Teferis_Response_counters_an_ability_and_destroys_its_source(string at, int can)
    {
        var game = Start(null, new Do(at));
        Foe(game);
        var land = Put(game, "Forest");
        var icy = Put(game, "Icy Manipulator", P1);
        Mana(game, 4, P1);
        game.Take(Abilities(game, icy, P1).Single(), P1);
        var it = Held(game, "Teferi's Response");
        Pool(game, "{U}{U}");
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(can == 1, For(game, it, "{1}{U}"));
        if (can == 0) return;
        As(game, it, "{1}{U}");
        Assert.Equal((Zone.Graveyard, false, 2), (In(game, icy), Tapped(game, land), Hand(game)));
    }

    [Theory]
    [InlineData("Serra Angel", "Battlefield")]
    [InlineData("Icy Manipulator", "Battlefield")]
    [InlineData("Divination", "Graveyard")]
    [InlineData("Pacifism", "Graveyard")]
    public void Desertion_gives_you_the_artifact_or_creature_it_counters(string spell, string zone)
    {
        var game = Start(null, new Do("Mine"));
        Mine(game);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        var theirs = Cast(game, spell, P1, settle: false);
        Play(game, "Desertion", "{3}{U}{U}");
        Assert.Equal((zone, zone == "Battlefield" ? P0 : P1, 0), (In(game, theirs).ToString(), game.State.Object(theirs).Controller, Hand(game, P1)));
    }

    [Fact]
    public void Desertion_doesnt_take_a_spell_that_cant_be_countered()
    {
        var game = Start();
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        var theirs = Cast(game, "Carnage Tyrant", P1, settle: false);
        Play(game, "Desertion", "{3}{U}{U}");
        Assert.Equal((Zone.Battlefield, P1), (In(game, theirs), game.State.Object(theirs).Controller));
    }

    [Theory]
    [InlineData(true, "{U}", null, true)]
    [InlineData(false, "{U}", null, false)]
    [InlineData(false, "{1}{U}{U}", "with cleave", true)]
    public void Wash_Away_counters_a_spell_not_cast_from_hand_or_any_for_its_cleave_cost(bool graveyard, string mana, string way, bool can)
    {
        var game = Start();
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        var theirs = graveyard ? Grave(game, "Think Twice", P1) : Held(game, "Think Twice", P1);
        As(game, theirs, graveyard ? "{2}{U}" : "{1}{U}", by: P1, settle: false);
        var it = Held(game, "Wash Away");
        Assert.Equal(can, For(game, it, mana, way));
        if (!can) return;
        foreach (var less in TooLittle(mana)) Assert.False(For(game, it, less, way));
        As(game, it, mana, way);
        Assert.Equal((0, graveyard ? Zone.Exile : Zone.Graveyard), (Hand(game, P1), In(game, theirs)));
    }

    [Fact]
    public void Elephant_Resurgence_gives_each_player_an_elephant_as_big_as_their_dead_creatures()
    {
        var game = Start();
        Grave(game, Bear); Grave(game, Bear); Grave(game, Thing("Rock", "{1}", "Artifact"));
        foreach (var _ in new int[3]) Grave(game, Bear, P1);
        Play(game, "Elephant Resurgence", "{1}{G}");
        Assert.Equal(("2/2 Green Creature Elephant", "3/3 Green Creature Elephant"), (Made(game), Made(game, P1)));
        Grave(game, Bear);
        Assert.Equal(("3/3 Green Creature Elephant", "3/3 Green Creature Elephant"), (Made(game), Made(game, P1)));
        Give(game, Tokens(game).Single().Id, P1);
        Assert.Equal("3/3 Green Creature Elephant, 3/3 Green Creature Elephant", Made(game, P1));
    }

    [Fact]
    public void Elephant_Resurgence_gives_nothing_lasting_to_a_player_without_dead_creatures()
    {
        var game = Start();
        Grave(game, Bear, P1);
        Play(game, "Elephant Resurgence", "{1}{G}");
        Assert.Equal(("", "1/1 Green Creature Elephant"), (Made(game), Made(game, P1)));
    }

    [Fact]
    public void Croaking_Counterpart_copies_a_nonfrog_creature_as_a_small_green_frog_and_flashes_back()
    {
        var game = Start(new Do("Frog|Serra Angel"));
        Foe(game, type: "Frog", name: "Frog"); Put(game, "Serra Angel", P1); Mine(game);
        var it = Play(game, "Croaking Counterpart", "{1}{G}{U}");
        Assert.Equal(("1/1 Green Creature Frog", 1, "Mine,Serra Angel"), (Made(game), On(game, "Serra Angel"), Offer(game)));
        Assert.Equal("Flying,Vigilance", Kw(game, Tokens(game).Single().Id));
        foreach (var less in TooLittle("{3}{G}{U}")) Assert.False(For(game, it, less));
        As(game, it, "{3}{G}{U}", "with flashback");
        Assert.Equal((2, Zone.Exile), (On(game, "Serra Angel"), In(game, it)));
    }

    [Fact]
    public void Flash_Foliage_blocks_an_attacker_with_a_saproling_after_blocks()
    {
        var game = Start(new Do("Idle|Foe"));
        var (foe, other) = (Foe(game, 3, 3, keywords: "Flying"), Foe(game, 2, 2, "Other"));
        Foe(game, name: "Idle");
        Turn(game, P1);
        var it = Held(game, "Flash Foliage");
        Assert.False(For(game, it, "{2}{G}"));
        Declare(game, foe, other);
        Assert.False(For(game, it, "{2}{G}"));
        Blocks(game);
        foreach (var less in TooLittle("{2}{G}")) Assert.False(For(game, it, less));
        As(game, it, "{2}{G}");
        Assert.Equal(("1/1 Green Creature Saproling", 1, "Foe,Other"), (Made(game), Hand(game), Offer(game)));
        var token = Tokens(game).Single();
        Assert.Equal(foe, token.Blocking);
        Strike(game);
        Assert.Equal(("18:20", 1, 0), (Lives(game), Damage(game, foe), Tokens(game).Count));
    }

    [Fact]
    public void Flash_Foliage_needs_a_creature_attacking_you()
    {
        var game = Start();
        var mine = Mine(game);
        var it = Held(game, "Flash Foliage");
        Declare(game, mine);
        Blocks(game);
        Assert.False(For(game, it, "{2}{G}"));
    }

    [Theory]
    [InlineData("{4}{G}{U}", 2)]
    [InlineData("{2}{G}{U}", 1)]
    public void Aggressive_Biomancy_makes_x_copies_that_each_fight_as_they_enter(string mana, int count)
    {
        var game = Start(new Do("Foe|Ox"));
        var (ox, foe) = (Mine(game, 2, 5, "Ox", keywords: "Trample"), Foe(game, 1, 9));
        Foe(game, name: "Other");
        As(game, "Aggressive Biomancy", mana);
        Assert.Equal((count, 2 * count, 0), (Tokens(game).Count, Damage(game, foe), Damage(game, ox)));
        Assert.All(Tokens(game), x => Assert.Equal(("2/5 Trample", 1), (Is(game, x.Id), x.Damage)));
        Assert.Equal("Foe,Other", Offer(game));
    }

    [Theory]
    [InlineData(3, 4, 4)]
    [InlineData(5, 1, 5)]
    public void Impact_Resonance_divides_the_greatest_damage_of_the_turn(int first, int second, int total)
    {
        var game = Start(new Do("A|B"));
        var (a, b, mine) = (Foe(game, 1, 9, "A"), Foe(game, 1, 9, "B"), Mine(game, 1, 20));
        Hit(game, a, P1, first); Hit(game, b, mine, second); Hit(game, b, P0, 1);
        Play(game, "Impact Resonance", "{1}{R}");
        Assert.Equal((total, true), (Damage(game, a) + Damage(game, b), Damage(game, a) > 0 && Damage(game, b) > 0));
        Turn(game, P1);
        Turn(game, P0);
        Say(game, "target", "A");
        if (For(game, Held(game, "Impact Resonance"), "{1}{R}")) Cast(game, "Impact Resonance");
        Assert.Equal(0, Damage(game, a));
    }

    [Theory]
    [InlineData("Mine|Ox|Ram|Cat|Foe", 2 + 3 + 4)]
    [InlineData("Ram|Foe", 4)]
    [InlineData("Ox|Foe", 3)]
    public void Graceful_Takedown_lets_enchanted_creatures_and_one_other_deal_their_power(string wants, int hurt)
    {
        var game = Start(new Do(wants, few: true));
        foreach (var it in new[] { Mine(game, 2, 2), Mine(game, 3, 3, "Ox") }) Wear(game, "Pacifism", it, P1);
        var (ram, cat, foe) = (Mine(game, 4, 4, "Ram"), Mine(game, 1, 1, "Cat"), Foe(game, 5, 20));
        Play(game, "Graceful Takedown", "{1}{G}");
        Assert.Equal((hurt, 0, 0), (Damage(game, foe), Damage(game, ram), Damage(game, cat)));
        Assert.Contains(Of(game).Offers, x => x.Names == "Mine,Ox");
    }

    [Theory]
    [InlineData("{2}{R}", null, "2,0,0,0")]
    [InlineData("{4}{R}{R}", "with overload", "2,2,0,0")]
    public void Street_Spasm_burns_one_or_each_creature_without_flying_you_dont_control(string mana, string way, string hurt)
    {
        var game = Start(new Do("Mine|Bird|Foe"));
        ObjectId[] all = [Foe(game, 1, 9), Foe(game, 1, 9, "Ox"), Foe(game, 1, 9, "Bird", keywords: "Flying"), Mine(game, 1, 9)];
        As(game, "Street Spasm", mana, way ?? "front");
        Assert.Equal(hurt, string.Join(",", all.Select(x => Damage(game, x))));
        if (way is null) Assert.Equal("Foe,Ox", Offer(game));
    }

    [Fact]
    public void Repeated_Reverberation_copies_the_next_instant_or_sorcery_twice()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Cast(game, "Shock");
        Play(game, "Repeated Reverberation", "{2}{R}{R}");
        As(game, Body("Ox"), "{1}{G}");
        Cast(game, "Shock", P1);
        Cast(game, "Shock");
        Assert.Equal(("18:12", 1), (Lives(game), On(game, "Ox")));
        Cast(game, "Shock");
        Assert.Equal(10, Life(game, P1));
    }

    [Fact]
    public void Repeated_Reverberation_lets_you_choose_new_targets()
    {
        var game = Start(new Do("P1|Foe"));
        var foe = Foe(game, 1, 9);
        Play(game, "Repeated Reverberation", "{2}{R}{R}");
        Of(game).Fresh = true;
        Say(game, "target", "P1|Foe");
        Cast(game, "Lightning Bolt");
        Assert.True(Damage(game, foe) > 0);
        Assert.Equal(9, Damage(game, foe) + 20 - Life(game, P1));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Repeated_Reverberation_copies_a_loyalty_ability_but_only_this_turn(bool late)
    {
        var game = Start();
        var jace = Put(game, "Jace Beleren");
        Play(game, "Repeated Reverberation", "{2}{R}{R}");
        if (late) { Turn(game, P1); Turn(game, P0); }
        var loyalty = Loyalty(game, jace);
        Loyal(game, jace, "[+2]");
        Assert.Equal((late ? 1 : 3, late ? 1 : 3, loyalty + 2), (Hand(game), Hand(game, P1), Loyalty(game, jace)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Arcane_Denial_counters_a_spell_and_lets_both_draw_in_the_next_upkeep(int count)
    {
        var game = Start(null, new Do(number: count));
        Turn(game, P1);
        var theirs = Cast(game, "Serra Angel", P1, settle: false);
        Play(game, "Arcane Denial", "{1}{U}");
        Assert.Equal((Zone.Graveyard, 0, 0), (In(game, theirs), Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, count), (Hand(game), Hand(game, P1)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((1, count), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Spore_Cloud_taps_blockers_prevents_combat_damage_and_keeps_both_sides_tapped()
    {
        var game = Start();
        var (mine, blocker, idle, tired) = (Mine(game, 5, 5), Foe(game), Foe(game, name: "Idle"), Foe(game, name: "Tired"));
        game.Emit(new Tapped(tired));
        Declare(game, mine);
        Blocks(game, (blocker, mine));
        Play(game, "Spore Cloud", "{1}{G}{G}");
        Assert.Equal("TTUT", Turned(game, mine, blocker, idle, tired));
        Strike(game);
        Assert.Equal((0, 0, "20:20"), (Damage(game, mine), Damage(game, blocker), Lives(game)));
        Turn(game, P1, Step.Untap);
        Assert.Equal("TTUU", Turned(game, mine, blocker, idle, tired));
        Turn(game, P0, Step.Untap);
        Assert.Equal("T", Turned(game, mine));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal("UU", Turned(game, mine, blocker));
    }

    [Fact]
    public void Shadows_Verdict_exiles_cheap_creatures_and_planeswalkers_from_battlefield_and_graveyards()
    {
        var game = Start();
        ObjectId[] gone = [Mine(game, cost: "{2}{G}"), Foe(game), Put(game, "Jace Beleren", P1), Grave(game, Body("A", cost: "{2}{G}")), Grave(game, "Jace Beleren", P1)];
        ObjectId[] kept = [Foe(game, cost: "{3}{G}"), Stone(game), Grave(game, Body("B", cost: "{3}{G}")), Grave(game, Thing("Rock", "{1}", "Artifact"), P1), Held(game, Bear)];
        Play(game, "Shadows' Verdict", "{3}{B}{B}");
        Assert.Equal(("Exile,Exile,Exile,Exile,Exile", "Battlefield,Battlefield,Graveyard,Graveyard,Hand"), (Zones(game, gone), Zones(game, kept)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Topple_exiles_a_creature_with_the_greatest_power_only(bool outgrown)
    {
        var game = Start(new Do("Foe|Ox"));
        Foe(game);
        var (ox, tie) = (Foe(game, 4, 4, "Ox"), Mine(game, 4, 1, "Tie"));
        Play(game, "Topple", "{2}{W}", settle: false);
        Assert.Equal("Ox,Tie", Offer(game));
        if (outgrown) Count(game, tie, "+1/+1", 1);
        else Settle(game);
        Settle(game);
        Assert.Equal(outgrown ? Zone.Battlefield : Zone.Exile, In(game, ox));
    }

    [Fact]
    public void Declaration_in_Stone_exiles_all_of_a_name_and_its_controller_investigates_for_the_nontoken_ones()
    {
        var game = Start(new Do("Foe"));
        Foe(game); Foe(game, keywords: "Hexproof"); Token(game, P1, "Foe"); Foe(game, name: "Ox"); Put(game, Body("Foe"), P0);
        Play(game, "Declaration in Stone", "{1}{W}");
        Assert.Equal(("Clue,Clue,Ox", "Foe", 2), (Board(game, P1), Board(game), game.State.Player(P1).Exile.Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Barroom_Brawl_makes_two_fight_and_lets_the_opponent_copy_it(bool copies)
    {
        var game = Start(new Do("Mine|Foe", yes: false), new Do("Ox|Ram", yes: copies));
        var (mine, ram, foe, ox) = (Mine(game, 1, 9), Mine(game, 2, 9, "Ram"), Foe(game, 3, 9), Foe(game, 4, 9, "Ox"));
        Play(game, "Barroom Brawl", "{1}{G}");
        Assert.Equal(copies ? "3,4,1,2" : "3,0,1,0", string.Join(",", new[] { mine, ram, foe, ox }.Select(x => Damage(game, x))));
    }

    [Fact]
    public void Kindred_Charge_copies_your_creatures_of_a_type_with_haste_until_the_end_step()
    {
        var game = Start();
        Of(game).Words = ["Goblin"];
        Mine(game, 1, 1, "Gob", "Goblin"); Mine(game, 3, 3, "Chief", "Goblin Bear"); Mine(game, 2, 2, "Ox", "Bear"); Foe(game, type: "Goblin");
        Play(game, "Kindred Charge", "{4}{R}{R}");
        Assert.Equal((2, 2, 1, 2), (On(game, "Gob"), On(game, "Chief"), On(game, "Ox"), Tokens(game).Count));
        Assert.All(Tokens(game), x => Assert.Equal("Haste", Kw(game, x.Id)));
        Go(game, Step.End);
        Assert.Equal((0, 3), (Tokens(game).Count, Board(game).Split(',').Length));
    }

    [Fact]
    public void Inspiring_Call_draws_for_and_protects_your_creatures_with_counters()
    {
        var game = Start();
        var (one, two, bare, foe) = (Mine(game), Mine(game), Mine(game), Foe(game));
        Count(game, one, "+1/+1", 1); Count(game, two, "+1/+1", 3); Count(game, foe, "+1/+1", 1);
        Play(game, "Inspiring Call", "{2}{G}");
        Assert.Equal((2, "3/3 Indestructible; 5/5 Indestructible; 2/2; 3/3"), (Hand(game), Is(game, one, two, bare, foe)));
        Count(game, bare, "+1/+1", 1); Count(game, one, "+1/+1", -1);
        Assert.Equal("2/2 Indestructible; 3/3", Is(game, one, bare));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, one));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Body_Count_draws_for_creatures_that_died_under_your_control_this_turn(bool hurt)
    {
        var game = Start();
        Dies(game, Mine(game));
        Turn(game, P0);
        var lent = Put(game, Body("Lent"), P1);
        Give(game, lent, P0);
        foreach (var id in new[] { Mine(game), Token(game), lent, Foe(game), Stone(game) }) Dies(game, id);
        game.MoveToZone(Mine(game), Zone.Exile);
        if (hurt) Gain(game, -1, P1);
        else Gain(game, -1);
        var it = Held(game, "Body Count");
        Assert.Equal((hurt, false), (For(game, it, "{B}", "with spectacle"), For(game, it, "{1}", "with spectacle")));
        As(game, it, hurt ? "{B}" : "{2}{B}", hurt ? "with spectacle" : "front");
        Assert.Equal(3, Hand(game));
    }

    [Fact]
    public void Inkshield_prevents_combat_damage_to_you_and_makes_an_inkling_for_each()
    {
        var game = Start();
        var (foe, ox, ram) = (Foe(game, 3, 3), Foe(game, 2, 2, "Ox"), Foe(game, 4, 4, "Ram"));
        var mine = Mine(game, 1, 9);
        Turn(game, P1);
        Declare(game, foe, ox, ram);
        Play(game, "Inkshield", "{3}{W}{B}");
        Blocks(game, (mine, ram));
        Strike(game);
        Assert.Equal(("20:20", 4, 5), (Lives(game), Damage(game, mine), Tokens(game).Count));
        Assert.All(Tokens(game), x => Assert.Equal(("2/1 White Black Creature Inkling", "Flying"), (Looks(game, x.Id), Kw(game, x.Id))));
        Hit(game, foe, P0, 1, false);
        Assert.Equal(("19:20", 5), (Lives(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData("{3}{G}", 23)]
    [InlineData("{4}{G}{G}", 26)]
    [InlineData("{5}{G}{G}{G}", 29)]
    public void Taste_of_Paradise_gains_three_more_for_each_time_its_cost_was_paid(string mana, int life)
    {
        var game = Start();
        foreach (var less in TooLittle("{3}{G}")) Assert.False(For(game, Held(game, "Taste of Paradise"), less));
        As(game, "Taste of Paradise", mana);
        Assert.Equal($"{life}:20", Lives(game));
    }

    [Fact]
    public void Lyev_Decree_detains_two_creatures_until_your_next_turn()
    {
        var game = Start(new Do("Mine|Prodigal Sorcerer|Foe"));
        var (mage, foe, free, mine) = (Put(game, "Prodigal Sorcerer", P1), Foe(game), Foe(game, name: "Free"), Mine(game));
        Play(game, "Lyev Decree", "{1}{W}");
        Assert.Equal("Foe,Free,Prodigal Sorcerer", Offer(game));
        Assert.False(Offered(game, mage, by: P1));
        Declare(game, mine);
        Assert.Equal("Free", Blocks(game, (foe, mine), (mage, mine), (free, mine)));
        Turn(game, P1);
        Assert.Equal(("Free", false), (Declare(game, foe, mage, free), Offered(game, mage, by: P1)));
        Turn(game, P0);
        Assert.True(Offered(game, mage, by: P1));
        Turn(game, P1);
        Assert.Equal("Foe", Declare(game, foe));
    }

    [Fact]
    public void Galvanic_Relay_exiles_a_card_for_your_next_turn_and_storms()
    {
        var game = Start();
        Spell(game, "{1}");
        Spell(game, "{1}", by: P1);
        var (ox, cat, kept) = (Top(game, Creature("Ox", cost: "{1}")), Top(game, Creature("Cat", cost: "{1}")), Top(game, Creature("Cow", cost: "{1}")));
        Play(game, "Galvanic Relay", "{2}{R}");
        Assert.Equal(("Exile,Exile,Exile", false), (Zones(game, ox, cat, kept), Playable(game, ox, "{1}")));
        Turn(game, P1);
        Assert.False(Playable(game, ox, "{1}"));
        Turn(game, P0);
        Assert.Equal((false, true, true), (Playable(game, ox, ""), Playable(game, ox, "{1}"), Playable(game, cat, "{1}")));
        As(game, ox, "{1}");
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((Zone.Battlefield, false), (In(game, ox), Playable(game, cat, "{1}")));
    }

    [Fact]
    public void Galvanic_Relay_lets_you_play_a_land()
    {
        var game = Start();
        var island = Top(game, "Island");
        Play(game, "Galvanic Relay", "{2}{R}");
        Assert.False(Playable(game, island));
        Turn(game, P1);
        Turn(game, P0);
        Land(game, island);
        Assert.Equal(Zone.Battlefield, In(game, island));
    }

    [Fact]
    public void Shackles_of_Treachery_borrows_a_creature_that_destroys_equipment_on_it_as_it_deals_damage()
    {
        var game = Start(new Do("Foe|Bonesplitter|Short Sword"));
        var foe = Foe(game);
        game.Emit(new Tapped(foe));
        var (axe, sword) = (Put(game, "Bonesplitter", P1), Put(game, "Short Sword", P1));
        game.Emit(new Attached(axe, foe)); game.Emit(new Attached(sword, foe));
        var loose = Put(game, "Bonesplitter", P1);
        Play(game, "Shackles of Treachery", "{2}{R}");
        Assert.Equal((P0, "U", true), (game.State.Object(foe).Controller, Turned(game, foe), Has(game, foe, "Haste")));
        Raid(game, foe);
        Assert.Equal(("20:15", "Graveyard,Battlefield,Battlefield"), (Lives(game), Zones(game, axe, sword, loose)));
        Turn(game, P1);
        Assert.Equal(P1, game.State.Object(foe).Controller);
        Hit(game, foe, P0, 1);
        Assert.Equal(Zone.Battlefield, In(game, sword));
    }

    [Fact]
    public void Hellish_Rebuke_punishes_permanents_that_damage_you_this_turn()
    {
        var game = Start();
        var (foe, idle, relic, mine) = (Foe(game), Foe(game, name: "Idle"), Stone(game, P1, "Relic"), Mine(game));
        Play(game, "Hellish Rebuke", "{2}{B}");
        var late = Foe(game, name: "Late");
        Hit(game, foe, mine, 1); Hit(game, mine, P0, 1); Hit(game, late, P0, 1);
        Assert.Equal(("18:20", "Foe,Idle,Late,Relic"), (Lives(game), Board(game, P1)));
        Hit(game, foe, P0, 2); Hit(game, relic, P0, 1, false);
        Assert.Equal(("15:16", "Idle,Late", "Foe,Relic"), (Lives(game), Board(game, P1), GraveOf(game, P1)));
        Turn(game, P1);
        Hit(game, idle, P0, 1);
        Assert.Equal(("14:16", "Idle,Late"), (Lives(game), Board(game, P1)));
    }

    [Fact]
    public void Stolen_Goods_exiles_to_a_nonland_card_that_you_may_cast_free_this_turn()
    {
        var game = Start(new Do("P1"));
        Deck(game, "Island Island Ox:7 Cat:1", P1);
        Play(game, "Stolen Goods", "{3}{U}");
        var ox = Id(game, "Ox");
        Assert.Equal(("Island,Island,Ox", "Cat"), (ExileOf(game, P1), Tops(game, 1, P1)));
        Assert.Equal((true, false), (Playable(game, ox), Playable(game, Id(game, "Island"))));
        var free = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ox);
        game.Take(free, P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, P0), (In(game, ox), game.State.Object(ox).Controller));
    }

    [Fact]
    public void Stolen_Goods_ends_with_the_turn()
    {
        var game = Start(new Do("P1"));
        Deck(game, "Ox:0", P1);
        Play(game, "Stolen Goods", "{3}{U}");
        var ox = Id(game, "Ox");
        Assert.True(Playable(game, ox));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, ox));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Sins_of_the_Past_lets_you_cast_a_spell_from_your_graveyard_free_and_exiles_it(bool countered)
    {
        var game = Start(new Do("Lava Axe|P1"));
        var (axe, other) = (Grave(game, "Lava Axe"), Grave(game, "Shock"));
        Grave(game, Bear); Grave(game, "Shock", P1);
        var it = Play(game, "Sins of the Past", "{4}{B}{B}");
        Assert.Equal((Zone.Exile, Zone.Graveyard, "Lava Axe,Shock"), (In(game, it), In(game, axe), Offer(game)));
        Assert.Equal((true, false), (For(game, axe, ""), For(game, other, "{R}")));
        As(game, axe, "", settle: false);
        if (countered) Cast(game, "Cancel", P1);
        Settle(game);
        Assert.Equal((Zone.Exile, countered ? "20:20" : "20:15"), (In(game, axe), Lives(game)));
        Assert.False(For(game, axe, ""));
    }

    [Fact]
    public void Sins_of_the_Past_ends_with_the_turn()
    {
        var game = Start(new Do("Shock|P1"));
        var shock = Grave(game, "Shock");
        Play(game, "Sins of the Past", "{4}{B}{B}");
        Turn(game, P1);
        Assert.False(For(game, shock, ""));
    }

    [Theory]
    [InlineData("Foe|Ram", "3/3 3/3 1/1")]
    [InlineData("", "5/5 1/1 1/1")]
    public void Phantasmal_Form_makes_up_to_two_creatures_blue_flying_illusions(string wants, string sizes)
    {
        var game = Start();
        Say(game, "target", wants);
        ObjectId[] all = [Foe(game, 5, 5), Mine(game, 1, 1, "Ram"), Mine(game, 1, 1, "Ox")];
        Play(game, "Phantasmal Form", "{2}{U}");
        Assert.Equal((sizes, 1), (PTs(game, all), Hand(game)));
        if (wants == "") return;
        Assert.Equal(("3/3 Blue Green Creature Bear Illusion", "Flying"), (Looks(game, all[0]), Kw(game, all[0])));
        Turn(game, P1);
        Assert.Equal("5/5 Green Creature Bear", Looks(game, all[0]));
    }

    [Fact]
    public void Frantic_Firebolt_counts_instants_sorceries_and_adventures()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 1, 9);
        Grave(game, "Shock"); Grave(game, "Divination"); Grave(game, "Brazen Borrower // Petty Theft"); Grave(game, Bear); Grave(game, "Shock", P1);
        Play(game, "Frantic Firebolt", "{2}{R}");
        Assert.Equal(5, Damage(game, foe));
    }

    [Theory]
    [InlineData("Serra Angel", 5, "Graveyard")]
    [InlineData("Carnage Tyrant", 6, "Battlefield")]
    public void Spell_Swindle_makes_as_many_treasures_as_the_spells_mana_value(string spell, int treasures, string zone)
    {
        var game = Start();
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        var theirs = Cast(game, spell, P1, settle: false);
        Play(game, "Spell Swindle", "{3}{U}{U}");
        Assert.Equal((treasures, zone), (On(game, "Treasure"), In(game, theirs).ToString()));
    }

    [Fact]
    public void Spell_Swindle_counts_the_chosen_x()
    {
        var game = Start();
        As(game, "Torment of Hailfire", "{4}{B}{B}", by: P0, settle: false);
        Cast(game, "Spell Swindle", P1);
        Assert.Equal((6, "20:20"), (On(game, "Treasure", P1), Lives(game)));
    }

    [Theory]
    [InlineData(3, 0, 3, "20:19")]
    [InlineData(9, 0, 4, "20:20")]
    [InlineData(3, 2, 3, "20:17")]
    public void Gandalfs_Sanction_deals_the_excess_to_the_creatures_controller(int toughness, int already, int hurt, string lives)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 1, toughness);
        if (already > 0) Hit(game, foe, foe, already);
        foreach (var card in new[] { "Shock", "Shock", "Divination", "Lava Axe" }) Grave(game, card);
        Grave(game, Bear); Grave(game, "Shock", P1);
        Play(game, "Gandalf's Sanction", "{1}{U}{R}");
        Assert.Equal(lives, Lives(game));
        if (toughness == 9) Assert.Equal(hurt, Damage(game, foe));
        else Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Klothyss_Design_strengthens_your_creatures_by_your_devotion_to_green()
    {
        var game = Start();
        var (mine, ox, foe) = (Mine(game, cost: "{G}{G}"), Mine(game, cost: "{G/W}{1}{W}"), Foe(game, cost: "{G}{G}{G}"));
        Charm(game, cost: "{1}{G}");
        Play(game, "Klothys's Design", "{5}{G}");
        var late = Mine(game);
        Assert.Equal("6/6 6/6 2/2 2/2", PTs(game, mine, ox, foe, late));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void New_Frontiers_lets_each_player_search_for_x_basic_lands(bool theirs, int found)
    {
        var game = Start(null, new Do(yes: theirs));
        Shelve(game, "Tropical Island");
        As(game, "New Frontiers", "{2}{G}");
        Assert.Equal((2, found, 0), (On(game, "Forest"), On(game, "Plains", P1), On(game, "Tropical Island")));
        Assert.All(game.State.Battlefield, x => Assert.True(x.Tapped));
        Assert.Equal((true, theirs), (Shuffled(game), Shuffled(game, P1)));
    }

    [Theory]
    [InlineData("Ox", "Ox")]
    [InlineData("Island", "Island")]
    [InlineData("", "")]
    public void Mitotic_Manipulation_puts_a_card_with_the_name_of_a_permanent_onto_the_battlefield(string chosen, string put)
    {
        var game = Start();
        Say(game, "", chosen == "" ? "no" : chosen);
        Foe(game, name: "Ox"); Put(game, "Island", P1);
        Deck(game, "Ox:2 Ox:2 Island Cat:1 Cow:1 Dog:1 Elk:1 Ox:2");
        Play(game, "Mitotic Manipulation", "{1}{U}{U}");
        Assert.Equal((put, "Ox", put == "" ? 7 : 6), (Board(game), Tops(game, 1), Library(game) - 41));
        if (chosen != "") Assert.Contains(Of(game).Offers, x => x.Names == "Island,Ox,Ox");
        Assert.Contains("Cat", Bottoms(game, 7));
    }

    [Fact]
    public void Inside_Information_lets_you_play_their_top_cards_this_turn_for_life()
    {
        var game = Start();
        Deck(game, "Ox:3 Island Cat:1", P1);
        As(game, "Inside Information", "{2}{B}{B}");
        var (ox, island, cat) = (Id(game, "Ox"), Id(game, "Island"), Id(game, "Cat"));
        Assert.Equal(("Exile,Exile,Library", true), (Zones(game, ox, island, cat), Playable(game, island)));
        Land(game, island);
        Assert.Equal("20:20", Lives(game));
        As(game, ox, "");
        Assert.Equal(("17:20", "Island,Ox"), (Lives(game), Board(game)));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Inside_Information_needs_the_life_and_ends_with_the_turn(int life, bool can)
    {
        var game = Start();
        Deck(game, "Ox:3", P1);
        As(game, "Inside Information", "{1}{B}{B}");
        var ox = Id(game, "Ox");
        Gain(game, life - 20);
        Assert.Equal((can, can), (For(game, ox, ""), For(game, ox, "{3}")));
        Gain(game, 20);
        Turn(game, P1);
        Assert.False(For(game, ox, ""));
    }

    [Fact]
    public void Find_returns_two_creature_cards()
    {
        var game = Start(new Do("Rock|Theirs|A|B"));
        foreach (var card in new[] { Body("A"), Body("B"), Body("C"), Thing("Rock", "{1}", "Artifact") }) Grave(game, card);
        Grave(game, Body("Theirs"), P1);
        As(game, "Find // Finality", "{B}{G}", "front");
        Assert.Equal(("A,B", "A,B,C"), (HandOf(game), Offer(game)));
    }

    [Theory]
    [InlineData("Ox", "3/3", 2)]
    [InlineData("", "1/1", 0)]
    public void Finality_may_save_a_creature_with_two_counters_from_minus_four(string chosen, string now, int counters)
    {
        var game = Start(new Do(chosen, yes: chosen != "", few: true));
        var (ox, mine, foe, big) = (Mine(game, 5, 5, "Ox"), Mine(game, 4, 4), Foe(game, 4, 4), Foe(game, 6, 6, "Big"));
        var card = Held(game, "Find // Finality");
        foreach (var less in TooLittle("{4}{B}{G}")) Assert.False(For(game, card, less, "back"));
        As(game, card, "{4}{B}{G}", "back");
        Assert.Equal((now, counters, "2/2", "Graveyard,Graveyard"), (PT(game, ox), Counters(game, ox), PT(game, big), Zones(game, mine, foe)));
        Turn(game, P1);
        Assert.Equal(chosen == "" ? "5/5" : "7/7", PT(game, ox));
    }

    [Theory]
    [InlineData(2, true, "7/7 Green Creature Giant", 0)]
    [InlineData(2, false, "", 5)]
    [InlineData(1, true, "", 4)]
    [InlineData(3, true, "7/7 Green Creature Giant", 1)]
    public void Giant_Opportunity_makes_a_giant_of_two_foods_or_three_foods(int foods, bool yes, string giant, int left)
    {
        var game = Start(new Do(yes: yes));
        for (var i = 0; i < foods; i++) Put(game, Food(), P0);
        Put(game, Food(), P1);
        Play(game, "Giant Opportunity", "{2}{G}");
        Assert.Equal((giant, left), (string.Join(", ", Tokens(game).Where(x => x.Card.Types.Contains("Creature")).Select(x => Looks(game, x.Id))), game.State.Battlefield.Count(x => x.Controller == P0 && Now(game, x.Id).Subtypes.Contains("Food"))));
        if (foods != 2 || yes) return;
        Pay(game, Copies(game, "Food")[0], "{2}{T}", "life");
        Assert.Equal("23:20", Lives(game));
    }

    [Fact]
    public void Shadow_of_the_Enemy_exiles_a_players_dead_creatures_for_you_to_cast_with_any_mana()
    {
        var game = Start(new Do("P1"));
        var (ox, cat, rock) = (Grave(game, Body("Ox", cost: "{1}{G}"), P1), Grave(game, Body("Cat", cost: "{W}{W}"), P1), Grave(game, Thing("Rock", "{1}", "Artifact"), P1));
        var mine = Grave(game, Body("Mine"));
        Play(game, "Shadow of the Enemy", "{3}{B}{B}{B}");
        Assert.Equal(("Exile,Exile,Graveyard,Graveyard", false, true), (Zones(game, ox, cat, rock, mine), For(game, ox, "{B}"), For(game, ox, "{B}{1}")));
        As(game, ox, "{B}{R}");
        Assert.Equal(("Ox", P0), (Board(game), game.State.Object(ox).Controller));
        Turn(game, P1);
        Assert.False(For(game, cat, "{W}{W}", by: P1));
        Turn(game, P0);
        As(game, cat, "{2}");
        Dies(game, cat);
        Assert.False(For(game, cat, "{W}{W}"));
    }

    [Theory]
    [InlineData("P1", "{R}{R}", "17:17")]
    [InlineData("P1", "{R}", "20:17")]
    [InlineData("Foe", "{R}{R}", "17:20")]
    public void Chain_Lightning_may_be_copied_for_two_red_by_the_one_it_hit(string at, string mana, string lives)
    {
        var game = Start(new Do(at), new Do("P0"));
        var foe = Foe(game, 1, 9);
        Pool(game, mana, P1);
        Play(game, "Chain Lightning", "{R}");
        Assert.Equal((lives, at == "Foe" ? 3 : 0, mana == "{R}" ? 1 : 0), (Lives(game), Damage(game, foe), game.State.Player(P1).Pool.Total));
    }

    [Fact]
    public void Chain_Lightning_goes_back_and_forth_and_may_be_left_alone()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var card = Held(game, "Chain Lightning");
        Pool(game, "{R}{R}{R}{R}", P1);
        Pool(game, "{R}{R}{R}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal("14:14", Lives(game));
        var calm = Start(new Do("P1"), new Do("P0", yes: false));
        Pool(calm, "{R}{R}", P1);
        Play(calm, "Chain Lightning", "{R}");
        Assert.Equal("20:17", Lives(calm));
    }

    [Fact]
    public void Plague_of_Vermin_lets_players_pay_life_in_rounds_until_neither_does()
    {
        var game = Start();
        Of(game).Numbers = new([2, 1, 0, 5]);
        Of(game, P1).Numbers = new([0, 4, 0, 5]);
        Play(game, "Plague of Vermin", "{6}{B}");
        Assert.Equal(("17:16", 3, 4), (Lives(game), Tokens(game).Count, Tokens(game, P1).Count));
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Black Creature Rat", Looks(game, x.Id)));
    }

    [Theory]
    [InlineData(0, "U")]
    [InlineData(1, "T")]
    public void Horned_Loch_Whale_has_flash_and_enters_tapped_unless_it_is_your_turn(int whose, string turned)
    {
        var game = Start();
        game.Emit(new TurnBegan(2, new PlayerId(whose)));
        game.Emit(new StepBegan(Step.Upkeep, new PlayerId(whose)));
        var it = As(game, "Horned Loch-Whale // Lagoon Breach", "{4}{U}{U}", "front");
        Assert.Equal(("6/6", turned), (PT(game, it), Turned(game, it)));
        Cast(game, "Murder", P1, settle: false);
        Pool(game, "{1}", P1);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("top")]
    [InlineData("bottom")]
    public void Lagoon_Breach_puts_an_attacker_on_the_end_of_the_library_its_owner_chooses(string where)
    {
        var game = Start(new Do("Idle|Ox|Foe"), new Do(yes: where == "top"));
        var (foe, ox) = (Foe(game), Foe(game, name: "Ox"));
        Foe(game, name: "Idle");
        Turn(game, P1);
        var it = Held(game, "Horned Loch-Whale // Lagoon Breach");
        Declare(game, foe, ox);
        foreach (var less in TooLittle("{1}{U}")) Assert.False(For(game, it, less, "back"));
        As(game, it, "{1}{U}", "back");
        Assert.Equal(("Foe,Ox", "Ox"), (Offer(game), where == "top" ? Tops(game, 1, P1) : Bottoms(game, 1, P1)));
        Assert.Equal((Zone.Exile, true), (In(game, it), For(game, it, "{4}{U}{U}", "front")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Grave_Birthing_exiles_a_card_of_their_choice_and_makes_a_scion_and_draws(bool cards)
    {
        var game = Start(null, new Do("Ox"));
        if (cards) { Grave(game, Body("Cat"), P1); Grave(game, Body("Ox"), P1); }
        Grave(game, Bear);
        var it = Play(game, "Grave Birthing", "{2}{B}", settle: false);
        Assert.True(Now(game, it).Colors.IsEmpty);
        Settle(game);
        Assert.Equal((cards ? "Ox" : "", "1/1 Colorless Creature Eldrazi Scion", 1), (ExileOf(game, P1), Made(game), Hand(game)));
        if (cards) Assert.Equal("Cat", GraveOf(game, P1));
        As(game, Thing("Rock", "{1}", "Artifact"), "");
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(1, 2, 0, 1)]
    [InlineData(2, 2, 1, 1)]
    [InlineData(3, 2, 1, 0)]
    public void No_Witnesses_gives_a_clue_to_who_has_the_most_creatures_and_destroys_all(int mine, int theirs, int myClues, int theirClues)
    {
        var game = Start();
        for (var i = 0; i < mine; i++) Mine(game);
        for (var i = 0; i < theirs; i++) Foe(game);
        Stone(game);
        Play(game, "No Witnesses", "{2}{W}{W}");
        Assert.Equal((myClues, theirClues), (On(game, "Clue"), On(game, "Clue", P1)));
        Assert.Equal((0, 0, 1), (On(game, "Mine"), On(game, "Foe", P1), On(game, "Stone")));
    }
}
