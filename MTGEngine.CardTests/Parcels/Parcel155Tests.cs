using System.Collections.Immutable;
using System.Text.RegularExpressions;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 155: cards with an ability that no other card has.</summary>
public sealed class Parcel155Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        /// <summary>The prompt of each choice of objects or players and the names it offered then.</summary>
        public readonly List<(string Prompt, string Names)> Offers = [];

        public readonly Dictionary<string, string> Picks = [];

        /// <summary>Asked before all else; no answer lets the rest decide.</summary>
        public Func<GameState, Decision, DecisionResponse> Says;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseTargets offer) Offers.Add((offer.Prompt, string.Join(",", offer.Candidates.Select(x => Name(state, x)).Order())));
            if (Says?.Invoke(state, decision) is { } said) return said;
            foreach (var (part, pick) in Picks.OrderByDescending(x => x.Key.Length))
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                    switch (decision)
                    {
                        case ChooseTargets targets when pick is not ("yes" or "no"):
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
                        case YesNo: return new DecisionResponse(Yes: pick is not ("no" or ""));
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

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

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
        game.Emit(new TurnBeganWith([.. game.State.Battlefield.Select(x => new PermanentAtTurnStart(x.Id, x.Controller, x.Tapped, x.ZoneChangeCount))], game.State.Monarch));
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

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Convoke" or "Delve" or "Myriad" or "Training" or "Toxic" or "Modular" or "Mutate" or "Emerge" or "Disguise" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle" or "Ward" or "Devour" or "Renown" or "Kicker" or "Crew" or "Plot")).Order());

    /// <summary>"4/4 Flying,Trample": size and every keyword but those that say how it is cast or cycled.</summary>
    static string Is(Game game, params ObjectId[] ids) => string.Join("; ", ids.Select(x => $"{PT(game, x)} {Kw(game, x)}".Trim()));

    static string Counted(Game game, string kind, params ObjectId[] ids) => string.Join(",", ids.Select(x => Counters(game, x, kind)));

    /// <summary>A spell that does nothing is cast and, unless told otherwise, resolves with what it triggered.</summary>
    static ObjectId Spell(Game game, string cost, string type = "Instant", PlayerId? by = null, bool settle = true) => As(game, Trick(cost, type), cost, by: by, settle: settle);

    /// <summary>From now on everything that may attack does, and not what the last fight named.</summary>
    static void All(Game game)
    {
        foreach (var who in new[] { P0, P1 }) (Of(game, who).Rest.Attacking, Of(game, who).Rest.Blocking) = (null, null);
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

    static CardDefinition Of(string name, string type, string subtype, string cost = "{1}") => Thing(name, cost, type.Split(' ')) with { Subtypes = [subtype] };

    static void Give(Game game, ObjectId id, PlayerId to) => game.Emit(new ControlChanged(id, to));

    static ObjectId? On(Game game, ObjectId attachment) => game.State.Object(attachment).AttachedTo;

    /// <summary>What has triggered waits on the stack while this happens, and then resolves.</summary>
    static void Before(Game game, Action happens)
    {
        game.CheckStateAndTriggers();
        Assert.NotEmpty(game.State.Stack);
        happens();
        Settle(game);
    }

    /// <summary>A player takes a whole turn as the engine plays it, attacking with these (again, in each combat there is). The number of combats.</summary>
    static int Plays(Game game, PlayerId player, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var who in new[] { P0, P1 }) (Of(game, who).Rest.Attacking, Of(game, who).Rest.Blocking) = (attackers, blocks);
        game.PlayTurn(player);
        return game.StepsBegunThisTurn(Step.BeginCombat);
    }

    static ObjectId Token(Game game, PlayerId? of = null, string name = "Tok", string cost = "", int power = 1, int toughness = 1) => Put(game, Body(name, power, toughness, "Goblin", cost) with { IsToken = true }, of ?? P0);

    /// <summary>The names of a player's permanents.</summary>
    static string Board(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0) && x.EffectOf is not null);

    static string Topmost(Game game, PlayerId? of = null) => game.State.Object(game.State.Player(of ?? P0).Library[0]).Card.Name;

    /// <summary>Taps it without anything else, for a play about untapping.</summary>
    static void Tire(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static ObjectId Junk(Game game, PlayerId? of = null, string name = "Junk") => Held(game, Trick(name: name), of);

    static void Draws(Game game, int count, PlayerId? who = null)
    {
        game.Draw(who ?? P0, count);
        Settle(game);
    }

    static void Sacrifices(Game game, ObjectId id, PlayerId? who = null)
    {
        game.Sacrifice(who ?? P0, id);
        Settle(game);
    }

    /// <summary>This player discards a card, one that does nothing unless told.</summary>
    static ObjectId Discards(Game game, PlayerId who, ObjectId? card = null)
    {
        var id = card ?? Junk(game, who);
        game.Discard(who, id);
        Settle(game);
        return id;
    }

    /// <summary>How many cards each scry (surveil) of this player looked at.</summary>
    static string Scried(Game game, PlayerId? of = null, bool surveil = false) =>
        string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == (of ?? P0)).Select(x => x.Top.Count + x.Bottom.Count));

    static int Poison(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Poison;

    static int Loyalty(Game game, ObjectId walker) => Counters(game, walker, "loyalty");

    static ObjectId Walker(Game game, int loyalty, PlayerId? owner = null)
    {
        var id = Put(game, Thing("Walker", "{3}", "Planeswalker") with { Power = null, Toughness = null }, owner ?? P0);
        game.Emit(new CountersChanged(id, "loyalty", loyalty));
        Settle(game);
        return id;
    }

    /// <summary>From now on this player attacks so: each of these creatures this player or planeswalker.</summary>
    static void Against(Game game, PlayerId who, params (ObjectId Attacker, TargetRef Defender)[] attacks) =>
        Of(game, who).Says = (_, x) => x is ChooseAttackers ? new DecisionResponse(Attacks: [.. attacks]) : null;

    /// <summary>A permanent is tapped for mana by the player who controls it, and what triggers resolves.</summary>
    static void Taps(Game game, ObjectId source, Color? color = null)
    {
        var who = Whose(game, source);
        game.TapsForManaByHand = [who];
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).First(x => x is TapForMana tap && tap.Source == source && (color is null || tap.Color == color) || x is ActivateAbility use && use.Source == source), who);
        game.TapsForManaByHand = [];
        Settle(game);
    }

    static int Waiting(Game game)
    {
        game.CheckStateAndTriggers();
        return game.State.Stack.Count;
    }

    [Theory]
    [InlineData("from the graveyard", 18)]
    [InlineData("from the hand", 20)]
    [InlineData("by the opponent", 20)]
    [InlineData("an ability", 20)]
    public void Burning_Vengeance_answers_a_spell_you_cast_from_your_graveyard(string what, int life)
    {
        var game = Start(new Do("P1"));
        Play(game, "Burning Vengeance", "{2}{R}");
        if (what == "from the graveyard") As(game, Grave(game, "Think Twice"), "{2}{U}", settle: false);
        if (what == "from the hand") As(game, "Think Twice", "{1}{U}", settle: false);
        if (what == "by the opponent") As(game, Grave(game, "Think Twice", P1), "{2}{U}", by: P1, settle: false);
        if (what == "an ability") { Pay(game, Grave(game, "Reassembling Skeleton"), "{1}{B}"); Assert.Equal((0, 20), (Waiting(game), Life(game, P1))); return; }
        Assert.Equal(life == 18 ? 2 : 1, Waiting(game));
        ResolveTop(game);
        Assert.Equal((life, life == 18 || what == "by the opponent" ? 0 : 1), (Life(game, P1), Hand(game)));
        Settle(game);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Contact Other Plane", "{3}{U}", false, 19)]
    [InlineData("Valiant Endeavor", "{4}{W}{W}", false, 19)]
    [InlineData("Contact Other Plane", "{3}{U}", true, 20)]
    public void Brazen_Dwarf_deals_one_for_each_roll_of_yours(string spell, string mana, bool theirs, int life)
    {
        var game = Start();
        Assert.Equal("1/3", PT(game, Play(game, "Brazen Dwarf", "{1}{R}")));
        As(game, spell, mana, by: theirs ? P1 : P0);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("itself", 20)]
    [InlineData("artifact", 19)]
    [InlineData("villain", 19)]
    [InlineData("both", 19)]
    [InlineData("neither", 20)]
    [InlineData("their artifact", 20)]
    public void HYDRA_Assault_Robot_answers_another_villain_or_artifact_of_yours_once(string what, int life)
    {
        var game = Start();
        var it = Play(game, "HYDRA Assault Robot", "{1}{R}");
        Assert.Equal("1/3", PT(game, it));
        if (what == "artifact") As(game, Trick("{2}", "Artifact"), "{2}");
        if (what == "villain") As(game, Body("Goon", type: "Human Villain"), "{1}{G}");
        if (what == "both") Come(game, Body("Bot", type: "Robot Villain") with { Types = ["Artifact", "Creature"] });
        if (what == "neither") Come(game, Body("Ox"));
        if (what == "their artifact") Come(game, Thing("Rock", "{2}", "Artifact"), P1);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("for mana", 19)]
    [InlineData("by their spell", 19)]
    [InlineData("once more", 19)]
    [InlineData("untapped", 20)]
    public void City_of_Brass_hurts_you_however_it_becomes_tapped(string how, int life)
    {
        var game = Start(second: new Do("City of Brass"));
        var it = PlayLand(game, "City of Brass");
        if (how == "for mana") Taps(game, it, Color.Blue);
        if (how == "by their spell") As(game, "Twiddle", "{U}", by: P1);
        if (how == "once more") { Tire(game, it); Settle(game); Pay(game, Put(game, "Icy Manipulator", P1), "{1}{T}", by: P1); }
        if (how == "untapped") { Tire(game, it); Settle(game); life = Life(game); game.Emit(new Untapped(it)); Settle(game); }
        Assert.Equal((life, 20), (Life(game), Life(game, P1)));
        if (how == "for mana") Assert.Equal(1, game.P0().Pool.Total);
    }

    [Fact]
    public void City_of_Brass_taps_for_any_color()
    {
        var game = Start();
        Assert.Equal("BGRUW", TapsFor(game, Put(game, "City of Brass")));
    }

    [Theory]
    [InlineData("they search", "20:18")]
    [InlineData("they have no library", "20:18")]
    [InlineData("you search", "18:20")]
    [InlineData("you make them", "20:18")]
    [InlineData("they draw", "20:20")]
    public void Psychogenic_Probe_hurts_whoever_shuffles(string what, string lives)
    {
        var game = Start(new Do("P1"));
        Play(game, "Psychogenic Probe", "{2}");
        if (what.Contains("no library")) foreach (var id in game.State.Player(P1).Library.ToList()) game.MoveToZone(id, Zone.Exile);
        if (what.StartsWith("they") && what != "they draw") Pay(game, Put(game, "Evolving Wilds", P1), "{T}", by: P1);
        if (what == "you search") As(game, "Rampant Growth", "{1}{G}");
        if (what == "you make them") Pay(game, Put(game, "Soldier of Fortune"), "{R}{T}");
        if (what == "they draw") Draws(game, 1, P1);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Aether_Flash_deals_two_to_each_creature_that_enters()
    {
        var game = Start();
        var early = Mine(game);
        Play(game, "Aether Flash", "{2}{R}{R}");
        Assert.Equal(0, Damage(game, early));
        var mine = As(game, Body("Ox", 2, 3), "{1}{G}");
        Assert.Equal(2, Damage(game, mine));
        Turn(game, P1);
        var theirs = As(game, Body("Cow"), "{1}{G}", by: P1);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, mine), In(game, theirs)));
        Assert.Equal(Zone.Battlefield, In(game, Come(game, Thing("Rock", "{2}", "Artifact"))));
        Assert.Equal((0, "20:20"), (Damage(game, early), Lives(game)));
    }

    [Theory]
    [InlineData("their ability", "20:19")]
    [InlineData("your ability", "19:20")]
    [InlineData("loyalty", "19:20")]
    [InlineData("cycling", "19:20")]
    [InlineData("mana", "20:20")]
    [InlineData("mana with a cost", "20:20")]
    [InlineData("a trigger", "20:20")]
    public void Burning_Tree_Shaman_hurts_who_activates_anything_but_a_mana_ability(string what, string lives)
    {
        var game = Start();
        Mine(game);
        Assert.Equal("3/4", PT(game, Play(game, "Burning-Tree Shaman", "{1}{R}{G}")));
        if (what == "their ability") Pay(game, Put(game, "Magnifying Glass", P1), "{4}{T}", by: P1);
        if (what == "your ability") Pay(game, Put(game, "Magnifying Glass"), "{4}{T}");
        if (what == "loyalty") { var jace = Put(game, "Jace Beleren"); Count(game, jace, "loyalty", 3); Use(game, jace, "each player draws"); }
        if (what == "cycling") Pay(game, Held(game, "Lonely Sandbar"), "{U}");
        if (what == "mana") Taps(game, Put(game, "Darksteel Ingot"));
        if (what == "mana with a cost") { var filter = Put(game, "Boros Signet"); Pool(game, "{1}"); Taps(game, filter); Assert.Equal(2, game.P0().Pool.Total); }
        if (what == "a trigger") Enter(game, "Siege Rhino");
        Assert.Equal(what == "a trigger" ? "23:17" : lives, Lives(game));
    }

    [Fact]
    public void Megrim_deals_two_for_each_card_an_opponent_discards()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Play(game, "Megrim", "{2}{B}");
        Junk(game, P1); Junk(game, P1); Junk(game, P1);
        As(game, "Mind Rot", "{2}{B}");
        Assert.Equal((1, "20:16"), (Hand(game, P1), Lives(game)));
        Junk(game); Junk(game);
        Turn(game, P1);
        As(game, "Mind Rot", "{2}{B}", by: P1);
        Assert.Equal((0, "20:16"), (Hand(game), Lives(game)));
    }

    [Theory]
    [InlineData(1, "2,2,2,0,0,0")]
    [InlineData(2, "2,2,2,2,0,0")]
    [InlineData(0, "0,0,0,0,0,0")]
    public void Goblin_Swine_Rider_hits_all_attackers_and_blockers_once(int blockers, string damage)
    {
        var game = Start();
        ObjectId[] foes = [Foe(game, 0, 9), Foe(game, 0, 9)];
        var (friend, idle, theirs) = (Mine(game, 0, 9), Mine(game, 0, 9), Foe(game, 0, 9));
        var it = Play(game, "Goblin Swine-Rider", "{R}");
        Count(game, it, "+1/+1", 8);
        Declare(game, it, friend);
        Blocks(game, [.. foes.Take(blockers).Select(x => (x, it))]);
        Assert.Equal(damage, string.Join(",", new[] { it, friend, foes[0], foes[1], idle, theirs }.Select(x => Damage(game, x))));
        Assert.Equal("20:20", Lives(game));
    }

    [Theory]
    [InlineData("their creature", 2, 18)]
    [InlineData("your creature", 2, 18)]
    [InlineData("the opponent", 3, 17)]
    [InlineData("their planeswalker", 2, 20)]
    [InlineData("nothing", 0, 20)]
    public void Flesh_Reaver_hurts_you_as_much_as_it_deals(string whom, int amount, int life)
    {
        var game = Start();
        var it = Play(game, "Flesh Reaver", "{1}{B}");
        Assert.Equal("4/4", PT(game, it));
        if (whom == "their creature") Hit(game, it, Foe(game, 9, 9), amount);
        if (whom == "your creature") Hit(game, it, Mine(game, 9, 9), amount);
        if (whom == "the opponent") Hit(game, it, P1, amount, false);
        if (whom == "their planeswalker") Hit(game, it, Walker(game, 5, P1), amount);
        if (whom == "nothing") Hit(game, Mine(game), P1, 2);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Flesh_Reaver_deals_you_four_when_unblocked()
    {
        var game = Start();
        Fight(game, [Enter(game, "Flesh Reaver")]);
        Assert.Equal("16:16", Lives(game));
    }

    [Theory]
    [InlineData("{3}{B}{B}", "5/4", "23:17")]
    [InlineData("{1}{B}{B}", "3/2", "21:19")]
    [InlineData("{B}{B}", "2/1", "20:20")]
    [InlineData("", "2/1", "20:20")]
    public void Morlun_Devourer_of_Spiders_deals_the_x_he_was_cast_for(string mana, string size, string lives)
    {
        var game = Start();
        var it = mana == "" ? Enter(game, "Morlun, Devourer of Spiders") : As(game, "Morlun, Devourer of Spiders", mana);
        Assert.Equal((size, lives, true), (PT(game, it), Lives(game), Has(game, it, "Lifelink")));
    }

    [Theory]
    [InlineData("Crushing Pain", "{1}{R}", "Forest,Kirin,Three")]
    [InlineData("Nourishing Shoal", "{1}{G}{G}", "Cheap,Forest,Kirin")]
    [InlineData("Nourishing Shoal", "{2}{G}{G}", "Cheap,Forest,Three")]
    [InlineData("Shock", "{R}", "Cheap,Forest,Kirin,Three")]
    public void Celestial_Kirin_destroys_all_with_the_spells_mana_value(string spell, string mana, string left)
    {
        var game = Start(new Do("Three|Forest"));
        var it = Play(game, "Celestial Kirin", "{2}{W}{W}");
        Assert.Equal("3/3 Flying", Is(game, it));
        var three = Put(game, Body("Three", 2, 9, cost: "{2}{G}"), P0);
        Hit(game, it, three, 1);
        Tire(game, Put(game, "Forest"));
        Charm(game, name: "Cheap");
        var theirs = Stone(game, P1);
        As(game, spell, mana);
        Assert.Equal(left, string.Join(",", Board(game).Replace("Celestial Kirin", "Kirin").Split(',').Order()));
        Assert.Equal(spell == "Crushing Pain" ? Zone.Graveyard : Zone.Battlefield, In(game, theirs));
    }

    [Fact]
    public void Celestial_Kirin_knows_the_mana_value_of_a_countered_spirit_spell_and_leaves_lands_to_zero()
    {
        var game = Start(second: new Do("Omarthis, Ghostfire Initiate"));
        Enter(game, "Celestial Kirin");
        Put(game, "Forest", P1);
        var (two, token, four) = (Stone(game), Token(game, P1), Mine(game, name: "Four", cost: "{3}{G}"));
        As(game, "Omarthis, Ghostfire Initiate", "{2}", settle: false);
        Waiting(game);
        As(game, "Cancel", "{1}{U}{U}", by: P1, settle: false);
        ResolveTop(game);
        Settle(game);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, Zone.Battlefield), (In(game, two), In(game, token), In(game, four)));
        As(game, "Omarthis, Ghostfire Initiate", "");
        Assert.Equal(("", "Celestial Kirin,Four"), (Board(game, P1), Board(game)));
        Turn(game, P1);
        As(game, Body("Ghost", type: "Spirit"), "{1}{G}", by: P1);
        Assert.Equal("Ghost", Board(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Heat_Stroke_destroys_those_that_blocked_or_were_blocked_this_turn(bool before)
    {
        var game = Start();
        if (before) Play(game, "Heat Stroke", "{2}{R}");
        ObjectId[] mine = [Mine(game, 1, 9, "Met"), Mine(game, 1, 9, "Free"), Mine(game, 1, 9, "Home"), Mine(game, 1, 9, "Alone")];
        ObjectId[] foes = [Foe(game, 1, 9, "Guard"), Foe(game, 1, 9, "Gone"), Foe(game, 1, 9, "Idle")];
        Declare(game, mine[0], mine[1], mine[3]);
        Blocks(game, (foes[0], mine[0]), (foes[1], mine[3]));
        game.MoveToZone(foes[1], Zone.Exile);
        if (!before) Put(game, "Heat Stroke");
        Go(game, Step.CombatDamage);
        Assert.Equal("Alone,Free,Heat Stroke,Home,Met", Board(game));
        Go(game, Step.EndCombat);
        Assert.Equal(("Free,Heat Stroke,Home", "Idle"), (Board(game), Board(game, P1)));
    }

    [Fact]
    public void Sundering_Titan_takes_a_land_of_each_basic_type_coming_and_going()
    {
        var game = Start(new Do("Tundra|Underground Sea|Plains|Swamp"));
        foreach (var name in new[] { "Tundra", "Plains", "Underground Sea", "Forest", "City of Brass" }) Put(game, name, P1);
        Tire(game, Put(game, "Swamp"));
        var it = Play(game, "Sundering Titan", "{8}");
        Assert.Equal(("7/10", "Sundering Titan,Swamp", "City of Brass,Plains"), (PT(game, it), Board(game), Board(game, P1)));
        Dies(game, it);
        Assert.Equal(("", "City of Brass"), (Board(game), Board(game, P1)));
    }

    [Theory]
    [InlineData("three", 1)]
    [InlineData("two and two", 0)]
    [InlineData("two threes", 2)]
    [InlineData("two twos together", 0)]
    [InlineData("you", 0)]
    public void Pain_Magnification_wants_three_damage_of_one_source(string what, int discarded)
    {
        var game = Start();
        Play(game, "Pain Magnification", "{1}{B}{R}");
        for (var i = 0; i < 3; i++) { Junk(game); Junk(game, P1); }
        var three = Mine(game, 3, 3);
        if (what == "three") Hit(game, three, P1, 3, false);
        if (what == "two and two") { Hit(game, three, P1, 2); Hit(game, three, P1, 2); }
        if (what == "two threes") Fight(game, [three, Mine(game, 3, 3)]);
        if (what == "two twos together") Fight(game, [Mine(game), Mine(game)]);
        if (what == "you") Hit(game, Foe(game), P0, 5);
        Assert.Equal((3, 3 - discarded), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("theirs", "Keep,Keep", "Keep,Target")]
    [InlineData("yours", "Keep,Target", "Keep,Keep")]
    [InlineData("itself", "Keep,Warped Devotion", "Keep,Keep")]
    [InlineData("their token", "Keep,Keep", "Keep")]
    [InlineData("their creature under your control", "Keep,Keep", "Keep,Target")]
    [InlineData("from the graveyard", "Keep,Keep,Target", "Keep,Keep")]
    public void Warped_Devotion_makes_the_player_whose_hand_it_is_discard(string what, string mine, string theirs)
    {
        var game = Start(new Do("Target|Keep"), new Do("Keep"));
        Play(game, "Warped Devotion", "{2}{B}");
        foreach (var who in new[] { P0, P0, P1, P1 }) Junk(game, who, "Keep");
        if (what == "theirs") Foe(game, name: "Target");
        if (what == "yours") Mine(game, name: "Target");
        if (what == "their token") Token(game, P1, "Target");
        if (what.Contains("control")) Give(game, Foe(game, name: "Target"), P0);
        if (what.Contains("graveyard")) Grave(game, Body("Target"));
        Say(game, "discard", "Keep");
        if (what.Contains("graveyard")) As(game, "Regrowth", "{1}{G}");
        else if (what == "itself") { Say(game, "target", "Warped Devotion"); As(game, "Boomerang", "{U}{U}"); }
        else As(game, "Unsummon", "{U}");
        Assert.Equal((mine, theirs), (HandOf(game), HandOf(game, P1)));
    }

    [Theory]
    [InlineData("two targets", 2)]
    [InlineData("an aura", 1)]
    [InlineData("a player", 1)]
    [InlineData("none", 0)]
    [InlineData("theirs", 0)]
    public void Voracious_Bibliophile_draws_as_many_as_the_spell_has_targets(string what, int drawn)
    {
        var game = Start(new Do(what == "a player" ? "P1" : "Foe|Other"));
        Foe(game, 9, 9); Foe(game, 9, 9, "Other");
        Assert.Equal("3/3 Flying,Vigilance", Is(game, Play(game, "Voracious Bibliophile", "{3}{U}")));
        if (what == "two targets") As(game, "Electrolyze", "{1}{U}{R}", settle: false);
        if (what == "an aura") As(game, "Pacifism", "{1}{W}", settle: false);
        if (what == "a player") As(game, "Shock", "{R}", settle: false);
        if (what == "none") As(game, "Raise the Alarm", "{1}{W}", settle: false);
        if (what == "theirs") As(game, "Shock", "{R}", by: P1, settle: false);
        Assert.Equal(drawn > 0 ? 2 : 1, Waiting(game));
        if (drawn > 0) ResolveTop(game);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("mine", 2)]
    [InlineData("theirs", 1)]
    [InlineData("only their aura", 0)]
    [InlineData("none", 0)]
    public void Hateful_Eidolon_draws_for_each_aura_you_controlled_on_the_dead(string what, int drawn)
    {
        var game = Start(new Do("Target"), new Do("Target"));
        Assert.Equal("1/2 Lifelink", Is(game, Play(game, "Hateful Eidolon", "{B}")));
        var target = what == "theirs" ? Foe(game, name: "Target") : Mine(game, name: "Target");
        if (what is "mine" or "theirs") As(game, "Holy Strength", "{W}");
        if (what == "mine") As(game, "Pacifism", "{1}{W}");
        if (what is "mine" or "only their aura") { Turn(game, P1); As(game, "Holy Strength", "{W}", by: P1); }
        Dies(game, target);
        Assert.Equal((drawn, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Hateful_Eidolon_counts_itself_and_auras_destroyed_with_their_creatures()
    {
        var game = Start(new Do("Hateful Eidolon"));
        Enter(game, "Hateful Eidolon");
        As(game, "Holy Strength", "{W}");
        Say(game, "", "Target");
        Mine(game, name: "Target");
        Mine(game, name: "Bare");
        As(game, "Holy Strength", "{W}");
        As(game, "Pacifism", "{1}{W}");
        As(game, "Planar Cleansing", "{3}{W}{W}{W}");
        Assert.Equal(("", 3), (Board(game), Hand(game)));
    }

    [Theory]
    [InlineData("your spell", 1)]
    [InlineData("your spell at you", 1)]
    [InlineData("their spell", 0)]
    [InlineData("combat", 1)]
    [InlineData("four", 0)]
    [InlineData("three and three", 0)]
    [InlineData("a creature", 0)]
    public void Dragonborn_Champion_draws_for_five_damage_of_one_source_to_a_player(string what, int drawn)
    {
        var game = Start(new Do(what.Contains("at you") ? "P0" : "P1"), new Do("P0"));
        var it = Play(game, "Dragonborn Champion", "{2}{R}{G}");
        Assert.Equal("5/3 Trample", Is(game, it));
        if (what.StartsWith("your spell")) As(game, "Lava Axe", "{4}{R}");
        if (what == "their spell") { Turn(game, P1); As(game, "Lava Axe", "{4}{R}", by: P1); }
        if (what == "combat") Fight(game, [it]);
        if (what == "four") Hit(game, it, P1, 4);
        if (what == "three and three") Fight(game, [Mine(game, 3, 3), Mine(game, 3, 3)]);
        if (what == "a creature") Hit(game, it, Foe(game, 9, 9), 6);
        Assert.Equal((drawn, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Glimpse_of_Nature_draws_for_each_creature_spell_you_cast_this_turn()
    {
        var game = Start();
        As(game, Body("Early"), "{1}{G}");
        As(game, "Glimpse of Nature", "{G}");
        Spell(game, "{1}");
        Come(game, Body("Put"));
        As(game, "Ashcoat Bear", "{1}{G}", by: P1);
        Assert.Equal((0, 0), (Hand(game), Hand(game, P1)));
        As(game, Body("Ox"), "{1}{G}", settle: false);
        Waiting(game);
        ResolveTop(game);
        Assert.Equal(1, Hand(game));
        Settle(game);
        As(game, Body("Cow"), "{1}{G}");
        Assert.Equal(2, Hand(game));
        Turn(game, P0);
        As(game, Body("Late"), "{1}{G}");
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData("twice", 1)]
    [InlineData("next turn", 2)]
    [InlineData("minus", 1)]
    [InlineData("entering", 1)]
    [InlineData("by them", 0)]
    [InlineData("on theirs", 0)]
    [InlineData("on an artifact", 0)]
    public void Mikey_and_Leo_Chaos_and_Order_draw_once_a_turn_for_your_counters_on_your_creatures(string what, int drawn)
    {
        var game = Start(new Do(what == "on theirs" ? "Foe" : "Mine"), new Do("Mine"));
        Mine(game); Foe(game);
        Assert.Equal("2/2", PT(game, As(game, "Mikey & Leo, Chaos & Order", "{G}{W}")));
        if (what is "twice" or "next turn" or "on theirs") As(game, "Battlegrowth", "{G}");
        if (what is "twice" or "on theirs") As(game, "Battlegrowth", "{G}");
        if (what == "next turn") { Turn(game, P1); As(game, "Battlegrowth", "{G}"); }
        if (what == "minus") As(game, "Virulent Wound", "{B}");
        if (what == "entering") As(game, "Anthroplasm", "{2}{U}{U}");
        if (what == "by them") As(game, "Battlegrowth", "{G}", by: P1);
        if (what == "on an artifact") { var vial = Enter(game, "Aether Vial"); Turn(game, P0, Step.Upkeep); Assert.Equal(1, Counters(game, vial, "charge")); }
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("countered", 1)]
    [InlineData("theirs", 0)]
    [InlineData("without a target left", 0)]
    [InlineData("can't be countered", 0)]
    public void Multanis_Presence_draws_when_a_spell_you_cast_is_countered(string what, int drawn)
    {
        var spell = what switch { "without a target left" => "Unsummon", "can't be countered" => "Abrupt Decay", _ => "Lightning Bolt" };
        var game = Start(new Do("Foe"), new Do(spell));
        Play(game, "Multani's Presence", "{G}");
        var foe = Foe(game, 9, 9);
        var card = As(game, spell, spell switch { "Unsummon" => "{U}", "Abrupt Decay" => "{B}{G}", _ => "{R}" }, by: what == "theirs" ? P1 : P0, settle: false);
        Say(game, "", spell);
        if (what == "without a target left") game.MoveToZone(foe, Zone.Exile);
        else As(game, "Cancel", "{1}{U}{U}", by: what == "theirs" ? P0 : P1);
        Settle(game);
        Assert.Equal((drawn, Zone.Graveyard), (Hand(game), In(game, card)));
        Assert.Equal(what == "can't be countered" ? Zone.Graveyard : what == "without a target left" ? Zone.Exile : Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData("yours", 2)]
    [InlineData("yours with toughness one", 2)]
    [InlineData("theirs", 0)]
    [InlineData("theirs under your control", 2)]
    [InlineData("yours under their control", 0)]
    [InlineData("in the next turn", 0)]
    [InlineData("exiled", 0)]
    public void Desperate_Measures_draws_two_if_it_dies_under_your_control(string what, int drawn)
    {
        var game = Start(new Do("Target"));
        var target = what.StartsWith("theirs") ? Foe(game, 3, 3, "Target") : Mine(game, 3, what.EndsWith("one") ? 1 : 3, "Target");
        As(game, "Desperate Measures", "{B}");
        if (!what.EndsWith("one")) Assert.Equal("4/2", PT(game, target));
        if (what.EndsWith("your control")) Give(game, target, P0);
        if (what.EndsWith("their control")) Give(game, target, P1);
        if (what == "in the next turn") { Turn(game, P1); Assert.Equal("3/3", PT(game, target)); }
        if (what == "exiled") { game.MoveToZone(target, Zone.Exile); Settle(game); }
        else if (!what.EndsWith("one")) Dies(game, target);
        Assert.Equal((drawn, 0, what == "exiled" ? Zone.Exile : Zone.Graveyard), (Hand(game), Hand(game, P1), In(game, target)));
    }

    [Theory]
    [InlineData("you", 1)]
    [InlineData("your planeswalker", 1)]
    [InlineData("both", 1)]
    [InlineData("a battle you protect", 0)]
    [InlineData("them", 0)]
    public void Ever_Watching_Threshold_draws_once_when_an_opponent_attacks_you(string whom, int drawn)
    {
        var game = Start();
        Play(game, "Ever-Watching Threshold", "{2}{U}");
        var walker = Walker(game, 9);
        var siege = Enter(game, "Invasion of Zendikar // Awakened Skyclave", P1);
        var (a, b, mine) = (Foe(game), Foe(game), Mine(game));
        Turn(game, whom == "them" ? P0 : P1);
        if (whom == "you") Against(game, P1, (a, TargetRef.Of(P0)), (b, TargetRef.Of(P0)));
        if (whom == "your planeswalker") Against(game, P1, (a, TargetRef.Of(walker)));
        if (whom == "both") Against(game, P1, (a, TargetRef.Of(walker)), (b, TargetRef.Of(P0)));
        if (whom.Contains("battle")) Against(game, P1, (a, TargetRef.Of(siege)));
        Assert.Equal(whom switch { "them" => "Mine", "you" or "both" => "Foe,Foe", _ => "Foe" }, whom == "them" ? Declare(game, mine) : Declare(game, a, b));
        Assert.Equal((drawn, 0), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Izzet Charm", "{U}{R}", "2 damage", 1)]
    [InlineData("Fiery Confluence", "{2}{R}{R}", "each opponent", 1)]
    [InlineData("Fire Magic", "{R}", "fire", 1)]
    [InlineData("Abuna's Chant", "{3}{W}{2}", "gain 5", 1)]
    [InlineData("Charming Prince", "{1}{W}", "gain 3", 1)]
    [InlineData("Cryptic Command", "{1}{U}{U}{U}", "tap all", 1)]
    [InlineData("Shock", "{R}", "", 0)]
    [InlineData("Stadium Vendors", "{3}{R}", "red", 0)]
    public void Seven_of_Nine_draws_once_when_you_choose_modes(string card, string mana, string mode, int dilemmas)
    {
        var game = Start(new Do("Foe", says: mode));
        Foe(game, 9, 9);
        Assert.Equal("2/4 Blue Black Artifact Creature Human Scientist", Looks(game, Play(game, "Seven of Nine", "{2}{U}{B}")));
        As(game, card, mana, settle: false);
        Waiting(game);
        if (card == "Charming Prince") { Assert.Equal(0, Hand(game)); ResolveTop(game); }
        Assert.Equal(1 + dilemmas, card == "Stadium Vendors" ? 1 : Waiting(game));
        if (dilemmas > 0) ResolveTop(game);
        Assert.Equal((dilemmas, 20), (Hand(game), Life(game)));
    }

    [Fact]
    public void Seven_of_Nine_ignores_their_dilemmas()
    {
        var game = Start(second: new Do("Foe", says: "2 damage"));
        Foe(game, 9, 9);
        Enter(game, "Seven of Nine");
        As(game, "Izzet Charm", "{U}{R}", by: P1);
        Assert.Equal(0, Hand(game));
    }

    [Theory]
    [InlineData("a promised spell", 1)]
    [InlineData("no promise", 0)]
    [InlineData("countered", 0)]
    [InlineData("a permanent", 1)]
    [InlineData("theirs", 0)]
    public void Jolly_Gerbils_draws_when_the_gift_is_given(string what, int drawn)
    {
        var game = Start(new Do("Foe", no: what == "no promise" ? "gift" : null), new Do("Into the Flood Maw|Mine"));
        Foe(game); Mine(game);
        Assert.Equal("2/3", PT(game, Play(game, "Jolly Gerbils", "{1}{W}")));
        if (what == "a permanent")
        {
            As(game, "Starforged Sword", "{4}", settle: false);
            ResolveTop(game);
            Assert.Equal((0, ""), (Hand(game), Made(game, P1)));
            Settle(game);
        }
        else
        {
            As(game, "Into the Flood Maw", "{U}", by: what == "theirs" ? P1 : P0, settle: false);
            Assert.Equal((1, 0), (Waiting(game), Hand(game)));
            if (what == "countered") As(game, "Cancel", "{1}{U}{U}", by: P1);
            Settle(game);
        }
        Assert.Equal((drawn > 0 ? "Forest" : what == "theirs" ? "Mine" : "", drawn > 0 ? "1/1 Blue Creature Fish" : ""), (HandOf(game), Made(game, P1)));
        Assert.Equal(what == "theirs", Made(game) != "");
    }

    [Theory]
    [InlineData("graveyard", 1)]
    [InlineData("library", 1)]
    [InlineData("exile", 1)]
    [InlineData("hand", 0)]
    [InlineData("their graveyard", 0)]
    [InlineData("land from the library", 0)]
    public void Vega_the_Watcher_draws_for_a_spell_cast_from_elsewhere(string where, int drawn)
    {
        var game = Start();
        Assert.Equal("2/2 Flying", Is(game, Play(game, "Vega, the Watcher", "{1}{W}{U}")));
        if (where == "graveyard") As(game, Grave(game, "Think Twice"), "{2}{U}", settle: false);
        if (where == "library") { Enter(game, "Future Sight"); As(game, Top(game, Trick()), "{1}", settle: false); }
        if (where == "exile") { var card = Top(game, Trick()); game.MoveToZone(Enter(game, "Abbot of Keral Keep"), Zone.Graveyard); Assert.Equal(Zone.Exile, In(game, card)); As(game, card, "{1}", settle: false); }
        if (where == "hand") As(game, Trick(), "{1}", settle: false);
        if (where == "their graveyard") As(game, Grave(game, "Think Twice", P1), "{2}{U}", by: P1, settle: false);
        if (where.StartsWith("land")) { Enter(game, "Future Sight"); Land(game, game.State.Player(P0).Library[0]); }
        else { Assert.Equal(1 + drawn, Waiting(game)); if (drawn > 0) ResolveTop(game); }
        Assert.Equal((drawn, 0), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void False_Memories_mills_seven_and_exiles_seven_of_your_choice(bool many)
    {
        var game = Start(new Do("Forest"));
        Grave(game, Body("Ox")); Grave(game, Body("Cow"));
        var theirs = Grave(game, Body("Pig"), P1);
        As(game, "False Memories", "{1}{U}");
        Assert.Equal("Cow,False Memories," + string.Join(",", Enumerable.Repeat("Forest", 7)) + ",Ox", GraveOf(game));
        if (!many) foreach (var id in game.State.Player(P0).Graveyard.Take(4).ToList()) game.MoveToZone(id, Zone.Exile);
        Settle(game);
        Go(game, Step.End);
        Assert.Equal((many ? "Cow,False Memories,Ox" : "", Zone.Graveyard), (GraveOf(game), In(game, theirs)));
        Turn(game, P1, Step.End);
        Assert.Equal(many ? 3 : 0, Buried(game));
    }

    [Theory]
    [InlineData("dies", "", "Keep,Burn Away")]
    [InlineData("dies later", "", "Keep,Burn Away")]
    [InlineData("dies next turn", "Foe,Old", "Keep,Burn Away")]
    [InlineData("yours under their control", "", "Keep,Burn Away,Foe")]
    public void Burn_Away_exiles_the_graveyard_of_its_controller_when_it_dies(string what, string theirs, string mine)
    {
        var game = Start(new Do("Foe"));
        Grave(game, Body("Old"), P1);
        Grave(game, Body("Keep"));
        var foe = Put(game, Body("Foe", 2, what is "dies" or "yours under their control" ? 6 : 7), what.StartsWith("yours") ? P0 : P1);
        if (what.StartsWith("yours")) Give(game, foe, P1);
        As(game, "Burn Away", "{4}{R}");
        if (what is "dies later" or "dies next turn")
        {
            Assert.Equal((6, "Old"), (Damage(game, foe), GraveOf(game, P1)));
            if (what == "dies next turn") Turn(game, P1);
            Dies(game, foe);
        }
        Assert.Equal((theirs, string.Join(",", mine.Split(',').Order())), (GraveOf(game, P1), GraveOf(game)));
    }

    [Fact]
    public void Graven_Abomination_exiles_a_card_from_the_defending_players_graveyard()
    {
        var game = Start(new Do("Cow"));
        Grave(game, Body("Mine"));
        Grave(game, Body("Ox"), P1);
        Grave(game, Trick(name: "Cow"), P1);
        var it = Play(game, "Graven Abomination", "{3}");
        Assert.Equal("3/1", PT(game, it));
        Declare(game, it);
        Assert.Equal(("Cow,Ox", "Ox", "Mine"), (Offer(game), GraveOf(game, P1), GraveOf(game)));
    }

    [Fact]
    public void Graven_Abomination_looks_at_the_graveyard_of_the_planeswalkers_controller()
    {
        var game = Start();
        Grave(game, Body("Ox"), P1);
        var it = Enter(game, "Graven Abomination");
        Against(game, P0, (it, TargetRef.Of(Walker(game, 5, P1))));
        Declare(game, it);
        Assert.Equal("", GraveOf(game, P1));
    }

    [Fact]
    public void Planar_Void_exiles_each_other_card_but_not_those_that_go_with_it()
    {
        var game = Start(new Do("P1"));
        var old = Grave(game, Body("Old"));
        var it = Play(game, "Planar Void", "{B}");
        var (junk, foe, token) = (Junk(game), Foe(game), Token(game));
        Discards(game, P0, junk);
        Dies(game, foe);
        Dies(game, token);
        Assert.Equal((Zone.Graveyard, Zone.Exile, Zone.Exile, 1), (In(game, old), In(game, junk), In(game, foe), Buried(game)));
        As(game, "Traumatize", "{3}{U}{U}");
        Assert.Equal((0, Zone.Exile), (Buried(game, P1), In(game, Id(game, "Traumatize"))));
        Charm(game);
        As(game, "Tranquility", "{2}{G}");
        Assert.Equal(("Charm,Old,Planar Void,Tranquility", Zone.Graveyard), (GraveOf(game), In(game, it)));
    }

    [Fact]
    public void Scab_Clan_Giant_fights_a_creature_of_theirs_picked_at_random_as_it_triggers()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe, other) = (Mine(game, 1, 99), Foe(game, 1, 99), Foe(game, 1, 99, "Other"));
        Assert.Equal("4/5", PT(game, Play(game, "Scab-Clan Giant", "{4}{R}{G}")));
        Assert.Equal(4, Damage(game, foe) + Damage(game, other));
        for (var i = 1; i < 12; i++)
        {
            var it = Put(game, "Scab-Clan Giant");
            Waiting(game);
            var aimed = game.State.Stack[^1].Targets.Single().Object.Value;
            var before = Damage(game, aimed);
            ResolveTop(game);
            Assert.Equal((before + 4, 1), (Damage(game, aimed), Damage(game, it)));
        }
        Assert.Equal((0, 48), (Damage(game, mine), Damage(game, foe) + Damage(game, other)));
        Assert.True(Damage(game, foe) > 0 && Damage(game, other) > 0);
        Assert.DoesNotContain(Of(game).Offers, x => x.Names.Contains(','));
    }

    [Fact]
    public void Scab_Clan_Giant_is_hurt_by_nobody_when_its_target_is_gone()
    {
        var game = Start();
        var (foe, it) = (Foe(game, 1, 99), Put(game, "Scab-Clan Giant"));
        Before(game, () => game.MoveToZone(foe, Zone.Exile));
        Assert.Equal(0, Damage(game, it));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("{W}{U},{2}", 2)]
    [InlineData("{W}{U},{U}{R}", 3)]
    [InlineData("{W},{U},{B},{R},{G}", 5)]
    public void Karn_Gilded_Guardian_draws_for_each_color_among_other_artifacts(string costs, int drawn)
    {
        var game = Start();
        foreach (var cost in costs.Split(',', StringSplitOptions.RemoveEmptyEntries)) Put(game, Thing("Rock" + cost, cost, "Artifact"), P0);
        Put(game, Thing("Theirs", "{G}{B}", "Artifact"), P1);
        Charm(game, cost: "{G}");
        var it = As(game, "Karn, Gilded Guardian", "{W}{U}{B}{R}{G}");
        Assert.Equal(("5/5 Trample,Vigilance", drawn), (Is(game, it), Hand(game)));
        Assert.Equal(5, Now(game, it).Colors.Count);
        Assert.True(For(game, Held(game, "Karn, Gilded Guardian"), "{W}{U}{B}{R}{2}"));
        Assert.False(For(game, Held(game, "Karn, Gilded Guardian"), "{W}{U}{B}{R}{1}"));
    }

    [Fact]
    public void Erdwal_Illuminator_adds_to_your_first_investigation_each_turn()
    {
        var game = Start();
        Assert.Equal("1/3 Flying", Is(game, Play(game, "Erdwal Illuminator", "{1}{U}")));
        As(game, "Thraben Inspector", "{W}");
        Assert.Equal(2, Tokens(game).Count);
        As(game, "Thraben Inspector", "{W}");
        Assert.Equal(3, Tokens(game).Count);
        Turn(game, P1);
        As(game, "Thraben Inspector", "{W}", by: P1);
        Assert.Equal((3, 1), (Tokens(game).Count, Tokens(game, P1).Count));
        Pay(game, Put(game, "Magnifying Glass"), "{4}{T}");
        Assert.Equal(5, Tokens(game).Count);
        Turn(game, P0);
        As(game, "Detective's Satchel", "{2}{U}{R}");
        Assert.Equal(8, Tokens(game).Count);
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 1)]
    public void Obeka_Splitter_of_Seconds_adds_upkeeps_after_the_combat(bool blocked, int upkeeps)
    {
        var game = Start();
        var it = Play(game, "Obeka, Splitter of Seconds", "{1}{U}{B}{R}");
        Assert.Equal("2/5 Menace", Is(game, it));
        Enter(game, "Phyrexian Arena");
        var (a, b) = (Foe(game, 0, 9), Foe(game, 0, 9));
        Plays(game, P0, [it], blocked ? [(a, it), (b, it)] : []);
        Assert.Equal((upkeeps, 1), (game.StepsBegunThisTurn(Step.Upkeep), game.StepsBegunThisTurn(Step.Draw)));
        Assert.Equal((20 - upkeeps, upkeeps + 1, blocked ? 20 : 18, true), (Life(game), Hand(game), Life(game, P1), Tapped(game, it)));
        var steps = game.Log.OfType<StepBegan>().Select(x => x.Step).ToList();
        Assert.Equal(blocked ? Step.EndCombat : Step.Upkeep, steps[steps.LastIndexOf(Step.Main2) - 1]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Brooding_Saurian_gives_everyone_their_own_nontoken_permanents_back(bool theirTurn)
    {
        var game = Start(new Do("Stolen"));
        var (stolen, lent, token, home) = (Foe(game, name: "Stolen"), Mine(game), Token(game), Stone(game, P1));
        As(game, "Mind Control", "{3}{U}{U}");
        Give(game, lent, P1); Give(game, token, P1);
        Assert.Equal("4/4", PT(game, Play(game, "Brooding Saurian", "{2}{G}{G}")));
        Assert.Equal(P0, Whose(game, stolen));
        if (theirTurn) Turn(game, P1);
        Go(game, Step.End);
        Assert.Equal((P1, P0, P1, P1), (Whose(game, stolen), Whose(game, lent), Whose(game, token), Whose(game, home)));
        Assert.Equal((P0, stolen), (Whose(game, Id(game, "Mind Control")), On(game, Id(game, "Mind Control"))));
        Turn(game, P0);
        Assert.Equal((P1, P0), (Whose(game, stolen), Whose(game, lent)));
    }

    [Theory]
    [InlineData("them", "22:20")]
    [InlineData("their planeswalker", "20:20")]
    [InlineData("you", "20:20")]
    [InlineData("you, cursed", "20:22")]
    public void Curse_of_the_Forsaken_gives_a_life_to_whoever_attacks_the_cursed(string whom, string lives)
    {
        var game = Start(new Do(whom.Contains("cursed") ? "P0" : "P1"));
        var it = Play(game, "Curse of the Forsaken", "{2}{W}");
        Assert.Equal(whom.Contains("cursed") ? P0 : P1, game.State.Object(it).AttachedToPlayer);
        ObjectId[] both = whom.StartsWith("you") ? [Foe(game), Foe(game)] : [Mine(game), Mine(game)];
        var walker = Walker(game, 5, P1);
        if (whom.StartsWith("you")) Turn(game, P1);
        if (whom.Contains("planeswalker")) Against(game, P0, (both[0], TargetRef.Of(walker)));
        Declare(game, both);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Death_Frenzy_shrinks_all_and_gives_a_life_for_each_death_of_the_turn()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game), Foe(game, 3, 3), Token(game)];
        As(game, "Death Frenzy", "{3}{B}{G}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield", "1/1", "23:20"), (Zones(game, all[..3]), PT(game, all[2]), Lives(game)));
        Dies(game, all[2]);
        Assert.Equal("24:20", Lives(game));
        var late = Mine(game);
        Assert.Equal("2/2", PT(game, late));
        Dies(game, late);
        Dies(game, Stone(game));
        Assert.Equal("25:20", Lives(game));
        var next = Mine(game);
        Turn(game, P1);
        Dies(game, next);
        Assert.Equal("25:20", Lives(game));
    }

    [Fact]
    public void Curator_of_Suns_Creation_discovers_again_once_each_turn()
    {
        var game = Start();
        Assert.Equal("3/3", PT(game, Play(game, "Curator of Sun's Creation", "{3}{R}")));
        Deck(game, "Big:4 Ox:3 Huge:5 Pig:2 Cat:1 Dog:1 Hen:3 Bat:1");
        As(game, "Geological Appraiser", "{2}{R}{R}");
        Assert.Equal("Curator of Sun's Creation,Geological Appraiser,Ox,Pig", Board(game));
        As(game, "Geological Appraiser", "{2}{R}{R}");
        Assert.Equal((1, 0), (On(game, "Cat"), On(game, "Dog")));
        Turn(game, P1);
        Deck(game, "Owl:1 Fox:1", P1);
        As(game, "Geological Appraiser", "{2}{R}{R}", by: P1);
        Assert.Equal((1, 0, 0), (On(game, "Owl", P1), On(game, "Fox", P1), On(game, "Dog")));
        Turn(game, P0);
        As(game, "Geological Appraiser", "{2}{R}{R}");
        Assert.Equal((1, 1, 0), (On(game, "Dog"), On(game, "Hen"), On(game, "Bat")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Treasure_Nabber_keeps_what_they_tapped_for_mana_until_the_end_of_your_next_turn(bool yourTurn)
    {
        var game = Start();
        Assert.Equal("3/2", PT(game, Play(game, "Treasure Nabber", "{2}{R}")));
        var ring = Put(game, "Sol Ring", P1);
        Turn(game, yourTurn ? P0 : P1);
        Taps(game, ring);
        Assert.Equal((P0, true), (Whose(game, ring), Tapped(game, ring)));
        if (yourTurn) { Turn(game, P1); Assert.Equal(P0, Whose(game, ring)); }
        Turn(game, P0, Step.Untap, Step.Main1, Step.End);
        Assert.Equal((P0, false), (Whose(game, ring), Tapped(game, ring)));
        Turn(game, P1);
        Assert.Equal(P1, Whose(game, ring));
    }

    [Theory]
    [InlineData("their land", "Savannah")]
    [InlineData("their artifact's other ability", "Icy Manipulator,Mine")]
    [InlineData("their treasure", "")]
    [InlineData("their artifact tapped by you", "Sol Ring")]
    public void Treasure_Nabber_wants_an_artifact_tapped_for_mana(string what, string theirs)
    {
        var game = Start(new Do("Sol Ring"), new Do("Mine"));
        Enter(game, "Treasure Nabber");
        if (what == "their land") Taps(game, Put(game, "Savannah", P1), Color.Green);
        if (what.Contains("other")) { Foe(game, name: "Mine"); Pay(game, Put(game, "Icy Manipulator", P1), "{1}{T}", by: P1); }
        if (what == "their treasure") { Dies(game, Put(game, "Dire Fleet Hoarder", P1)); Taps(game, Tokens(game, P1)[0].Id); Assert.Equal(1, game.P1().Pool.Total); }
        if (what.Contains("by you")) { Put(game, "Sol Ring", P1); Pay(game, Put(game, "Icy Manipulator"), "{1}{T}"); }
        Assert.Equal(theirs, Board(game, P1));
        Assert.DoesNotContain("Sol Ring", Board(game));
    }

    [Theory]
    [InlineData("", "5/2", "0/5", "0/2", "5/5")]
    [InlineData("counter", "6/3", "1/5", "1/3", "5/5")]
    [InlineData("gone", "0/2", "", "0/2", "")]
    public void Serene_Master_exchanges_powers_with_what_it_blocks(string what, string during, string foes, string after, string foesAfter)
    {
        var game = Start(new Do("Other|Foe"));
        var it = Play(game, "Serene Master", "{1}{W}");
        Assert.Equal("0/2", PT(game, it));
        if (what == "counter") Count(game, it, "+1/+1", 1);
        var (foe, other) = (Foe(game, 5, 5), Foe(game, 7, 7, "Other"));
        Turn(game, P1);
        Declare(game, foe, other);
        game.Emit(new StepBegan(Step.DeclareBlockers, P1));
        game.Emit(new BlockersDeclared(P0, [(it, foe)]));
        Before(game, () => { if (what == "gone") game.MoveToZone(foe, Zone.Exile); });
        string Foes() => what == "gone" ? "" : PT(game, foe);
        Assert.Equal((during, foes, "7/7"), (PT(game, it), Foes(), PT(game, other)));
        Go(game, Step.EndCombat);
        game.Emit(new CombatEnded());
        game.Emit(new StepBegan(Step.Main2, P1));
        Assert.Equal((after, foesAfter), (PT(game, it), Foes()));
    }

    [Theory]
    [InlineData("dies", 4)]
    [InlineData("dies pumped", 7)]
    [InlineData("dies of shrinking", 0)]
    [InlineData("is returned", 0)]
    public void Fruit_of_the_First_Tree_gives_life_and_cards_for_its_toughness(string what, int x)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 4);
        As(game, "Fruit of the First Tree", "{3}{G}");
        if (what == "dies pumped") As(game, "Giant Growth", "{G}");
        if (what == "dies of shrinking") Count(game, foe, "-1/-1", 6);
        else if (what == "is returned") As(game, "Unsummon", "{U}");
        else Dies(game, foe);
        Assert.Equal((20 + x, x, 20, what == "is returned" ? 1 : 0), (Life(game), Hand(game), Life(game, P1), Hand(game, P1)));
    }

    [Theory]
    [InlineData("", 19)]
    [InlineData("Elf", 20)]
    [InlineData("Avian Changeling", 20)]
    public void Thornbow_Archer_drains_an_opponent_without_an_elf(string theirs, int life)
    {
        var game = Start();
        var it = Play(game, "Thornbow Archer", "{B}");
        Assert.Equal("1/2", PT(game, it));
        Foe(game);
        if (theirs == "Elf") Foe(game, type: "Elf"); else if (theirs != "") Put(game, theirs, P1);
        Declare(game, it);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("time", "knowledge", 18)]
    [InlineData("knowledge", "knowledge", 20)]
    [InlineData("theirs", "knowledge", 18)]
    [InlineData("both", "knowledge", 20)]
    [InlineData("both", "time", 20)]
    public void Grudge_Keeper_hurts_an_opponent_who_voted_otherwise(string mine, string theirs, int life)
    {
        var game = Start(new Do(says: mine == "theirs" ? "time" : mine), new Do(says: theirs));
        Assert.Equal("2/1", PT(game, Play(game, "Grudge Keeper", "{1}{B}")));
        if (mine == "both")
        {
            Enter(game, "Brago's Representative");
            var votes = 0;
            Of(game).Says = (_, x) => x is ChooseOne one && one.Options.Contains("time") ? DecisionResponse.Choose(votes++ % 2) : null;
        }
        if (mine == "theirs") Turn(game, P1);
        As(game, "Plea for Power", "{3}{U}", by: mine == "theirs" ? P1 : P0, settle: false);
        ResolveTop(game);
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Settle(game);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Grudge_Keeper_hurts_once_for_two_other_votes()
    {
        var game = Start(new Do(says: "blue"));
        Enter(game, "Grudge Keeper");
        Put(game, "Brago's Representative", P1);
        var votes = 1;
        Of(game, P1).Says = (_, x) => x is ChooseOne one && one.Options.Contains("blue") ? DecisionResponse.Choose(votes++) : null;
        Enter(game, "Council Guardian");
        Assert.Equal((3, "20:18"), (votes, Lives(game)));
    }

    [Theory]
    [InlineData("them", 2)]
    [InlineData("their planeswalker", 0)]
    [InlineData("you", 0)]
    public void Calculating_Lich_drains_for_each_creature_that_attacks_an_opponent(string whom, int lost)
    {
        var game = Start();
        var it = Play(game, "Calculating Lich", "{4}{B}{B}");
        Assert.Equal("5/5 Menace", Is(game, it));
        var (mine, walker) = (Mine(game), Walker(game, 5, P1));
        ObjectId[] foes = [Foe(game), Foe(game)];
        if (whom == "you") Turn(game, P1);
        if (whom == "their planeswalker") Against(game, P0, (it, TargetRef.Of(walker)));
        Assert.NotEqual("", whom == "you" ? Declare(game, foes) : Declare(game, it, mine));
        Assert.Equal((20, 20 - lost), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Mirkwood_Bats_drain_for_each_token_you_create_or_sacrifice()
    {
        var game = Start(new Do("Soldier|Mine"));
        Assert.Equal("2/3 Flying", Is(game, Play(game, "Mirkwood Bats", "{3}{B}")));
        As(game, "Raise the Alarm", "{1}{W}");
        Assert.Equal("20:18", Lives(game));
        Sacrifices(game, Tokens(game)[0].Id);
        Assert.Equal("20:17", Lives(game));
        Dies(game, Tokens(game)[0].Id);
        Sacrifices(game, Mine(game));
        As(game, "Raise the Alarm", "{1}{W}", by: P1);
        Sacrifices(game, Tokens(game, P1)[0].Id, P1);
        Assert.Equal("20:17", Lives(game));
    }

    [Theory]
    [InlineData(40, 2)]
    [InlineData(1, 1)]
    public void Curse_of_the_Bloody_Tome_mills_the_cursed_in_their_upkeep(int library, int milled)
    {
        var game = Start(new Do("P1"));
        Play(game, "Curse of the Bloody Tome", "{2}{U}");
        foreach (var id in game.State.Player(P1).Library.Skip(library).ToList()) game.MoveToZone(id, Zone.Exile);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((0, 0), (Buried(game), Buried(game, P1)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((0, milled), (Buried(game), Buried(game, P1)));
    }

    [Theory]
    [InlineData("their spell", 0, 2)]
    [InlineData("your spell", 2, 0)]
    [InlineData("combat", 0, 7)]
    public void Belltower_Sphinx_mills_the_controller_of_what_damaged_it(string what, int mine, int theirs)
    {
        var game = Start(new Do("Belltower Sphinx"), new Do("Belltower Sphinx"));
        var it = Play(game, "Belltower Sphinx", "{4}{U}");
        Assert.Equal("2/5 Flying", Is(game, it));
        if (what.EndsWith("spell")) Hit(game, what[0] == 't' ? Stone(game, P1) : Stone(game), it, 2);
        else { var foe = Foe(game, 7, 7); Turn(game, P1); Fight(game, [foe], (it, foe)); }
        Assert.Equal((mine, theirs), (Buried(game) - (what == "combat" ? 1 : 0), Buried(game, P1)));
    }

    [Theory]
    [InlineData("yours", true, 1, 0)]
    [InlineData("theirs", true, 0, 1)]
    [InlineData("theirs under your control", true, 1, 0)]
    [InlineData("a token of theirs", true, 0, 1)]
    [InlineData("theirs", false, 0, 0)]
    public void Fecundity_offers_a_card_to_who_controlled_the_dead(string what, bool yes, int mine, int theirs)
    {
        var game = Start(new Do(yes: yes || what == "theirs"), new Do(yes: yes));
        Play(game, "Fecundity", "{2}{G}");
        var id = what == "yours" ? Mine(game) : what.Contains("token") ? Token(game, P1) : Foe(game);
        if (what.Contains("your control")) Give(game, id, P0);
        Dies(game, id);
        Dies(game, Stone(game));
        Assert.Equal((mine, theirs), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(false, "Instant", true, 0, 1)]
    [InlineData(true, "Instant", true, 1, 0)]
    [InlineData(true, "Instant", false, 0, 0)]
    [InlineData(false, "Creature", true, 0, 0)]
    public void Heartwood_Storyteller_offers_a_card_to_the_opponents_of_who_casts_a_noncreature_spell(bool theirs, string type, bool yes, int mine, int yours)
    {
        var game = Start(new Do(yes: yes), new Do(yes: yes));
        Assert.Equal("2/3", PT(game, Play(game, "Heartwood Storyteller", "{1}{G}{G}")));
        Spell(game, "{1}", type, theirs ? P1 : P0, settle: false);
        Assert.Equal(type == "Creature" ? 1 : 2, Waiting(game));
        ResolveTop(game);
        Assert.Equal((mine, yours), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true, "Ox")]
    [InlineData(false, "")]
    public void Hunted_Wumpus_lets_the_other_player_put_down_a_creature(bool yes, string theirs)
    {
        var game = Start(second: new Do("Ox", yes: yes, few: !yes));
        Held(game, Body("Mine"));
        foreach (var name in new[] { "Ox", "Cow" }) Held(game, Body(name), P1);
        Junk(game, P1);
        Assert.Equal("6/6", PT(game, Play(game, "Hunted Wumpus", "{3}{G}")));
        Assert.Equal((theirs, "Mine", "Hunted Wumpus"), (Board(game, P1), HandOf(game), Board(game)));
        if (yes) Assert.Equal("Cow,Ox", Offer(game, who: P1));
    }

    [Theory]
    [InlineData("grave", true, "Hand")]
    [InlineData("grave", false, "Graveyard")]
    [InlineData("their upkeep", true, "Graveyard")]
    [InlineData("exile", true, "Exile")]
    [InlineData("battlefield", true, "Battlefield")]
    public void Squee_Goblin_Nabob_comes_back_from_the_graveyard_in_your_upkeep(string where, bool yes, string zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Squee, Goblin Nabob", "{2}{R}");
        Assert.Equal("1/1", PT(game, it));
        if (where != "battlefield") game.MoveToZone(it, where == "exile" ? Zone.Exile : Zone.Graveyard);
        Turn(game, where == "their upkeep" ? P1 : P0, Step.Upkeep);
        Assert.Equal(zone, Zones(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tazeem_Raptor_may_return_a_land_of_yours_to_its_owners_hand(bool yes)
    {
        var game = Start(new Do("Savannah", yes: yes, few: !yes));
        var borrowed = Put(game, "Savannah", P1);
        Give(game, borrowed, P0);
        Tire(game, Put(game, "Tundra"), borrowed, Put(game, "Plains", P1));
        Assert.Equal("2/2 Flying", Is(game, Play(game, "Tazeem Raptor", "{2}{W}")));
        Assert.Equal((yes ? "Savannah" : "", ""), (HandOf(game, P1), HandOf(game)));
        if (yes) Assert.Equal("Savannah,Tundra", Offer(game));
    }

    [Theory]
    [InlineData("they play", true, "Burgeoning,Savannah")]
    [InlineData("they play", false, "Burgeoning")]
    [InlineData("they fetch", true, "Burgeoning")]
    [InlineData("you play", true, "Burgeoning,Plains")]
    public void Burgeoning_puts_a_land_down_when_an_opponent_plays_one(string what, bool yes, string mine)
    {
        var game = Start(new Do("Savannah", yes: yes, few: !yes));
        Play(game, "Burgeoning", "{G}");
        Held(game, "Savannah"); Junk(game);
        if (what != "you play") Turn(game, P1);
        if (what == "they play") Land(game, Held(game, "Plains", P1), P1);
        if (what == "they fetch") As(game, "Rampant Growth", "{1}{G}", by: P1);
        if (what == "you play") Land(game, Held(game, "Plains"));
        Assert.Equal((mine, 1), (Board(game), Board(game, P1).Split(',', StringSplitOptions.RemoveEmptyEntries).Length + (what == "you play" ? 1 : 0)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Academy_Researchers_may_put_on_an_aura_that_can_enchant_them(bool yes)
    {
        var game = Start(new Do("Wild Growth|Charm|Holy Strength", yes: yes, few: !yes));
        Mine(game);
        Put(game, "Forest");
        Tire(game, Id(game, "Forest"));
        foreach (var name in new[] { "Wild Growth", "Holy Strength", "Pacifism" }) Held(game, name);
        Charm(game);
        var it = Play(game, "Academy Researchers", "{1}{U}{U}");
        Assert.Equal(yes ? "3/4" : "2/2", PT(game, it));
        Assert.Equal(yes ? it : null, On(game, Id(game, "Holy Strength")));
        if (yes) Assert.Equal("Holy Strength,Pacifism", Offer(game));
    }

    [Theory]
    [InlineData("milled", true, "Battlefield")]
    [InlineData("milled", false, "Graveyard")]
    [InlineData("discarded", true, "Graveyard")]
    [InlineData("died", true, "Graveyard")]
    [InlineData("gone", true, "Exile")]
    public void Narcomoeba_may_come_down_when_it_falls_from_the_library(string what, bool yes, string zone)
    {
        var game = Start(new Do("P0", yes: yes));
        Assert.Equal("1/1 Flying", Is(game, Play(game, "Narcomoeba", "{1}{U}")));
        var it = what == "died" ? Id(game, "Narcomoeba") : what == "discarded" ? Held(game, "Narcomoeba") : Top(game, "Narcomoeba");
        if (what == "died") Dies(game, it);
        else if (what == "discarded") Discards(game, P0, it);
        else
        {
            As(game, "Thought Scour", "{U}", settle: false);
            ResolveTop(game);
            Assert.Equal((Zone.Graveyard, 1), (In(game, it), game.State.Stack.Count));
            if (what == "gone") game.MoveToZone(it, Zone.Exile);
            Settle(game);
        }
        Assert.Equal(zone, Zones(game, it));
    }

    [Fact]
    public void Ondu_Spiritdancer_copies_one_enchantment_of_yours_a_turn()
    {
        var game = Start();
        Assert.Equal("3/3", PT(game, Play(game, "Ondu Spiritdancer", "{4}{W}")));
        Come(game, Thing("Theirs", "{2}", "Enchantment"), P1);
        Stone(game);
        Settle(game);
        Assert.Equal("", Made(game));
        Of(game).Says = (_, x) => x is YesNo ? new DecisionResponse(Yes: false) : null;
        As(game, Thing("First", "{2}", "Enchantment"), "{2}");
        Assert.Equal("", Made(game));
        Of(game).Says = null;
        Put(game, Thing("Second", "{2}", "Enchantment"), P0);
        Put(game, Thing("Third", "{3}", "Enchantment"), P0);
        Settle(game);
        Assert.Single(Tokens(game));
        As(game, Thing("Fourth", "{2}", "Enchantment"), "{2}");
        Assert.Single(Tokens(game));
        Turn(game, P1);
        As(game, Thing("Fifth", "{2}", "Enchantment") with { Keywords = ["Flash"] }, "{2}");
        Assert.Equal((2, 2), (Tokens(game).Count, On(game, "Fifth")));
    }

    [Fact]
    public void Ondu_Spiritdancers_copy_of_an_aura_goes_where_you_choose_and_of_a_creature_enters()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Enter(game, "Ondu Spiritdancer");
        As(game, "Holy Strength", "{W}", settle: false);
        ResolveTop(game);
        Of(game).Rest.Attacking = null;
        Of(game).Says = (state, x) => x is ChooseTargets aim && aim.Candidates.Any(y => y.IsObject && y.Object == other) ? DecisionResponse.Of([TargetRef.Of(other)]) : null;
        Settle(game);
        Assert.Equal(("3/4", "3/4"), (PT(game, mine), PT(game, other)));
        Assert.Equal(other, Tokens(game).Single().AttachedTo);
    }

    [Theory]
    [InlineData("three by wither", true, 3)]
    [InlineData("three by wither", false, 0)]
    [InlineData("entering with two", true, 2)]
    [InlineData("a spell", true, 1)]
    [InlineData("plus counters", true, 0)]
    public void Flourishing_Defenses_make_an_elf_for_each_counter(string what, bool yes, int elves)
    {
        var game = Start(new Do("Foe", yes: yes));
        Play(game, "Flourishing Defenses", "{4}{G}");
        var foe = Foe(game, 9, 9);
        if (what == "three by wither") Hit(game, Put(game, "Boggart Ram-Gang", P1), foe, 3);
        if (what == "entering with two") As(game, "Chainbreaker", "{2}");
        if (what == "a spell") As(game, "Virulent Wound", "{B}");
        if (what == "plus counters") As(game, "Battlegrowth", "{G}");
        Assert.Equal(string.Join(", ", Enumerable.Repeat("1/1 Green Creature Elf Warrior", elves)), Made(game));
    }

    [Theory]
    [InlineData("two", true, 2)]
    [InlineData("two", false, 0)]
    [InlineData("noncombat", true, 0)]
    [InlineData("theirs", true, 0)]
    [InlineData("their planeswalker", true, 0)]
    public void Coastal_Piracy_offers_a_card_for_each_creature_that_connects(string what, bool yes, int drawn)
    {
        var game = Start(new Do("P1", yes: yes));
        Play(game, "Coastal Piracy", "{2}{U}{U}");
        var (a, b, foe) = (Mine(game), Mine(game, 5, 5), Foe(game));
        if (what == "two") Fight(game, [a, b]);
        if (what == "noncombat") Hit(game, a, P1, 2, false);
        if (what == "theirs") { Turn(game, P1); Fight(game, [foe]); Assert.Equal(18, Life(game)); }
        if (what.Contains("planeswalker")) { Against(game, P0, (a, TargetRef.Of(Walker(game, 5, P1)))); Declare(game, a); Blocks(game); Strike(game); Assert.Equal(3, Loyalty(game, Id(game, "Walker"))); }
        Assert.Equal((drawn, 0), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("dies", "{B}", 1)]
    [InlineData("dies", "{B}{G}", 1)]
    [InlineData("dies", "{G}", 0)]
    [InlineData("discarded", "{B}", 1)]
    [InlineData("milled", "{B}", 1)]
    [InlineData("token", "{B}", 0)]
    [InlineData("yours", "{B}", 0)]
    [InlineData("under your control", "{B}", 1)]
    [InlineData("declined", "{B}", 0)]
    public void Compost_offers_a_card_for_a_black_card_in_their_graveyard(string how, string cost, int drawn)
    {
        var game = Start(new Do("P1", yes: how != "declined"));
        Play(game, "Compost", "{1}{G}");
        var card = Body("Card", cost: cost);
        if (how is "dies" or "declined") Dies(game, Put(game, card, P1));
        if (how == "discarded") Discards(game, P1, Held(game, card, P1));
        if (how == "milled") { Top(game, card, P1); game.MoveToZone(game.State.Player(P1).Library[0], Zone.Graveyard); Settle(game); }
        if (how == "token") Dies(game, Put(game, card with { IsToken = true }, P1));
        if (how == "yours") Dies(game, Put(game, card, P0));
        if (how == "under your control") { var id = Put(game, card, P1); Give(game, id, P0); Dies(game, id); }
        Assert.Equal((drawn, 0), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Ox:3", "Pig:1", false, 1)]
    [InlineData("Ox:3", "Pig:3", false, 0)]
    [InlineData("Ox:1", "Pig:3", false, 0)]
    [InlineData("Ox:3", "Pig:1", true, 1)]
    [InlineData("Ox:1", "Pig:3", true, 0)]
    public void Sylvan_Echoes_draw_when_you_win_a_clash(string mine, string theirs, bool opponents, int drawn)
    {
        var game = Start();
        Play(game, "Sylvan Echoes", "{G}");
        Deck(game, mine);
        Deck(game, theirs, P1);
        if (opponents) Turn(game, P1);
        As(game, "Adder-Staff Boggart", "{1}{R}", by: opponents ? P1 : P0);
        Assert.Equal((drawn, 0), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("you", 1)]
    [InlineData("your creature", 1)]
    [InlineData("both", 1)]
    [InlineData("their creature", 0)]
    [InlineData("your artifact", 0)]
    [InlineData("their ability", 0)]
    [InlineData("yours", 0)]
    public void Reparations_offer_a_card_when_their_spell_targets_you_or_your_creature(string what, int drawn)
    {
        var aims = what switch { "you" => "P0", "your creature" or "their ability" or "yours" => "Mine", "both" => "Mine|P0", "their creature" => "Foe", _ => "Stone" };
        var game = Start(new Do(aims), new Do(aims));
        Play(game, "Reparations", "{1}{W}{U}");
        Mine(game, 9, 9); Foe(game, 9, 9); Stone(game);
        if (what is "you" or "your creature" or "their creature") As(game, "Lightning Bolt", "{R}", by: P1, settle: false);
        if (what == "both") As(game, "Electrolyze", "{1}{U}{R}", by: P1, settle: false);
        if (what == "your artifact") As(game, "Twiddle", "{U}", by: P1, settle: false);
        if (what == "yours") As(game, "Lightning Bolt", "{R}", settle: false);
        if (what == "their ability") { Put(game, "Prodigal Pyromancer", P1); Pay(game, Id(game, "Prodigal Pyromancer"), "{T}", by: P1, settle: false); }
        Assert.Equal(1 + drawn, Waiting(game));
        if (drawn > 0) ResolveTop(game);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("Mountain", true, 21)]
    [InlineData("Mountain", false, 20)]
    [InlineData("Volcanic Island", true, 21)]
    [InlineData("Plains", true, 20)]
    [InlineData("yours", true, 20)]
    public void Sanctimony_offers_a_life_when_they_tap_a_mountain_for_mana(string land, bool yes, int life)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Sanctimony", "{1}{W}");
        Taps(game, Put(game, land == "yours" ? "Mountain" : land, land == "yours" ? P0 : P1), land == "Volcanic Island" ? Color.Blue : null);
        Assert.Equal((life, 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Kithkin", false, true, 19)]
    [InlineData("Kithkin", true, true, 19)]
    [InlineData("Kithkin", true, false, 20)]
    [InlineData("Goblin", false, true, 20)]
    [InlineData("changeling", false, true, 19)]
    public void Quill_Slinger_Boggart_may_drain_for_any_kithkin_spell(string type, bool theirs, bool yes, int life)
    {
        var game = Start(new Do("P1", yes: yes));
        Assert.Equal("3/2", PT(game, Play(game, "Quill-Slinger Boggart", "{3}{B}")));
        if (theirs) Turn(game, P1);
        if (type == "changeling") As(game, "Avian Changeling", "{2}{W}"); else As(game, Body("Ox", type: type), "{1}{G}", by: theirs ? P1 : P0);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, "Foe")]
    [InlineData(false, "")]
    public void Giant_Ambush_Beetle_may_force_a_block(bool yes, string blocks)
    {
        var game = Start(new Do("Foe", yes: yes));
        Foe(game, 1, 9); Foe(game, 1, 9, "Other");
        var it = As(game, "Giant Ambush Beetle", "{3}{B}{R}");
        Assert.Equal("4/3 Haste", Is(game, it));
        Assert.True(For(game, Held(game, "Giant Ambush Beetle"), "{3}{G}{R}"));
        Assert.False(For(game, Held(game, "Giant Ambush Beetle"), "{3}{W}{R}"));
        Assert.Equal("Giant Ambush Beetle", Declare(game, it));
        Assert.Equal(blocks, Blocks(game));
    }

    [Theory]
    [InlineData("they fetch", true, 1)]
    [InlineData("they fetch", false, 0)]
    [InlineData("you make them", true, 1)]
    [InlineData("you fetch", true, 0)]
    public void Cosis_Trickster_may_grow_when_an_opponent_shuffles(string what, bool yes, int counters)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Play(game, "Cosi's Trickster", "{U}");
        Assert.Equal("1/1", PT(game, it));
        if (what == "they fetch") Pay(game, Put(game, "Evolving Wilds", P1), "{T}", by: P1);
        if (what == "you make them") Pay(game, Put(game, "Soldier of Fortune"), "{R}{T}");
        if (what == "you fetch") As(game, "Rampant Growth", "{1}{G}");
        Assert.Equal(counters, Counters(game, it));
    }

    [Theory]
    [InlineData("Creature", false, 1)]
    [InlineData("Creature", true, 1)]
    [InlineData("Artifact", false, 0)]
    public void Tangleroot_gives_green_to_who_casts_a_creature(string type, bool theirs, int green)
    {
        var game = Start();
        Play(game, "Tangleroot", "{3}");
        if (theirs) Turn(game, P1);
        Spell(game, "{1}", type, theirs ? P1 : P0, settle: false);
        Assert.Equal(1 + green, Waiting(game));
        if (green > 0) ResolveTop(game);
        var (caster, other) = theirs ? (P1, P0) : (P0, P1);
        Assert.Equal((green, green, 0), (game.State.Player(caster).Pool.Total, game.State.Player(caster).Pool.Colored.GetValueOrDefault(Color.Green), game.State.Player(other).Pool.Total));
    }

    [Theory]
    [InlineData("Cow,Ox,Pig", "Cow,Pig", "Ox")]
    [InlineData("", "", "Plains")]
    public void Chittering_Rats_make_the_opponent_put_back_a_card_of_their_choice(string hand, string left, string top)
    {
        var game = Start(new Do("Cow"), new Do("Ox"));
        Junk(game);
        foreach (var name in hand.Split(',', StringSplitOptions.RemoveEmptyEntries)) Junk(game, P1, name);
        Assert.Equal("2/2", PT(game, Play(game, "Chittering Rats", "{1}{B}{B}")));
        Assert.Equal((left, top, "Junk"), (HandOf(game, P1), Topmost(game, P1), HandOf(game)));
    }

    [Theory]
    [InlineData("Ox,Rock,Keep", "Keep", false)]
    [InlineData("Ox", "", false)]
    [InlineData("Ox,Keep", "Keep", true)]
    public void Bane_of_Bala_Ged_makes_the_defending_player_exile_two_permanents(string theirs, string left, bool walker)
    {
        var game = Start(new Do("Keep"), new Do("Walker|Ox|Rock"));
        Mine(game);
        foreach (var name in theirs.Split(',')) Put(game, Body(name), P1);
        var it = Play(game, "Bane of Bala Ged", "{7}");
        Assert.Equal("7/5", PT(game, it));
        if (walker) Against(game, P0, (it, TargetRef.Of(Walker(game, 3, P1))));
        Declare(game, it);
        Assert.Equal((left, "Bane of Bala Ged,Mine", Zone.Exile), (Board(game, P1), Board(game), In(game, Id(game, "Ox"))));
    }

    [Theory]
    [InlineData("Merfolk Branchwalker", false, "7/7")]
    [InlineData("Jadelight Ranger", false, "5/5")]
    [InlineData("Merfolk Branchwalker", true, "9/9")]
    public void Lurking_Chupacabra_shrinks_a_creature_of_theirs_for_each_exploration(string explorer, bool theirs, string size)
    {
        var game = Start(new Do("Mine|Foe"), new Do("Foe"));
        var (mine, foe) = (Mine(game, 9, 9), Foe(game, 9, 9));
        Assert.Equal("2/3", PT(game, Play(game, "Lurking Chupacabra", "{3}{B}")));
        if (theirs) Turn(game, P1);
        As(game, explorer, explorer[0] == 'M' ? "{1}{G}" : "{1}{G}{G}", by: theirs ? P1 : P0);
        Assert.Equal((size, "9/9"), (PT(game, foe), PT(game, mine)));
        Turn(game, P0);
        Assert.Equal("9/9", PT(game, foe));
    }

    [Theory]
    [InlineData("{1}{B}", "{1}{G}", "2/5")]
    [InlineData("{1}{R}", "{1}{B}", "3/6")]
    [InlineData("{B}{R}", "{1}{W}", "2/5")]
    [InlineData("{1}{G}", "{1}{W}", "1/4")]
    public void Righteous_Indignation_helps_the_blocker_of_each_black_or_red_creature(string first, string second, string size)
    {
        var game = Start();
        Play(game, "Righteous Indignation", "{2}{W}");
        var (a, b) = (Mine(game, cost: first), Mine(game, cost: second));
        var (guard, idle) = (Put(game, "Palace Guard", P1), Foe(game));
        Declare(game, a, b);
        Assert.Equal("Palace Guard", Blocks(game, (guard, a), (guard, b)));
        Assert.Equal((size, "2/2", "2/2", "2/2"), (PT(game, guard), PT(game, a), PT(game, b), PT(game, idle)));
        Turn(game, P1);
        Assert.Equal("1/4", PT(game, guard));
    }

    [Theory]
    [InlineData("Veteran Motorist", "3/4")]
    [InlineData("Mine", "2/3")]
    public void Veteran_Motorist_scries_and_improves_what_it_crews(string crew, string size)
    {
        var game = Start(new Do(crew));
        Mine(game);
        var it = Play(game, "Veteran Motorist", "{R}{W}");
        Assert.Equal(("3/1", "2"), (PT(game, it), Scried(game)));
        var (skiff, other) = (Put(game, "Sky Skiff"), Put(game, "Sky Skiff"));
        Pay(game, skiff, text: "crew", settle: false);
        Assert.Equal((crew == "Veteran Motorist", crew == "Mine"), (Tapped(game, it), Tapped(game, Id(game, "Mine"))));
        if (crew == "Veteran Motorist") { Assert.Equal(2, Waiting(game)); ResolveTop(game); }
        Settle(game);
        Assert.Equal(size, PT(game, skiff));
        game.Emit(new Untapped(it)); game.Emit(new Untapped(Id(game, "Mine")));
        Say(game, "", "Mine");
        Use(game, other, "crew");
        Assert.Equal("2/3", PT(game, other));
    }

    [Theory]
    [InlineData("attacks", "3/3")]
    [InlineData("blocks", "3/3")]
    [InlineData("attacks, the dinosaur gone", "3/3")]
    [InlineData("attacks against a dinosaur", "2/2")]
    [InlineData("blocks alone", "2/2")]
    public void Burning_Sun_Cavalry_grows_beside_a_dinosaur(string how, string size)
    {
        var game = Start();
        var it = Play(game, "Burning Sun Cavalry", "{1}{R}");
        Assert.Equal("2/2", PT(game, it));
        var foe = Foe(game, 1, 9, type: how.Contains("against") ? "Dinosaur" : "Bear");
        ObjectId? dino = how.Contains("against") || how.Contains("alone") ? null : Mine(game, type: "Dinosaur");
        if (how.StartsWith("blocks"))
        {
            Turn(game, P1);
            Declare(game, foe);
            Blocks(game, (it, foe));
        }
        else if (how.Contains("gone"))
        {
            game.Emit(new StepBegan(Step.DeclareAttackers, P0));
            game.Emit(new AttackersDeclared(P0, [it], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(it, TargetRef.Of(P1))));
            Before(game, () => game.MoveToZone(dino.Value, Zone.Graveyard));
        }
        else Declare(game, it);
        Assert.Equal(size, PT(game, it));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData("small", "4/3")]
    [InlineData("big", "2/3")]
    [InlineData("theirs", "2/3")]
    [InlineData("grown as it enters", "2/3")]
    [InlineData("under an anthem", "3/4")]
    public void Vicious_Clown_grows_as_another_small_creature_of_yours_enters(string what, string size)
    {
        var game = Start();
        var it = Play(game, "Vicious Clown", "{2}{R}");
        Assert.Equal("2/3", PT(game, it));
        if (what == "small") As(game, Body("Ox", 2, 9), "{1}{G}");
        if (what == "big") As(game, Body("Ox", 3, 1), "{1}{G}");
        if (what == "theirs") Come(game, Body("Ox"), P1);
        if (what == "grown as it enters") { Enter(game, "Master Biomancer"); Turn(game, P0); As(game, Body("Ox"), "{1}{G}"); Assert.Equal("4/4", PT(game, Id(game, "Ox"))); }
        if (what == "under an anthem") { Enter(game, "Glorious Anthem"); As(game, Body("Ox"), "{1}{G}"); }
        Assert.Equal(size, PT(game, it));
        Turn(game, P1);
        Assert.Equal(what == "under an anthem" ? "3/4" : "2/3", PT(game, it));
    }

    [Theory]
    [InlineData("yours", "3/4")]
    [InlineData("mana", "3/4")]
    [InlineData("twice", "4/4")]
    [InlineData("from the hand", "2/4")]
    [InlineData("theirs", "2/4")]
    [InlineData("no elemental", "2/4")]
    public void Ceaseless_Searblades_burn_hotter_as_you_use_elementals(string what, string size)
    {
        var game = Start();
        var it = Play(game, "Ceaseless Searblades", "{3}{R}");
        Assert.Equal("2/4", PT(game, it));
        var cur = Put(game, "Igneous Cur", what == "theirs" ? P1 : P0);
        if (what is "yours" or "twice") Pay(game, cur, "{1}{R}");
        if (what == "twice") Pay(game, cur, "{1}{R}");
        if (what == "mana") Taps(game, Put(game, "Leafkin Druid"));
        if (what == "from the hand") Pay(game, Held(game, "Lava Serpent"), "{2}");
        if (what == "theirs") Pay(game, cur, "{1}{R}", by: P1);
        if (what == "no elemental") Pay(game, Put(game, "Crystal Ball"), "{1}{T}");
        Assert.Equal(size, PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/4", PT(game, it));
    }

    [Theory]
    [InlineData("a spell", "4/3")]
    [InlineData("two spells", "7/3")]
    [InlineData("their own spell", "4/3")]
    [InlineData("combat", "1/3")]
    [InlineData("you", "1/3")]
    [InlineData("their creature", "1/3")]
    public void Chandras_Spitfire_flares_when_an_opponent_is_dealt_noncombat_damage(string what, string size)
    {
        var game = Start(new Do(what == "you" ? "P0" : what == "their creature" ? "Foe" : "P1"), new Do("P1"));
        Foe(game, 9, 9);
        var it = Play(game, "Chandra's Spitfire", "{2}{R}");
        Assert.Equal("1/3 Flying", Is(game, it));
        if (what != "combat") As(game, "Lightning Bolt", "{R}", by: what.Contains("own") ? P1 : P0);
        if (what == "two spells") As(game, "Lightning Bolt", "{R}");
        if (what == "combat") { Fight(game, [it]); Assert.Equal(19, Life(game, P1)); }
        Assert.Equal(size, PT(game, it));
        Turn(game, P1);
        Assert.Equal("1/3", PT(game, it));
    }

    [Theory]
    [InlineData("", "2/3")]
    [InlineData("Aurochs", "3/3")]
    [InlineData("Bull Aurochs,Avian Changeling", "4/3")]
    [InlineData("Ox", "2/3")]
    public void Aurochs_gets_one_for_each_other_attacking_aurochs(string beside, string size)
    {
        var game = Start();
        Mine(game, type: "Aurochs", name: "Home");
        var it = Play(game, "Aurochs", "{3}{G}");
        Assert.Equal("2/3 Trample", Is(game, it));
        var others = beside.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => x == "Ox" ? Mine(game) : Put(game, x)).ToArray();
        Declare(game, [it, .. others]);
        Assert.Equal(size, PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/3", PT(game, it));
    }

    [Theory]
    [InlineData("them", "1,1")]
    [InlineData("their planeswalker", "0,0")]
    [InlineData("you", "0,0")]
    [InlineData("you, cursed", "1,1")]
    public void Curse_of_Predation_grows_whatever_attacks_the_cursed(string whom, string counters)
    {
        var game = Start(new Do(whom.Contains("cursed") ? "P0" : "P1"));
        Play(game, "Curse of Predation", "{2}{G}");
        ObjectId[] both = whom.StartsWith("you") ? [Foe(game), Foe(game)] : [Mine(game), Mine(game)];
        var walker = Walker(game, 5, P1);
        if (whom.StartsWith("you")) Turn(game, P1);
        if (whom.Contains("planeswalker")) Against(game, P0, (both[0], TargetRef.Of(walker)));
        Declare(game, both);
        Assert.Equal(counters, Counted(game, "+1/+1", both));
    }

    [Theory]
    [InlineData("combat", "1,1,0")]
    [InlineData("noncombat", "0,0,0")]
    [InlineData("you", "0,0,0")]
    public void Curse_of_Stalked_Prey_grows_what_hurt_the_cursed_in_combat(string what, string counters)
    {
        var game = Start(new Do("P1"));
        Play(game, "Curse of Stalked Prey", "{1}{R}");
        ObjectId[] all = what == "you" ? [Foe(game), Foe(game), Foe(game)] : [Mine(game), Mine(game), Mine(game)];
        var wall = Put(game, Body("Wall", 0, 9), what == "you" ? P0 : P1);
        if (what == "you") Turn(game, P1);
        if (what == "noncombat") Hit(game, all[0], P1, 2, false);
        else Fight(game, all, (wall, all[2]));
        Assert.Equal(counters, Counted(game, "+1/+1", all));
    }

    [Fact]
    public void Tui_and_La_Moon_and_Ocean_draw_as_they_tap_and_grow_as_they_untap()
    {
        var game = Start();
        var it = Play(game, "Tui and La, Moon and Ocean", "{3}{U}");
        Assert.Equal("3/3", PT(game, it));
        Declare(game, it);
        Assert.Equal((1, 0), (Hand(game), Counters(game, it)));
        Turn(game, P0, Step.Untap, Step.Main1);
        Assert.Equal((1, "4/4", false), (Hand(game), PT(game, it), Tapped(game, it)));
        Tire(game, Mine(game));
        Turn(game, P0, Step.Untap, Step.Main1);
        Assert.Equal((1, "4/4"), (Hand(game), PT(game, it)));
    }

    [Theory]
    [InlineData("played", 1)]
    [InlineData("fetched", 1)]
    [InlineData("theirs", 1)]
    [InlineData("in their turn", 0)]
    [InlineData("no land", 0)]
    public void Foe_liage_grows_for_any_land_in_your_turn(string what, int counters)
    {
        var game = Start();
        var it = Play(game, "Foe-liage", "{3}{G}");
        Assert.Equal("3/3", PT(game, it));
        if (what == "in their turn") Turn(game, P1);
        if (what == "played") PlayLand(game, "Forest");
        if (what == "fetched") As(game, "Rampant Growth", "{1}{G}");
        if (what is "theirs") Enter(game, "Plains", P1);
        if (what == "in their turn") Enter(game, "Forest");
        if (what == "no land") Come(game, Body("Ox"));
        Assert.Equal(counters, Counters(game, it));
    }

    [Theory]
    [InlineData("Usher of the Fallen", "{1}{W}", false, 1)]
    [InlineData("Duskwielder", "{1}", false, 1)]
    [InlineData("Igneous Cur", "{1}{R}", false, 0)]
    [InlineData("Usher of the Fallen", "{1}{W}", true, 0)]
    public void Frenzied_Raider_grows_as_you_boast(string boaster, string mana, bool theirs, int counters)
    {
        var game = Start();
        var it = Play(game, "Frenzied Raider", "{1}{R}");
        Assert.Equal("2/2", PT(game, it));
        var (by, whose) = (Put(game, boaster, theirs ? P1 : P0), theirs ? P1 : P0);
        if (theirs) Turn(game, P1);
        Declare(game, by);
        Pay(game, by, mana, by: whose, settle: false);
        Assert.Equal(1 + counters, Waiting(game));
        ResolveTop(game);
        Assert.Equal(counters, Counters(game, it));
    }

    [Fact]
    public void Quagmire_Lamprey_shrinks_each_creature_that_blocks_it()
    {
        var game = Start();
        var it = Play(game, "Quagmire Lamprey", "{2}{B}");
        Assert.Equal("1/1", PT(game, it));
        ObjectId[] foes = [Foe(game), Foe(game), Foe(game)];
        var mine = Mine(game);
        Declare(game, it, mine);
        Blocks(game, (foes[0], it), (foes[1], it), (foes[2], mine));
        Assert.Equal(("1,1,0", "1/1 1/1 2/2"), (Counted(game, "-1/-1", foes), PTs(game, foes)));
    }

    [Fact]
    public void Venerated_Teacher_gives_two_levels_to_your_creatures_with_level_up()
    {
        var game = Start();
        ObjectId[] all = [Put(game, "Coralhelm Commander"), Put(game, "Caravan Escort"), Mine(game), Put(game, "Coralhelm Commander", P1)];
        var it = Play(game, "Venerated Teacher", "{2}{U}");
        Assert.Equal(("2/2", "2,2,0,0,0"), (PT(game, it), Counted(game, "level", [.. all, it])));
        Assert.Equal("3/3 Flying", $"{PT(game, all[0])} {All(game, all[0], "Flying")}");
        Assert.Equal("2/2 2/2", PTs(game, all[1], all[3]));
    }

    [Theory]
    [InlineData("theirs", "0:1")]
    [InlineData("yours", "1:0")]
    [InlineData("theirs under your control", "1:0")]
    [InlineData("in the next turn", "0:0")]
    [InlineData("at once", "0:1")]
    public void Virulent_Wound_poisons_the_controller_when_it_dies(string what, string poison)
    {
        var game = Start(new Do("Target"));
        var id = what == "yours" ? Mine(game, 3, 3, "Target") : Foe(game, 3, what == "at once" ? 1 : 3, "Target");
        As(game, "Virulent Wound", "{B}");
        if (what != "at once") Assert.Equal("2/2", PT(game, id));
        if (what.Contains("control")) Give(game, id, P0);
        if (what == "in the next turn") Turn(game, P1);
        if (what != "at once") Dies(game, id);
        Assert.Equal(poison, $"{Poison(game)}:{Poison(game, P1)}");
    }

    [Fact]
    public void Rakshasa_Vizier_grows_by_the_cards_exiled_from_your_graveyard()
    {
        var game = Start(new Do("Ox|Cow|Pig"));
        var it = Play(game, "Rakshasa Vizier", "{2}{B}{G}{U}");
        Assert.Equal("4/4", PT(game, it));
        foreach (var name in new[] { "Ox", "Cow", "Pig" }) Grave(game, Body(name));
        var theirs = Grave(game, Body("Ox"), P1);
        game.MoveToZone(theirs, Zone.Exile);
        game.MoveToZone(Mine(game), Zone.Exile);
        Settle(game);
        Assert.Equal(0, Counters(game, it));
        As(game, "Treasure Cruise", "{4}{U}", settle: false);
        Assert.Equal((2, 0), (Waiting(game), Buried(game)));
        ResolveTop(game);
        Assert.Equal((3, "7/7"), (Counters(game, it), PT(game, it)));
        game.MoveToZone(Grave(game, Body("Hen")), Zone.Hand);
        Settle(game);
        Assert.Equal(3, Counters(game, it));
    }

    [Theory]
    [InlineData("{3}{G}{G}{G}", "4/4")]
    [InlineData("{G}{G}{G}", "1/1")]
    public void Stumpsquall_Hydra_takes_x_counters(string mana, string size)
    {
        var game = Start();
        var mine = Mine(game);
        var it = As(game, "Stumpsquall Hydra", mana, settle: false);
        ResolveTop(game);
        Assert.Equal("1/1", PT(game, it));
        Settle(game);
        Assert.Equal((size, "2/2"), (PT(game, it), PT(game, mine)));
    }

    [Fact]
    public void Keldon_Firebombers_leave_each_player_three_lands_of_their_choice()
    {
        var game = Start(new Do("Forest|Savannah"), new Do("Plains"));
        foreach (var name in new[] { "Forest", "Savannah", "Tundra", "Island", "Swamp" }) Tire(game, Put(game, name));
        foreach (var name in new[] { "Plains", "Savannah", "Swamp", "Island" }) Put(game, name, P1);
        Stone(game);
        Assert.Equal("3/3", PT(game, Play(game, "Keldon Firebombers", "{3}{R}{R}")));
        Assert.Equal(3, game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.Types.Contains("Land")));
        Assert.Equal(3, game.State.Battlefield.Count(x => x.Controller == P1));
        Assert.Equal(1, On(game, "Stone"));
        var few = Start();
        foreach (var name in new[] { "Plains", "Swamp", "Island" }) Put(few, name, P1);
        Enter(few, "Keldon Firebombers");
        Assert.Equal("Island,Plains,Swamp", Board(few, P1));
    }

    [Theory]
    [InlineData(3, 3, 1, 1)]
    [InlineData(4, 3, 2, 3)]
    [InlineData(2, 3, 2, 1)]
    [InlineData(1, 1, 0, 0)]
    public void Tectonic_Hellion_takes_two_lands_of_whoever_has_the_most(int mine, int theirs, int mineLeft, int theirsLeft)
    {
        var game = Start();
        var it = Play(game, "Tectonic Hellion", "{5}{R}{R}");
        Assert.Equal("8/5 Haste", Is(game, it));
        for (var i = 0; i < mine; i++) Put(game, "Forest");
        for (var i = 0; i < theirs; i++) Put(game, "Plains", P1);
        Declare(game, it);
        Assert.Equal((mineLeft, theirsLeft), (On(game, "Forest"), On(game, "Plains", P1)));
    }

    [Theory]
    [InlineData("unblocked", 1)]
    [InlineData("trampling", 1)]
    [InlineData("noncombat", 0)]
    public void Drinker_of_Sorrow_costs_a_permanent_for_its_combat_damage(string what, int lost)
    {
        var game = Start(new Do("Stone"));
        Stone(game); Stone(game);
        var it = Play(game, "Drinker of Sorrow", "{2}{B}");
        Assert.Equal("5/3", PT(game, it));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        if (what == "unblocked") Fight(game, [it]);
        if (what == "trampling") { Say(game, "", "Drinker of Sorrow"); As(game, "Rancor", "{G}"); Say(game, "", "Stone"); Assert.Equal(it, On(game, Id(game, "Rancor"))); Fight(game, [it], (foe, it)); }
        if (what == "noncombat") Hit(game, it, P1, 5, false);
        Assert.Equal(3 + (what == "trampling" ? 1 : 0) - lost, Board(game).Split(',').Length);
        Turn(game, P1);
        Declare(game, other);
        Assert.Equal("", Blocks(game, (Put(game, "Drinker of Sorrow"), other)));
    }

    [Theory]
    [InlineData("you play", false)]
    [InlineData("an effect", true)]
    [InlineData("they play", true)]
    public void City_of_Traitors_is_sacrificed_when_you_play_another_land(string what, bool stays)
    {
        var game = Start();
        var it = PlayLand(game, "City of Traitors");
        Assert.Equal(Zone.Battlefield, In(game, it));
        Taps(game, it);
        Assert.Equal((2, 2), (game.P0().Pool.Total, game.P0().Pool.Colorless));
        Turn(game, what == "they play" ? P1 : P0);
        if (what == "you play") PlayLand(game, "Forest");
        if (what == "an effect") As(game, "Rampant Growth", "{1}{G}");
        if (what == "they play") Land(game, Held(game, "Plains", P1), P1);
        Assert.Equal(stays ? Zone.Battlefield : Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("theirs", "Graveyard")]
    [InlineData("yours", "Graveyard")]
    [InlineData("regenerating", "Graveyard")]
    [InlineData("Darksteel Myr", "Battlefield")]
    [InlineData("not hurt", "Battlefield")]
    public void Death_Pits_of_Rath_destroy_each_damaged_creature(string what, string zone)
    {
        var game = Start();
        Play(game, "Death Pits of Rath", "{3}{B}{B}");
        var source = Foe(game, name: "Source");
        var id = what switch { "theirs" or "not hurt" => Foe(game, 9, 9), "yours" => Mine(game, 9, 9), "regenerating" => Put(game, "Drudge Skeletons"), _ => Put(game, what) };
        if (what == "regenerating") { Count(game, id, "+1/+1", 5); Pay(game, id, "{B}"); }
        if (what == "Darksteel Myr") Count(game, id, "+1/+1", 5);
        if (what != "not hurt") Hit(game, source, id, 1);
        else Hit(game, source, P0, 1);
        Assert.Equal((zone, Zone.Battlefield), (Zones(game, id), In(game, source)));
    }

    [Theory]
    [InlineData("theirs", "", "Target")]
    [InlineData("theirs, with a hand", "Keep,Target", "Junk")]
    [InlineData("theirs under your control", "Keep,Target", "Junk")]
    [InlineData("gone", "Junk,Keep", "")]
    public void Dinrova_Horror_returns_a_permanent_and_its_owner_discards(string what, string hand, string buried)
    {
        var game = Start(new Do("Target"), new Do("Junk|Target"));
        var target = Put(game, Thing("Target", "{2}", "Artifact"), P1);
        if (what.Contains("control")) Give(game, target, P0);
        if (what != "theirs") { Junk(game, P1); Junk(game, P1, "Keep"); }
        var it = Play(game, "Dinrova Horror", "{4}{U}{B}", settle: false);
        ResolveTop(game);
        Assert.Equal("4/4", PT(game, it));
        if (what == "gone") game.MoveToZone(target, Zone.Exile);
        Settle(game);
        Assert.Equal(("", hand, buried), (HandOf(game), HandOf(game, P1), GraveOf(game, P1)));
    }

    [Fact]
    public void Dinrova_Horror_takes_itself_when_nothing_else_is_there()
    {
        var game = Start(new Do("Keep"));
        Junk(game);
        var it = Play(game, "Dinrova Horror", "{4}{U}{B}", settle: false);
        Junk(game, P0, "Keep");
        Settle(game);
        Assert.Equal((Zone.Hand, "Dinrova Horror,Junk"), (In(game, it), HandOf(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Riftsweeper_shuffles_a_face_up_exiled_card_into_its_owners_library(bool theirs)
    {
        var game = Start(new Do(theirs ? "Ox" : "Ancestral Vision"));
        var ox = Put(game, Body("Ox"), P1, Zone.Exile);
        var vision = Held(game, "Ancestral Vision");
        As(game, vision, "{U}", "suspend");
        Assert.Equal(4, Counters(game, vision, "time"));
        Top(game, Body("Hidden"));
        Declare(game, Put(game, "Bomat Courier"));
        Strike(game);
        game.Emit(new StepBegan(Step.Main2, P0));
        var (mine, yours) = (Library(game), Library(game, P1));
        Assert.Equal("2/2", PT(game, Play(game, "Riftsweeper", "{1}{G}")));
        Assert.Equal("Ancestral Vision,Ox", Offer(game));
        Assert.Equal(theirs ? "Library,Exile" : "Exile,Library", Zones(game, ox, vision));
        Assert.Equal((theirs ? 0 : 1, theirs ? 1 : 0), (Library(game) - mine, Library(game, P1) - yours));
        Assert.Equal((!theirs, theirs), (Shuffled(game), Shuffled(game, P1)));
    }

    [Fact]
    public void Cheering_Fanatic_makes_spells_of_the_named_card_cheaper_this_turn()
    {
        var game = Start(new Do(says: "Think Twice"));
        var it = Play(game, "Cheering Fanatic", "{1}{R}");
        Assert.Equal("2/2", PT(game, it));
        var (named, other) = (Held(game, "Think Twice"), Held(game, "Reach Through Mists"));
        var (theirs, colored) = (Held(game, "Think Twice", P1), Held(game, Trick("{2}", "Instant")));
        Assert.False(For(game, named, "{U}"));
        game.CardNamed = Named;
        Declare(game, it);
        Assert.True(For(game, named, "{U}"));
        Assert.False(For(game, named, "{1}"));
        Assert.False(For(game, other, ""));
        Assert.False(For(game, colored, "{1}"));
        Assert.True(For(game, theirs, "{U}", by: P1));
        Assert.True(For(game, Grave(game, "Think Twice"), "{1}{U}"));
        As(game, named, "{U}");
        Turn(game, P1);
        Assert.False(For(game, theirs, "{U}", by: P1));
    }

    [Theory]
    [InlineData("Bear", 2)]
    [InlineData("Wizard", 1)]
    [InlineData("Goblin", 0)]
    public void Pol_Jamaar_Illusionist_draws_for_each_creature_of_the_chosen_type(string type, int drawn)
    {
        var game = Start(new Do(says: type));
        Mine(game); Mine(game); Foe(game); Foe(game, type: "Goblin");
        var it = Play(game, "Pol Jamaar, Illusionist", "{4}{U}{U}");
        Assert.Equal(("4/5 Flying", drawn), (Is(game, it), Hand(game)));
    }

    [Theory]
    [InlineData("P0", 2, 0, Color.Blue)]
    [InlineData("P1", 0, 2, Color.Red)]
    public void Stadium_Vendors_give_a_player_two_mana_of_a_color_that_player_chooses(string who, int mine, int theirs, Color color)
    {
        var game = Start(new Do(says: "blue"), new Do(says: "red"));
        Say(game, "choose a player", who == "P0" ? "A" : "B");
        Assert.Equal("3/3", PT(game, Play(game, "Stadium Vendors", "{3}{R}")));
        Assert.Equal((mine, theirs), (game.P0().Pool.Total, game.P1().Pool.Total));
        Assert.Equal(2, game.State.Player(who == "P0" ? P0 : P1).Pool.Colored.GetValueOrDefault(color));
    }

    [Theory]
    [InlineData(1, 1, 1, 0)]
    [InlineData(0, 1, 0, 0)]
    [InlineData(2, 0, 2, 0)]
    public void Fanatic_of_the_Harrowing_draws_if_you_discarded(int mine, int theirs, int mineLeft, int theirsLeft)
    {
        var game = Start();
        for (var i = 0; i < mine; i++) Junk(game);
        for (var i = 0; i < theirs; i++) Junk(game, P1);
        Assert.Equal("2/2", PT(game, Play(game, "Fanatic of the Harrowing", "{3}{B}")));
        Assert.Equal((mineLeft, theirsLeft), (Hand(game), Hand(game, P1)));
        Assert.Equal((Math.Min(mine, 1), theirs), (Buried(game), Buried(game, P1)));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("small", 1)]
    [InlineData("big", 0)]
    [InlineData("theirs", 0)]
    public void Splitskin_Doll_keeps_the_card_beside_another_small_creature(string beside, int hand)
    {
        var game = Start();
        if (beside == "small") Mine(game, 2, 9);
        if (beside == "big") Mine(game, 3, 1);
        if (beside == "theirs") Foe(game);
        Assert.Equal("2/1", PT(game, Play(game, "Splitskin Doll", "{1}{W}")));
        Assert.Equal((hand, 1 - hand, 39), (Hand(game), Buried(game), Library(game)));
    }

    [Theory]
    [InlineData(false, "{1}", true, 18)]
    [InlineData(true, "{1}", true, 18)]
    [InlineData(false, "", true, 20)]
    [InlineData(false, "{1}", false, 20)]
    public void Lightning_Rift_deals_two_for_one_mana_when_a_player_cycles(bool theirs, string mana, bool yes, int life)
    {
        var game = Start(new Do("P1", yes: yes));
        Play(game, "Lightning Rift", "{1}{R}");
        var by = theirs ? P1 : P0;
        Pay(game, Held(game, "Lonely Sandbar", by), "{U}", by: by, settle: false);
        Waiting(game);
        Pool(game, mana);
        Settle(game);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
        Assert.Equal(mana != "" && !yes ? 1 : 0, game.P0().Pool.Total);
        if (life == 18) { Discards(game, P0); Assert.Equal(18, Life(game, P1)); }
    }

    [Theory]
    [InlineData("{2}{R}", true, "Keep")]
    [InlineData("{1}{R}", true, "Keep,Plains,Savannah")]
    [InlineData("{2}{W}", true, "Keep,Plains,Savannah")]
    [InlineData("{2}{R}", false, "Keep,Plains,Savannah")]
    public void Numot_the_Devastator_destroys_two_lands_for_three_mana(string mana, bool yes, string left)
    {
        var game = Start(new Do("Savannah|Plains", yes: yes));
        foreach (var name in new[] { "Savannah", "Plains" }) Put(game, name, P1);
        Put(game, Thing("Keep", "", "Land"), P1);
        var it = Play(game, "Numot, the Devastator", "{3}{U}{R}{W}");
        Assert.Equal("6/6 Flying", Is(game, it));
        Declare(game, it);
        Blocks(game);
        game.Emit(new StepBegan(Step.CombatDamage, P0));
        game.DealDamage(it, TargetRef.Of(P1), 6, true);
        Waiting(game);
        Pool(game, mana);
        Settle(game);
        Assert.Equal((left, 14), (Board(game, P1), Life(game, P1)));
    }

    [Theory]
    [InlineData("{1}{G}", "Battlefield,Graveyard,Graveyard")]
    [InlineData("{1}{B}", "Battlefield,Battlefield,Battlefield")]
    public void Grave_Peril_falls_with_the_first_nonblack_creature(string cost, string zones)
    {
        var game = Start();
        var early = Mine(game);
        var it = Play(game, "Grave Peril", "{1}{B}");
        var ox = As(game, Body("Ox", cost: cost), cost);
        Assert.Equal(zones, Zones(game, early, it, ox));
    }

    [Fact]
    public void Grave_Peril_takes_only_one_of_two_and_spares_all_once_gone()
    {
        var game = Start();
        var it = Enter(game, "Grave Peril");
        var (a, b) = (Foe(game), Foe(game));
        Settle(game);
        Assert.Equal(1, game.State.Battlefield.Count(x => x.Controller == P1));
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.NotEqual(In(game, a), In(game, b));
        var second = Enter(game, "Grave Peril");
        var c = Foe(game, name: "Last");
        Before(game, () => game.MoveToZone(second, Zone.Graveyard));
        Assert.Equal(Zone.Battlefield, In(game, c));
    }

    [Theory]
    [InlineData(false, 0, 3)]
    [InlineData(true, 3, 0)]
    public void Standstill_gives_three_cards_to_the_opponents_of_who_breaks_it(bool theirs, int mine, int yours)
    {
        var game = Start();
        var it = Play(game, "Standstill", "{1}{U}");
        Spell(game, "{1}", by: theirs ? P1 : P0, settle: false);
        Assert.Equal(2, Waiting(game));
        Spell(game, "{1}", by: theirs ? P1 : P0, settle: false);
        Assert.Equal(4, Waiting(game));
        ResolveTop(game);
        Assert.Equal((Zone.Graveyard, mine, yours), (In(game, it), Hand(game), Hand(game, P1)));
        Settle(game);
        Assert.Equal((mine, yours), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("creature", true, "Crypt Lurker", "Ox,Rock", 1)]
    [InlineData("itself", true, "", "Ox,Rock", 1)]
    [InlineData("card", true, "Crypt Lurker,Mine", "Rock", 1)]
    [InlineData("card", false, "Crypt Lurker,Mine", "Ox,Rock", 0)]
    public void Crypt_Lurker_draws_for_a_creature_sacrificed_or_a_creature_card_discarded(string what, bool yes, string board, string hand, int drawn)
    {
        var game = Start(new Do(what == "itself" ? "Crypt Lurker" : "Mine|Ox", says: what == "card" ? "discard" : "sacrifice", yes: yes, few: !yes));
        if (what != "itself") Mine(game);
        Held(game, Body("Ox")); Junk(game, P0, "Rock");
        Play(game, "Crypt Lurker", "{3}{B}");
        Assert.Equal((board, string.Join(",", hand.Split(',').Concat(Enumerable.Repeat("Forest", drawn)).Order())), (Board(game), HandOf(game)));
    }

    [Fact]
    public void Crypt_Lurker_cannot_discard_another_card()
    {
        var game = Start(new Do(says: "discard"));
        Junk(game); Junk(game);
        var it = Put(game, "Crypt Lurker");
        Assert.Equal("3/4", PT(game, it));
        Before(game, () => game.MoveToZone(it, Zone.Exile));
        Assert.Equal("Junk,Junk", HandOf(game));
    }

    [Theory]
    [InlineData(3, true, 1, 1)]
    [InlineData(1, true, 1, 0)]
    [InlineData(2, false, 2, 0)]
    public void Skywarp_Skaab_draws_for_two_creature_cards_exiled(int creatures, bool yes, int left, int drawn)
    {
        var game = Start(new Do(yes: yes, few: !yes));
        for (var i = 0; i < creatures; i++) Grave(game, Body("Ox"));
        var other = Grave(game, Trick());
        var theirs = Grave(game, Body("Cow"), P1);
        Assert.Equal("2/5 Flying", Is(game, Play(game, "Skywarp Skaab", "{3}{U}{U}")));
        Assert.Equal((left + 1, drawn, "Graveyard,Graveyard"), (Buried(game), Hand(game), Zones(game, other, theirs)));
    }

    [Theory]
    [InlineData("{2}", true, 2)]
    [InlineData("{1}", true, 1)]
    [InlineData("", true, 0)]
    [InlineData("{2}", false, 0)]
    public void Minds_Eye_draws_for_one_mana_for_each_card_they_draw(string mana, bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Mind's Eye", "{5}");
        game.Draw(P1, 2);
        Assert.Equal(2, Waiting(game));
        Pool(game, mana);
        Settle(game);
        Assert.Equal((drawn, 2), (Hand(game), Hand(game, P1)));
        Pool(game, "{5}");
        Draws(game, 1);
        Assert.Equal((drawn + 1, 5), (Hand(game), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("Target", "{1}", true, 1)]
    [InlineData("Azorius Aethermage", "{1}", true, 1)]
    [InlineData("token", "{1}", true, 1)]
    [InlineData("Target", "", true, 0)]
    [InlineData("Target", "{1}", false, 0)]
    [InlineData("theirs", "{1}", true, 0)]
    [InlineData("from the graveyard", "{1}", true, 0)]
    public void Azorius_Aethermage_draws_for_one_mana_when_a_permanent_returns_to_your_hand(string what, string mana, bool yes, int drawn)
    {
        var game = Start(new Do(what == "Azorius Aethermage" ? what : "Target", yes: yes));
        var it = Play(game, "Azorius Aethermage", "{1}{W}{U}");
        Assert.Equal("1/1", PT(game, it));
        if (what == "token") Token(game, name: "Target");
        else if (what == "theirs") Foe(game, name: "Target");
        else if (what.Contains("graveyard")) Grave(game, Body("Target"));
        else Mine(game, name: "Target");
        if (what.Contains("graveyard")) As(game, "Regrowth", "{1}{G}", settle: false); else As(game, "Unsummon", "{U}", settle: false);
        ResolveTop(game);
        Pool(game, mana);
        Settle(game);
        Assert.Equal(drawn, HandOf(game).Split(',').Count(x => x == "Forest"));
    }

    [Theory]
    [InlineData("yours", "{3}", true, 23, 0)]
    [InlineData("a token", "{1}{W}", true, 22, 0)]
    [InlineData("yours", "{3}", false, 20, 3)]
    [InlineData("theirs", "{3}", true, 20, 3)]
    public void Vigil_for_the_Lost_gains_the_x_you_pay(string what, string mana, bool yes, int life, int left)
    {
        var game = Start(new Do(yes: yes, number: yes ? null : 0));
        Play(game, "Vigil for the Lost", "{3}{W}");
        var id = what == "yours" ? Mine(game) : what == "theirs" ? Foe(game) : Token(game);
        game.MoveToZone(id, Zone.Graveyard);
        Waiting(game);
        Pool(game, mana);
        Settle(game);
        Assert.Equal((life, left), (Life(game), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("P1", "21:19")]
    [InlineData("gone", "20:20")]
    public void Fear_of_Lost_Teeth_bites_as_it_dies(string aim, string lives)
    {
        var game = Start(new Do(aim == "gone" ? "Foe" : aim));
        var foe = Foe(game, 5, 5);
        var it = Play(game, "Fear of Lost Teeth", "{B}");
        Assert.Equal("1/1 Black Creature Enchantment Nightmare", Looks(game, it));
        game.MoveToZone(it, Zone.Graveyard);
        Before(game, () => { if (aim == "gone") game.MoveToZone(foe, Zone.Exile); });
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("Agent Maria Hill", "3/2", 1)]
    [InlineData("Mine", "2/1", 0)]
    [InlineData("no teamwork", "2/1", 0)]
    [InlineData("attacks", "2/1", 0)]
    public void Agent_Maria_Hill_learns_from_teamwork(string who, string size, int drawn)
    {
        var game = Start(new Do(who == "Mine" ? "Mine|Foe" : "Agent Maria Hill|Foe", no: who == "no teamwork" ? "teamwork" : null));
        Foe(game);
        Mine(game);
        var it = Play(game, "Agent Maria Hill", "{W}");
        Assert.Equal("2/1", PT(game, it));
        if (who == "attacks") Declare(game, it);
        else
        {
            Say(game, "target", "Foe");
            As(game, "Cruel Alliance", "{2}{B}", settle: false);
            Assert.Equal((who == "Agent Maria Hill", who == "Mine"), (Tapped(game, it), Tapped(game, Id(game, "Mine"))));
            Assert.Equal(1 + drawn, Waiting(game));
            Settle(game);
        }
        Assert.Equal((size, drawn), (PT(game, it), Hand(game)));
    }

    [Theory]
    [InlineData("Ox:1", false)]
    [InlineData("Savannah", false)]
    [InlineData("Ox:1", true)]
    public void Clockwork_Percussionist_lets_you_play_the_top_card_until_your_next_turn_ends(string card, bool theirTurn)
    {
        var game = Start();
        var it = Play(game, "Clockwork Percussionist", "{R}");
        Assert.Equal("1/1 Haste", Is(game, it));
        var top = Deck(game, card)[0];
        if (theirTurn) Turn(game, P1);
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, top));
        if (!theirTurn) { Assert.True(Playable(game, top, "{1}")); Turn(game, P1); }
        Turn(game, P0);
        Assert.True(Playable(game, top, "{1}"));
        if (card != "Savannah") Assert.False(Playable(game, top));
        Turn(game, P1);
        Assert.False(Playable(game, top, "{1}"));
        Turn(game, P0);
        Assert.False(Playable(game, top, "{1}"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Barishi_goes_into_exile_and_your_creature_cards_into_the_library(bool gone)
    {
        var game = Start();
        ObjectId[] cards = [Grave(game, Body("Ox")), Grave(game, Body("Cow")), Grave(game, Trick()), Grave(game, Body("Pig"), P1)];
        var it = Play(game, "Barishi", "{2}{G}{G}");
        Assert.Equal("4/3", PT(game, it));
        game.MoveToZone(it, Zone.Graveyard);
        Before(game, () => { if (gone) game.MoveToZone(it, Zone.Hand); });
        Assert.Equal(("Library,Library,Graveyard,Graveyard", gone ? Zone.Hand : Zone.Exile, true), (Zones(game, cards), In(game, it), Shuffled(game)));
    }

    [Fact]
    public void Gloom_Sower_drains_for_each_creature_that_blocks_it()
    {
        var game = Start();
        var it = Play(game, "Gloom Sower", "{5}{B}{B}");
        Assert.Equal("8/6", PT(game, it));
        ObjectId[] foes = [Foe(game), Foe(game)];
        Declare(game, it);
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        game.Emit(new BlockersDeclared(P1, [(foes[0], it), (foes[1], it)]));
        Before(game, () => game.MoveToZone(foes[0], Zone.Exile));
        Assert.Equal("24:16", Lives(game));
    }

    [Fact]
    public void Shroudstomper_drains_and_draws_entering_and_attacking()
    {
        var game = Start();
        var it = Play(game, "Shroudstomper", "{3}{W}{W}{B}{B}");
        Assert.Equal(("5/5 Deathtouch", "22:18", 1), (Is(game, it), Lives(game), Hand(game)));
        Declare(game, it);
        Assert.Equal(("24:16", 2, 0), (Lives(game), Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("discard", "{2}", "", "Smoky Lounge // Misty Salon", 2)]
    [InlineData("pay", "{2}", "Junk", "Smoky Lounge // Misty Salon", 0)]
    [InlineData("neither", "{2}", "Junk", "", 2)]
    [InlineData("can't", "{1}", "", "", 1)]
    public void Anthropede_destroys_a_room_for_a_card_or_two_mana(string how, string mana, string hand, string destroyed, int left)
    {
        var game = Start(new Do("Smoky Lounge // Misty Salon|Smoky Lounge|Junk", yes: how != "neither", says: how == "discard" ? "discard" : "{2}", few: how == "neither"));
        if (how != "can't") Junk(game);
        Put(game, "Smoky Lounge // Misty Salon", P1);
        Charm(game, P1);
        var it = Play(game, "Anthropede", "{3}{G}", settle: false);
        ResolveTop(game);
        Assert.Equal("3/4 Reach", Is(game, it));
        Pool(game, mana);
        ResolveTop(game);
        Assert.Equal((destroyed != "" ? 1 : 0, 2), (game.State.Stack.Count, game.State.Battlefield.Count(x => x.Controller == P1)));
        Settle(game);
        Assert.Equal((hand, destroyed, left), (HandOf(game), GraveOf(game, P1), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("scry", "4/3 FirstStrike")]
    [InlineData("twice", "6/3 FirstStrike")]
    [InlineData("theirs", "2/3")]
    [InlineData("surveil", "2/3")]
    public void Flamespeaker_Adept_flares_with_each_scry(string what, string shape)
    {
        var game = Start();
        var it = Play(game, "Flamespeaker Adept", "{2}{R}");
        Assert.Equal("2/3", Is(game, it));
        if (what != "surveil") As(game, "Opt", "{U}", by: what == "theirs" ? P1 : P0);
        if (what == "twice") As(game, "Opt", "{U}");
        if (what == "surveil") Enter(game, "Rubblebelt Maverick");
        Assert.Equal(shape, Is(game, it));
        Turn(game, P1);
        Assert.Equal("2/3", Is(game, it));
    }

    [Theory]
    [InlineData(20, 4)]
    [InlineData(1, 4)]
    public void Touch_of_the_Eternal_makes_your_life_the_number_of_your_permanents(int life, int permanents)
    {
        var game = Start();
        Mine(game); Stone(game); Token(game); Foe(game);
        Play(game, "Touch of the Eternal", "{5}{W}{W}");
        Gain(game, life - 20);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(life, Life(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((permanents, 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(-15, 7, "27:27")]
    [InlineData(3, -5, "23:23")]
    public void Arbiter_of_Knollridge_raises_all_to_the_highest_life(int mine, int theirs, string lives)
    {
        var game = Start();
        Gain(game, mine); Gain(game, theirs, P1);
        Assert.Equal("5/5 Vigilance", Is(game, Play(game, "Arbiter of Knollridge", "{6}{W}")));
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Eater_of_Days_skips_your_next_two_turns()
    {
        var game = Start();
        var it = Play(game, "Eater of Days", "{4}");
        Assert.Equal("9/8 Flying,Trample", Is(game, it));
        game.MoveToZone(it, Zone.Exile);
        var before = game.Log.Count;
        game.Run(maxTurns: 8);
        Assert.StartsWith("P1,P1,P1,P0,P1,P0", string.Join(",", game.Log.Skip(before).OfType<TurnBegan>().Select(x => $"{x.Player}")));
    }

    [Theory]
    [InlineData(true, "{3}", false)]
    [InlineData(true, "{2}", true)]
    [InlineData(false, "{2}", true)]
    [InlineData(false, "{3}", false)]
    public void Nether_Void_counters_each_spell_unless_three_more_are_paid(bool theirs, string rest, bool countered)
    {
        var game = Start();
        Play(game, "Nether Void", "{3}{B}");
        var who = theirs ? P1 : P0;
        if (theirs) Turn(game, P1);
        var ox = As(game, Body("Ox"), "{1}{G}", by: who, settle: false);
        Assert.Equal(2, Waiting(game));
        Pool(game, rest, who);
        Settle(game);
        Assert.Equal((countered ? Zone.Graveyard : Zone.Battlefield, countered ? 2 : 0), (In(game, ox), game.State.Player(who).Pool.Total));
    }

    [Fact]
    public void Nether_Void_ends_the_older_world()
    {
        var game = Start();
        var old = Put(game, "Nether Void", P1);
        var it = Enter(game, "Nether Void");
        Assert.Equal("Graveyard,Battlefield", Zones(game, old, it));
    }

    [Theory]
    [InlineData("{2}", true, 20)]
    [InlineData("{1}", true, 18)]
    [InlineData("{2}", false, 18)]
    public void Death_Charmer_makes_the_controller_of_what_it_hurt_pay(string mana, bool yes, int life)
    {
        var game = Start(second: new Do(yes: yes));
        var it = Play(game, "Death Charmer", "{2}{B}");
        Assert.Equal("2/2", PT(game, it));
        var foe = Foe(game, 0, 2);
        Hit(game, it, foe, 1);
        Assert.Equal(20, Life(game, P1));
        Declare(game, it);
        Blocks(game, (foe, it));
        game.DealDamage(it, TargetRef.Of(foe), 2, true);
        Waiting(game);
        Pool(game, mana, P1);
        Settle(game);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("they discard", 20, 0)]
    [InlineData("they don't", 15, 1)]
    [InlineData("they can't", 15, 0)]
    [InlineData("yours", 20, 1)]
    public void Painful_Quandary_costs_an_opponent_a_card_or_five_life(string what, int life, int hand)
    {
        var game = Start(second: new Do(yes: what == "they discard", few: what != "they discard"));
        Play(game, "Painful Quandary", "{3}{B}{B}");
        if (what != "they can't") Junk(game, P1, "Keep");
        Spell(game, "{1}", by: what == "yours" ? P0 : P1);
        Assert.Equal((20, life, hand), (Life(game), Life(game, P1), Hand(game, P1)));
    }

    [Theory]
    [InlineData("{1}", true, true, 0, 0)]
    [InlineData("{1}", false, true, 1, 1)]
    [InlineData("", true, true, 1, 0)]
    [InlineData("", true, false, 0, 0)]
    public void Rhystic_Study_offers_a_card_unless_they_pay(string mana, bool pays, bool draws, int drawn, int left)
    {
        var game = Start(new Do(yes: draws), new Do(yes: pays));
        Play(game, "Rhystic Study", "{2}{U}");
        Spell(game, "{1}");
        Assert.Equal(0, Hand(game));
        Spell(game, "{1}", by: P1, settle: false);
        Waiting(game);
        Pool(game, mana, P1);
        ResolveTop(game);
        Assert.Equal((drawn, left), (Hand(game), game.P1().Pool.Total));
    }

    [Theory]
    [InlineData(true, "Creature", "{1}", "Foe,Ox,Stone")]
    [InlineData(true, "Creature", "", "Foe,Ox")]
    [InlineData(true, "Artifact", "", "Foe,Ox,Stone")]
    [InlineData(false, "Creature", "", "Foe,Stone")]
    public void Aether_Barrier_costs_a_permanent_or_a_mana_for_a_creature_spell(bool theirs, string type, string mana, string board)
    {
        var game = Start(new Do("Aether Barrier"), new Do("Stone"));
        var it = Play(game, "Aether Barrier", "{2}{U}");
        Foe(game); Stone(game, P1);
        if (theirs) Turn(game, P1);
        var who = theirs ? P1 : P0;
        As(game, Thing("Ox", "{1}", type), "{1}", by: who, settle: false);
        Waiting(game);
        Pool(game, mana, who);
        Settle(game);
        Assert.Equal((board, theirs ? Zone.Battlefield : Zone.Graveyard), (Board(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData(3, true, true, 1)]
    [InlineData(3, false, false, 3)]
    [InlineData(1, true, false, 1)]
    public void Avatar_of_Discord_wants_two_cards(int hand, bool yes, bool stays, int left)
    {
        var game = Start(new Do(yes: yes, few: !yes));
        for (var i = 0; i < hand; i++) Junk(game);
        var it = As(game, "Avatar of Discord", "{B}{R}{B}", settle: false);
        ResolveTop(game);
        Assert.Equal("5/3 Flying", Is(game, it));
        Settle(game);
        Assert.Equal((stays ? Zone.Battlefield : Zone.Graveyard, left), (In(game, it), Hand(game)));
        Assert.False(For(game, Held(game, "Avatar of Discord"), "{B}{R}{G}"));
    }

    [Theory]
    [InlineData("Fiery Temper", false)]
    [InlineData("Junk", true)]
    public void Anje_Falkenrath_untaps_when_you_discard_a_card_with_madness(string card, bool tapped)
    {
        var game = Start(new Do("P1|" + card));
        var it = Play(game, "Anje Falkenrath", "{1}{B}{R}");
        Assert.Equal("1/3 Haste", Is(game, it));
        if (card == "Junk") Junk(game); else Held(game, card);
        Assert.Single(Abilities(game, it));
        game.Take(Abilities(game, it)[0], P0);
        Assert.Equal((true, 0), (Tapped(game, it), Hand(game)));
        Settle(game);
        Assert.Equal((tapped, 1), (Tapped(game, it), Hand(game)));
        Assert.Equal(!tapped, Abilities(game, it).Count > 0);
    }

    [Fact]
    public void Anje_Falkenrath_ignores_their_madness()
    {
        var game = Start();
        var it = Enter(game, "Anje Falkenrath");
        Tire(game, it);
        Discards(game, P1, Held(game, "Fiery Temper", P1));
        Assert.True(Tapped(game, it));
        Discards(game, P0, Held(game, "Fiery Temper"));
        Assert.False(Tapped(game, it));
    }

    [Theory]
    [InlineData("Summoner's Pact", false)]
    [InlineData("Summoner's Pact", true)]
    [InlineData("Pact of Negation", false)]
    [InlineData("Pact of Negation", true)]
    [InlineData("Slaughter Pact", true)]
    public void A_pact_is_due_though_the_card_it_moved_has_moved_again(string pact, bool again)
    {
        var game = Start(new Do("Foe"));
        Foe(game);
        var ox = Top(game, Body("Ox", cost: "{G}"));
        ObjectId? spell = pact == "Pact of Negation" ? Spell(game, "{1}", by: P1, settle: false) : null;
        if (spell is not null) Say(game, "", "Trick");
        As(game, pact, "");
        if (pact[1] == 'u') { Assert.Equal(Zone.Hand, In(game, ox)); if (again) As(game, ox, "{G}"); }
        else { var moved = spell ?? Id(game, "Foe"); Assert.Equal(Zone.Graveyard, In(game, moved)); if (again) game.MoveToZone(moved, Zone.Exile); Settle(game); }
        Turn(game, P1, Step.Upkeep);
        Assert.False(game.State.Over);
        Turn(game, P0, Step.Upkeep);
        Assert.True(game.State.Over);
    }

    [Theory]
    [InlineData("Profane Memento", "Planar Cleansing", "{3}{W}{W}{W}")]
    [InlineData("Skola Grovedancer", "Day of Judgment", "{2}{W}{W}")]
    public void What_sees_cards_come_from_anywhere_does_not_look_back(string card, string sweep, string mana)
    {
        foreach (var first in new[] { true, false })
        {
            var game = Start();
            ObjectId Victim() => card[0] == 'P' ? Foe(game) : Put(game, "Dryad Arbor");
            var early = first ? Victim() : (ObjectId?)null;
            var it = Enter(game, card);
            var victim = early ?? Victim();
            Dies(game, Victim());
            Assert.Equal(21, Life(game));
            As(game, sweep, mana);
            Assert.Equal(("Graveyard,Graveyard", 21), (Zones(game, it, victim), Life(game)));
        }
    }

    [Fact]
    public void Warped_Devotion_asks_a_card_for_each_permanent_returned_even_with_itself()
    {
        var game = Start();
        foreach (var who in new[] { P0, P1, P1, P1 }) Junk(game, who);
        Mine(game); Foe(game); Foe(game);
        Enter(game, "Warped Devotion");
        As(game, "Evacuation", "{3}{U}{U}");
        Assert.Equal((1, 1, 3, 2), (Hand(game), Buried(game) - 1, Hand(game, P1), Buried(game, P1)));
        As(game, "Upheaval", "{4}{U}{U}");
        Assert.Equal((1, 3), (Hand(game), Buried(game) - 1));
    }

    [Fact]
    public void Azorius_Aethermage_sees_those_returned_with_it_and_what_they_controlled()
    {
        var game = Start(new Do("Lent"));
        var lent = Mine(game, name: "Lent");
        Give(game, lent, P1);
        Enter(game, "Azorius Aethermage");
        As(game, "Unsummon", "{U}", settle: false);
        ResolveTop(game);
        Pool(game, "{1}");
        Settle(game);
        Assert.Equal("Forest,Lent", HandOf(game));
        Mine(game); Foe(game);
        As(game, "Evacuation", "{3}{U}{U}", settle: false);
        ResolveTop(game);
        Assert.Equal(2, game.State.Stack.Count);
        Pool(game, "{2}");
        Settle(game);
        Assert.Equal(6, Hand(game));
    }

    [Theory]
    [InlineData("Fecundity", 1, 20)]
    [InlineData("Vigil for the Lost", 0, 23)]
    public void What_sees_a_creature_die_sees_one_swept_away_with_it(string card, int drawn, int life)
    {
        foreach (var first in new[] { true, false })
        {
            var game = Start();
            if (first) Mine(game);
            Enter(game, card);
            if (!first) Mine(game);
            As(game, "Planar Cleansing", "{3}{W}{W}{W}", settle: false);
            ResolveTop(game);
            Pool(game, "{3}");
            Settle(game);
            Assert.Equal(("", drawn, life), (Board(game), Hand(game), Life(game)));
        }
    }

    [Fact]
    public void Tapping_to_pay_for_a_spell_is_tapping_for_mana()
    {
        var game = Start();
        Enter(game, "Treasure Nabber");
        Enter(game, "Sanctimony");
        Turn(game, P1);
        foreach (var name in new[] { "Sol Ring", "Mountain", "City of Brass" }) Put(game, name, P1);
        As(game, Trick("{2}{R}{R}"), "", by: P1);
        Assert.Equal(("City of Brass,Mountain", "21:19", 1), (Board(game, P1), Lives(game), On(game, "Sol Ring")));
    }
}
