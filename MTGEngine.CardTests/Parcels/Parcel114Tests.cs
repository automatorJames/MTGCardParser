using System.Text.RegularExpressions;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 114: what triggers as something enters, attacks, dies, is cast, drawn or discarded, and makes tokens, damage, cards, life or counters in a number to be counted.</summary>
public sealed class Parcel114Tests : CardPlay
{
    /// <summary>
    /// Answers in turn: the modes with <paramref name="modes"/>' words ("tap|draw"), each choice of objects with the names in the next part of <paramref name="aims"/>
    /// ("Foe|Mine;Rock", "-" for none), each other choice with <paramref name="says"/>' ("red;blue", "=Shock" for a card name). A name that isn't offered fails the play.
    /// </summary>
    sealed class Mind(string aims = "", string modes = "", string says = "", string no = null, int? number = null, bool yes = true, int times = int.MaxValue) : IDecisionMaker
    {
        readonly Queue<string> _modes = Parts(modes, '|'), _aims = Parts(aims, ';'), _says = Parts(says, ';');
        readonly int _wanted = modes.Split('|').Length;
        int _chosen = 1, _times = times;

        static Queue<string> Parts(string all, char by) => new(all.Split(by, StringSplitOptions.RemoveEmptyEntries));

        public Do Rest { get; } = new(no: no, number: number, yes: yes);

        /// <summary>What each choice of objects offered, as names in order.</summary>
        public List<string> Seen { get; } = [];
        public List<string> Options { get; } = [];
        public List<string> Asked { get; } = [];

        public void Aim(string next) => _aims.Enqueue(next);

        static string NameOf(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value)?.Card.Name.Split(" // ")[0] : "?";

        static int Find(ChooseOne one, string words) => one.Options.FindIndex(x => x.Contains(words, StringComparison.OrdinalIgnoreCase));

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case YesNo { Prompt: "Choose another mode?" }:
                    return new DecisionResponse(Yes: _chosen++ < _wanted);
                case YesNo asked:
                    Asked.Add(asked.Prompt);
                    if (_times-- <= 0)
                        return new DecisionResponse();
                    return Rest.Decide(state, decision);
                case ChooseOne one when one.Prompt.StartsWith("Choose a mode"):
                    Options.Add(string.Join(" / ", one.Options));
                    if (_modes.Count == 0)
                        return Rest.Decide(state, decision);
                    Assert.True(Find(one, _modes.Peek()) >= 0, $"no mode \"{_modes.Peek()}\" among {Options[^1]}");
                    return DecisionResponse.Choose(Find(one, _modes.Dequeue()));
                case ChooseOne one:
                    Options.Add(string.Join(" / ", one.Options));
                    if (_says.Count == 0)
                        return Rest.Decide(state, decision);
                    var said = _says.Dequeue();
                    if (said[0] == '=' && one.AnyName is not null)
                        return new DecisionResponse(Text: said[1..]);
                    Assert.True(Find(one, said) >= 0, $"no \"{said}\" among {Options[^1]} ({one.Prompt})");
                    return DecisionResponse.Choose(Find(one, said));
                case ChooseTargets targets:
                    Seen.Add(string.Join("|", targets.Candidates.Select(x => NameOf(state, x)).Order(StringComparer.Ordinal)));
                    if (_aims.Count == 0)
                        return Rest.Decide(state, decision);
                    var names = _aims.Dequeue().Split('|');
                    if (names is ["-"])
                        return DecisionResponse.Of(Array.Empty<TargetRef>());
                    List<TargetRef> picked = [];
                    foreach (var name in names)
                    {
                        var at = targets.Candidates.FindIndex(x => NameOf(state, x) == name && !picked.Contains(x));
                        Assert.True(at >= 0, $"no {name} among {Seen[^1]} ({targets.Prompt})");
                        picked.Add(targets.Candidates[at]);
                    }
                    return DecisionResponse.Of(picked);
                default:
                    return Rest.Decide(state, decision);
            }
        }
    }

    static Game Open(Mind me = null, Mind them = null)
    {
        (me, them) = (me ?? new Mind(), them ?? new Mind());
        var game = Start(me, them);
        // A fight tells the attackers and blockers to the decision makers it finds here.
        _agents.Remove(game);
        _agents.Add(game, [me.Rest, them.Rest]);
        game.CardNamed = Named;
        return game;
    }

    /// <summary>"Foe 3/3 Zombie black {3}" (a green 2/2 Bear for {1}{G} unless said), "Rock is Artifact {2}", or a card of the corpus ("Umaro; Raging Yeti").</summary>
    static CardDefinition Card(string name)
    {
        if (Regex.Match(name, @"^(\S+) is ([\w-]+)(?: (\{\S+))?$") is { Success: true } thing)
            return Thing(thing.Groups[1].Value, thing.Groups[3].Success ? thing.Groups[3].Value : "{2}", thing.Groups[2].Value.Split('-'));
        if (Regex.Match(name, @"^(\S+) (\d+)/(\d+)(?: ([A-Z][\w-]+))?(?: (\{\S+))?(?: \+([\w,]+))?$") is not { Success: true } made)
            return Named(name.Replace(";", ","));
        return Cards.Vanilla(made.Groups[1].Value, made.Groups[5].Success ? made.Groups[5].Value : "{1}{G}", int.Parse(made.Groups[2].Value), int.Parse(made.Groups[3].Value), made.Groups[4].Success ? made.Groups[4].Value.Split('-') : ["Bear"])
            with { Keywords = made.Groups[6].Success ? [.. made.Groups[6].Value.Split(',')] : [] };
    }

    /// <summary>Puts down what is listed, in this order: "2 tapped Forest, their Foe 2/2, grave Shock, their hand Forest, exiled Opt, top Shock".</summary>
    static ObjectId[] Lay(Game game, string board)
    {
        List<ObjectId> all = [];
        foreach (var item in board.Split(", ", StringSplitOptions.RemoveEmptyEntries))
        {
            var (who, zone, times, tapped, top, rest) = (P0, Zone.Battlefield, 1, false, false, item);
            for (var more = true; more;)
            {
                var word = rest.Split(' ')[0];
                switch (word)
                {
                    case "their": who = P1; break;
                    case "grave": zone = Zone.Graveyard; break;
                    case "exiled": zone = Zone.Exile; break;
                    case "hand": zone = Zone.Hand; break;
                    case "top": top = true; break;
                    case "tapped": tapped = true; break;
                    default:
                        if (!(more = int.TryParse(word, out var number)))
                            continue;
                        times = number;
                        break;
                }
                rest = rest[(word.Length + 1)..];
            }
            for (var i = 0; i < times; i++)
            {
                all.Add(top ? Top(game, Card(rest), who) : Put(game, Card(rest), who, zone));
                if (tapped)
                    game.Emit(new Tapped(all[^1]));
            }
        }
        if (game.State.Stack.Count == 0)
            Settle(game);
        return [.. all];
    }

    /// <summary>The way to cast a card with just this mana: for its mana cost, or "alt", "back", "flashback" and the like.</summary>
    static CastSpell Way(Game game, ObjectId card, string mana, string way = "", PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card && way switch
        {
            "" => x.Alternative == -1,
            "alt" => x.Alternative is >= 0 and < Game.BackAlternative,
            "back" => x.Alternative == Game.BackFaceCast,
            _ => Game.AlternativeName(x.Alternative)?.Contains(way) == true,
        });
    }

    /// <summary>Casts a card for just this mana, and sees that less isn't enough (unless <paramref name="more"/>: with X or a cost beyond the least).</summary>
    static ObjectId Buy(Game game, ObjectId card, string mana, string way = "", PlayerId? by = null, bool more = false, bool settle = true, int left = 0)
    {
        foreach (var less in more ? [] : TooLittle(mana))
            Assert.True(Way(game, card, less, way, by) is null, $"castable for {less}");
        var cast = Way(game, card, mana, way, by);
        Assert.True(cast is not null, $"not castable for {mana} {way}");
        game.Take(cast, by ?? P0);
        Assert.Equal(left, game.State.Player(by ?? P0).Pool.Total);
        if (settle)
            Settle(game);
        return card;
    }

    static ObjectId Buy(Game game, string card, string mana, string way = "", PlayerId? by = null, bool more = false, bool settle = true, int left = 0) =>
        Buy(game, Put(game, card, by, Zone.Hand), mana, way, by, more, settle, left);

    static void Draw(Game game, PlayerId who, int cards = 1)
    {
        game.Draw(who, cards);
        Settle(game);
    }

    static int Scried(Game game, PlayerId? who = null) => game.Log.OfType<Scryed>().Where(x => !x.Surveil && x.Player == (who ?? P0)).Sum(x => x.Top.Count + x.Bottom.Count);

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join("|", ids.Select(x => game.State.Object(x).Card.Name.Split(" // ")[0]).Order(StringComparer.Ordinal));

    static string HandOf(Game game, PlayerId? who = null) => Names(game, game.State.Player(who ?? P0).Hand);

    static string LastOf(Game game, int count, PlayerId? who = null) => Names(game, game.State.Player(who ?? P0).Library.TakeLast(count));

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    /// <summary>Turns cards of a library into nothing: it holds this many afterwards.</summary>
    static void Leave(Game game, int cards, PlayerId? who = null)
    {
        foreach (var id in game.State.Player(who ?? P0).Library.Skip(cards).ToList())
            game.MoveToZone(id, Zone.Exile);
    }

    static ObjectId One(Game game, string card) => Lay(game, card).Single();

    /// <summary>Ends the turn and goes on to this step of a player's next one; whatever that player controls is untapped and may attack.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        // What the untap step asks for day and night.
        typeof(Game).GetField("_spellsLastTurn", Hidden).SetValue(game, game.State.ThisTurnEventList.OfType<SpellCast>().Count(x => x.Item.Controller == game.State.ActivePlayer));
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new SummoningSicknessCleared(player));
        foreach (var mine in game.State.Battlefield.Where(x => x.Controller == player && x.Tapped).ToList())
            game.Emit(new Untapped(mine.Id));
        foreach (var step in steps)
            Combat(game, step, []);
        if (steps.Length == 0)
            game.Emit(new StepBegan(Step.Main1, player));
    }

    /// <summary>Declares these attackers, and says who attacks.</summary>
    static string Attacks(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        return Names(game, game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Id));
    }

    /// <summary>The rest of a combat begun with <see cref="Attacks"/>.</summary>
    static void Strike(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, [], blocks);
        game.Emit(new CombatEnded());
    }

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order(StringComparer.Ordinal));

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static int Energy(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Energy;

    static int Loyalty(Game game, ObjectId walker) => Counters(game, walker, "loyalty");

    static bool Goaded(Game game, ObjectId id) => game.State.Temporary.Any(x => x.Target == id && x.Restrictions?.Contains("Goaded") == true && x.ActiveIn(game.State));

    static void SetLife(Game game, int life, PlayerId? of = null) => game.Emit(new LifeChanged(of ?? P0, life - Life(game, of), "play"));

    /// <summary>Lets the next coin fall so.</summary>
    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won)
            game.Rng.Next();
    }

    /// <summary>Casts a card in whatever way it is offered, with plenty of mana.</summary>
    static void CastIt(Game game, ObjectId card, PlayerId? by = null, bool settle = true)
    {
        Mana(game, 4, by);
        game.Emit(new PriorityGiven(by ?? P0));
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card), by ?? P0);
        if (settle)
            Settle(game);
    }

    [Theory]
    [InlineData("Shiny Impetus", "Foe", 16, 20)]
    [InlineData("Shiny Impetus", "Mine", 20, 16)]
    public void Shiny_Impetus_sends_its_creature_to_attack_and_makes_you_a_Treasure(string name, string who, int mine, int theirs)
    {
        var game = Open(new Mind(who));
        var all = Lay(game, "Mine 2/2, their Foe 2/2");
        Buy(game, name, "{2}{R}");
        var it = who == "Foe" ? all[1] : all[0];
        Assert.Equal("4/4", PT(game, it));
        Turn(game, who == "Foe" ? P1 : P0);
        Assert.Equal(who, Attacks(game));
        Strike(game);
        Assert.Equal((mine, theirs, "Colorless Artifact Treasure", ""), (Life(game), Life(game, P1), Made(game), Made(game, P1)));
    }

    [Fact]
    public void Meatsqueak_Hoard_Lord_finds_Food_once_a_turn_when_another_creature_dies()
    {
        var game = Open();
        var squirrel = Buy(game, "Meatsqueak, Hoard Lord", "{2}{G}");
        var all = Lay(game, "Mine 2/2, their Foe 2/2, their Other 2/2");
        Assert.Equal("2/3", PT(game, squirrel));
        Dies(game, all[0]);
        Dies(game, all[1]);
        Assert.Equal("Colorless Artifact Food", Made(game));
        Turn(game, P1);
        Dies(game, all[2]);
        Assert.Equal(2, On(game, "Food"));
        SetLife(game, 10);
        Pay(game, Tokens(game)[0].Id, "{2}{T}");
        Assert.Equal((13, 1), (Life(game), On(game, "Food")));
        Turn(game, P0);
        Dies(game, squirrel);
        Assert.Equal(1, On(game, "Food"));
    }

    [Theory]
    [InlineData("Meatsqueak, Hoard Lord", 6, "2/3")]
    [InlineData("Meatsqueak, Hoard Lord", 7, "5/6")]
    [InlineData("Meatsqueak, Hoard Lord", 15, "8/9")]
    public void Meatsqueak_Hoard_Lord_grows_Squirrels_for_every_seven_Foods(string name, int foods, string size)
    {
        var game = Open();
        var squirrel = Put(game, name);
        var all = Lay(game, "Bear 2/2, their Foe 2/3 Squirrel");
        for (var i = 0; i < foods; i++)
            Put(game, Thing("Bread", "{1}", "Artifact") with { Subtypes = ["Food"] }, P0);
        Put(game, Thing("Bread", "{1}", "Artifact") with { Subtypes = ["Food"] }, P1);
        Assert.Equal((size, "2/2", "2/3"), (PT(game, squirrel), PT(game, all[0]), PT(game, all[1])));
    }

    [Fact]
    public void Trove_of_Temptation_draws_an_attack_and_makes_a_Treasure_each_turn()
    {
        var game = Open();
        Buy(game, "Trove of Temptation", "{3}{R}");
        Begin(game, Step.End);
        Assert.Equal("Colorless Artifact Treasure", Made(game));
        Lay(game, "their Foe 2/2, their Other 2/2");
        Turn(game, P1);
        Attacks(game);
        Assert.Equal(1, game.State.Battlefield.Count(x => x.Attacking));
        Strike(game);
        Begin(game, Step.End, P1);
        Assert.Equal(("18:20", 1, 0), (Lives(game), Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData("The Balrog of Moria", true, "Exile,Exile,Battlefield")]
    [InlineData("The Balrog of Moria", false, "Graveyard,Battlefield,Battlefield")]
    public void The_Balrog_of_Moria_takes_a_creature_along_when_it_dies(string name, bool yes, string zones)
    {
        var me = new Mind("Foe", yes: yes);
        var game = Open(me);
        var balrog = Buy(game, name, "{4}{B}{B}{R}");
        Assert.Equal(("8/8", true, true), (PT(game, balrog), Has(game, balrog, "Trample"), Has(game, balrog, "Haste")));
        var all = Lay(game, "their Foe 2/2, Mine 2/2");
        Dies(game, balrog);
        Assert.Equal((zones, yes ? "Foe" : ""), (Zones(game, balrog, all[0], all[1]), string.Join(",", me.Seen)));
    }

    [Fact]
    public void The_Balrog_of_Moria_is_cycled_for_two_Treasures()
    {
        var game = Open();
        Put(game, "The Balrog of Moria", P1);
        Put(game, "The Balrog of Moria");
        Pay(game, Put(game, "Magmakin Artillerist", zone: Zone.Hand), "{1}{R}");
        Assert.Empty(Tokens(game));
        var balrog = Put(game, "The Balrog of Moria", zone: Zone.Hand);
        Pay(game, balrog, "{3}{R}");
        Assert.Equal((Zone.Graveyard, 2, "Colorless Artifact Treasure; Colorless Artifact Treasure"), (In(game, balrog), Hand(game), Made(game)));
    }

    [Fact]
    public void Don_Andres_the_Renegade_leads_stolen_creatures()
    {
        var game = Open(new Mind("Foe"));
        var andres = Buy(game, "Don Andres, the Renegade", "{1}{U}{B}{R}");
        var all = Lay(game, "their Foe 2/2, Mine 2/2");
        Cast(game, "Act of Treason");
        Assert.Equal(("4/4 Green Creature Bear Pirate", true, true, "2/2", "4/3"), (Looks(game, all[0]), Has(game, all[0], "Menace"), Has(game, all[0], "Deathtouch"), PT(game, all[1]), PT(game, andres)));
        Turn(game, P1);
        Assert.Equal(("2/2 Green Creature Bear", false), (Looks(game, all[0]), Has(game, all[0], "Menace")));
    }

    [Theory]
    [InlineData("Don Andres, the Renegade", "Opt", 2)]
    [InlineData("Don Andres, the Renegade", "Foe 2/2", 0)]
    public void Don_Andres_the_Renegade_is_paid_for_stolen_noncreature_spells(string name, string card, int treasures)
    {
        var game = Open();
        Put(game, name);
        var loot = One(game, $"their top {card}");
        Cast(game, "Stolen Goods");
        Assert.Equal((Zone.Exile, 0), (In(game, loot), Tokens(game).Count));
        CastIt(game, loot);
        Assert.Equal((treasures, treasures), (On(game, "Treasure"), Tokens(game).Count(x => x.Tapped)));
        Assert.Equal(card == "Opt" ? Zone.Graveyard : Zone.Battlefield, In(game, loot));
        Cast(game, "Opt", P1);
        Assert.Equal((treasures, 0), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Nesting_Bot_starts_its_engines_and_leaves_a_Servo()
    {
        var game = Open();
        var bot = Buy(game, "Nesting Bot", "{W}");
        var foe = One(game, "their Foe 2/2");
        Assert.Equal((1, "1/1"), (game.P0().Speed, PT(game, bot)));
        for (var speed = 2; speed <= 4; speed++)
        {
            Assert.Equal("1/1", PT(game, bot));
            Hit(game, foe, P1, 1);
            Hit(game, foe, P1, 1);
            Assert.Equal(speed, game.P0().Speed);
            Turn(game, P1);
            Hit(game, foe, P1, 1);
            Assert.Equal(speed, game.P0().Speed);
            Turn(game, P0);
        }
        Assert.Equal("2/1", PT(game, bot));
        Dies(game, bot);
        Assert.Equal("1/1 Colorless Artifact Creature Servo", Made(game));
    }

    [Fact]
    public void Xyris_the_Writhing_Storm_hatches_a_Snake_for_each_further_card()
    {
        var game = Open();
        var xyris = Buy(game, "Xyris, the Writhing Storm", "{2}{G}{U}{R}");
        Assert.Equal(("3/5", true), (PT(game, xyris), Has(game, xyris, "Flying")));
        Draw(game, P1, 2);
        Draw(game, P0, 1);
        Assert.Equal("1/1 Green Creature Snake; 1/1 Green Creature Snake", Made(game));
        Turn(game, P1, Step.Draw);
        Assert.Equal((3, 2), (Hand(game, P1), Tokens(game).Count));
        Draw(game, P1);
        Assert.Equal(3, Tokens(game).Count);
        Turn(game, P0);
        Fight(game, [xyris]);
        Assert.Equal((17, 4, 7, 6), (Life(game, P1), Hand(game), Hand(game, P1), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Goblin Marshal", 6, Zone.Battlefield, 2)]
    [InlineData("Goblin Marshal", 5, Zone.Graveyard, 4)]
    public void Goblin_Marshal_brings_two_Goblins_and_leaves_two(string name, int mountains, Zone after, int goblins)
    {
        var game = Open();
        var marshal = Buy(game, name, "{4}{R}{R}");
        Assert.Equal(("3/3", "1/1 Red Creature Goblin; 1/1 Red Creature Goblin"), (PT(game, marshal), Made(game)));
        Lay(game, $"{mountains} Mountain");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(2, Tokens(game).Count);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((after, goblins), (In(game, marshal), Tokens(game).Count));
    }

    [Fact]
    public void Blessed_Sanctuary_shields_from_all_but_combat_and_sends_Unicorns()
    {
        var game = Open();
        Buy(game, "Blessed Sanctuary", "{3}{W}{W}");
        var all = Lay(game, "Mine 2/5, their Foe 2/5");
        Assert.Equal("2/2 White Creature Unicorn", Made(game));
        Cast(game, "Raise the Alarm");
        Assert.Equal((3, 0), (Tokens(game).Count, Tokens(game, P1).Count));
        Hit(game, all[1], P0, 3, combat: false);
        Hit(game, all[1], all[0], 2);
        Hit(game, all[0], all[1], 1);
        Assert.Equal((20, 0, 1), (Life(game), Damage(game, all[0]), Damage(game, all[1])));
        Hit(game, all[1], P0, 3);
        Hit(game, all[1], P1, 4, combat: false);
        Assert.Equal("17:16", Lives(game));
    }

    [Fact]
    public void Kinbinding_grows_your_creatures_by_those_that_came_this_turn()
    {
        var game = Open();
        var all = Lay(game, "Mine 2/2, their Foe 2/2");
        Turn(game, P1);
        Turn(game, P0);
        Buy(game, "Kinbinding", "{3}{W}{W}");
        Assert.Equal("2/2", PT(game, all[0]));
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(("3/3", "2/2", "2/2 White Green Creature Kithkin"), (PT(game, all[0]), PT(game, all[1]), Made(game)));
        One(game, "their Other 2/2");
        Assert.Equal("3/3", PT(game, all[0]));
        One(game, "New 2/2");
        Assert.Equal("4/4", PT(game, all[0]));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(("2/2", 1), (PT(game, all[0]), Tokens(game).Count));
    }

    [Fact]
    public void Namor_Atlantean_King_calls_Merfolk_with_noncreature_spells()
    {
        var game = Open();
        var namor = Buy(game, "Namor, Atlantean King", "{1}{W}{U}");
        Assert.Equal(("2/2", true, 0), (PT(game, namor), Has(game, namor, "Flying"), Tokens(game).Count));
        Cast(game, Bear);
        Cast(game, "Opt", P1);
        Assert.Empty(Tokens(game));
        Cast(game, "Opt");
        Assert.Equal("1/1 Blue Creature Merfolk", Made(game));
    }

    [Theory]
    [InlineData("Namor, Atlantean King", 15, "2/2,4/2,2/2")]
    [InlineData("Namor, Atlantean King", 20, "2/2,2/2,2/2")]
    public void Namor_Atlantean_King_leads_the_attack_on_the_healthier(string name, int life, string sizes)
    {
        var game = Open();
        var namor = Put(game, name);
        var all = Lay(game, "Mine 2/2, Home 2/2");
        SetLife(game, life);
        Assert.Equal("Mine|Namor, Atlantean King", Attacks(game, namor, all[0]));
        Assert.Equal(sizes, string.Join(",", new[] { namor, all[0], all[1] }.Select(x => PT(game, x))));
        Strike(game);
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, all[0]));
    }

    [Fact]
    public void Ant_Man_Elusive_Avenger_slips_past_the_strong_and_makes_as_many_Treasures()
    {
        var game = Open();
        var ant = Buy(game, "Ant-Man, Elusive Avenger", "{1}{U}{R}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("1/2", PT(game, ant));
        var all = Lay(game, "their Foe 2/1, their Small 1/1");
        Fight(game, [ant], (all[1], ant));
        Assert.Equal((20, 0, Zone.Graveyard), (Life(game, P1), Tokens(game).Count, In(game, all[1])));
        Turn(game, P0);
        Count(game, ant, "+1/+1", 2);
        var big = One(game, "their Big 4/4");
        Fight(game, [ant], (big, ant));
        Assert.Equal((17, "Colorless Artifact Treasure; Colorless Artifact Treasure; Colorless Artifact Treasure"), (Life(game, P1), Made(game)));
    }

    [Fact]
    public void Terror_of_the_Peaks_burns_for_the_power_of_each_creature_that_joins()
    {
        var game = Open(new Mind("P1;Foe"));
        var terror = Buy(game, "Terror of the Peaks", "{3}{R}{R}");
        Assert.Equal(("5/4", true, 20), (PT(game, terror), Has(game, terror, "Flying"), Life(game, P1)));
        var foe = One(game, "their Foe 3/6");
        Cast(game, Creature("Mine", 3, 1));
        Assert.Equal("20:17", Lives(game));
        Cast(game, Creature("Other", 4, 1));
        Assert.Equal(4, Damage(game, foe));
    }

    [Theory]
    [InlineData("Terror of the Peaks", "Terror of the Peaks", 17)]
    [InlineData("Terror of the Peaks", "Mine", 20)]
    public void Terror_of_the_Peaks_costs_an_opponent_life_to_aim_at(string name, string aim, int life)
    {
        var game = Open(them: new Mind(aim));
        Put(game, Creature("Mine", 2, 6), P0);
        Put(game, name);
        Cast(game, "Shock", P1);
        Assert.Equal((life, 2), (Life(game, P1), Damage(game, game.Find(aim).Id)));
    }

    [Fact]
    public void Jack_of_Hearts_Volatile_Hero_goes_off_for_his_power()
    {
        var game = Open();
        var jack = Buy(game, "Jack of Hearts, Volatile Hero", "{1}{R}{R}");
        Assert.Equal(("2/2", true, true), (PT(game, jack), Has(game, jack, "Flying"), Has(game, jack, "Haste")));
        var all = Lay(game, "Mine 1/5, their Foe 1/5, hand Shock");
        Pay(game, jack, "{3}");
        Assert.Equal(("4/4", 3, Zone.Graveyard), (PT(game, jack), Hand(game), In(game, all[2])));
        Assert.False(Offered(game, jack, "{9}{R}{R}"));
        Dies(game, jack);
        Assert.Equal((4, 4, "20:20"), (Damage(game, all[0]), Damage(game, all[1]), Lives(game)));
    }

    [Fact]
    public void Jack_of_Hearts_Volatile_Hero_pays_in_full_on_a_later_turn()
    {
        var game = Open();
        var jack = Put(game, "Jack of Hearts, Volatile Hero");
        Turn(game, P1);
        Turn(game, P0);
        Pay(game, jack, "{4}{R}{R}");
        Assert.Equal(("4/4", 3), (PT(game, jack), Hand(game)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Offered(game, jack, "{9}{R}{R}"));
    }

    [Fact]
    public void Sorcerer_Class_loots_taps_creatures_for_spells_and_burns_with_each()
    {
        var game = Open();
        var held = Lay(game, "hand Shock, hand Opt");
        var it = Buy(game, "Sorcerer Class", "{U}{R}");
        Assert.Equal((2, 2), (Hand(game), game.P0().Graveyard.Count));
        Cast(game, "Opt");
        Assert.Equal(20, Life(game, P1));
        Assert.False(Offered(game, it, "{3}{U}{R}", "level 3"));
        OnlyAsASorcery(game, it, "{U}{R}", "level 2");
        Pay(game, it, "{U}{R}", "level 2");
        var mine = One(game, "Mine 2/2");
        Assert.Contains("{T}: Add {U} or {R}", Assert.Single(Abilities(game, mine)).Text);
        var (opt, bear) = (Put(game, "Opt", P0, Zone.Hand), Put(game, Creature("Cub", 1, 1, "Bear", "{U}"), P0, Zone.Hand));
        Assert.Equal((true, false), (Castable(game, opt, ""), Castable(game, bear, "")));
        Assert.True(Offered(game, it, "{3}{U}", "level 3"));
        game.Emit(new Tapped(mine));
        Pay(game, it, "{3}{U}{R}", "level 3");
        Turn(game, P1);
        Turn(game, P0);
        Cast(game, "Opt");
        Assert.Equal(19, Life(game, P1));
        Cast(game, Bear);
        Cast(game, "Opt", P1);
        Assert.Equal(19, Life(game, P1));
        Cast(game, "Divination");
        Assert.Equal("20:17", Lives(game));
    }

    [Fact]
    public void Sorcerer_Class_counts_the_spells_as_it_resolves_and_the_spell_is_the_source()
    {
        var game = Open(new Mind("P1"));
        var it = Put(game, "Sorcerer Class");
        Pay(game, it, "{U}{R}", "level 2");
        Pay(game, it, "{3}{U}{R}", "level 3");
        var opt = Cast(game, "Opt", settle: false);
        Cast(game, "Shock");
        Assert.Equal((14, 2), (Life(game, P1), game.Log.OfType<DamageDealt>().Single(x => x.Source == opt).Amount));
    }

    [Theory]
    [InlineData("Preyseizer Dragon", "Mine|Cub", "8/8", 16)]
    [InlineData("Preyseizer Dragon", "-", "4/4", 20)]
    public void Preyseizer_Dragon_devours_and_burns_for_its_counters(string name, string eaten, string size, int life)
    {
        var game = Open(new Mind($"{eaten};P1"));
        Lay(game, "Mine 2/2, Cub 1/1, Rock is Artifact");
        var dragon = Buy(game, name, "{4}{R}{R}");
        Assert.Equal((size, true), (PT(game, dragon), Has(game, dragon, "Flying")));
        game.Emit(new SummoningSicknessCleared(P0));
        Attacks(game, dragon);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Cinderheart_Giant_crushes_a_random_creature_of_theirs()
    {
        var me = new Mind();
        var game = Open(me);
        var giant = Buy(game, "Cinderheart Giant", "{5}{R}{R}");
        Assert.Equal(("7/6", true), (PT(game, giant), Has(game, giant, "Trample")));
        var all = Lay(game, "their Foe 1/8 +Hexproof, Mine 1/8");
        Dies(game, giant);
        Assert.Equal((7, 0, 0, "20:20"), (Damage(game, all[0]), Damage(game, all[1]), me.Seen.Count, Lives(game)));
    }

    [Fact]
    public void Cinderheart_Giant_hits_now_one_and_now_the_other()
    {
        HashSet<int> hit = [];
        var game = Open();
        var all = Lay(game, "their Foe 1/99, their Other 1/99");
        for (var i = 0; i < 12; i++)
        {
            var before = Damage(game, all[0]);
            Dies(game, Put(game, "Cinderheart Giant"));
            hit.Add(Damage(game, all[0]) - before);
        }
        Assert.Equal((84, true), (Damage(game, all[0]) + Damage(game, all[1]), hit.SetEquals([0, 7])));
    }

    [Fact]
    public void Invasion_of_Regatha_burns_an_opponent_and_a_creature()
    {
        var me = new Mind("P1;Foe");
        var game = Open(me);
        var all = Lay(game, "their Foe 2/2, Mine 2/2");
        var siege = Buy(game, "Invasion of Regatha // Disciples of the Inferno", "{2}{R}");
        Assert.Equal(("20:16", 1, "P1", 5), (Lives(game), Damage(game, all[0]), me.Seen[0], Counters(game, siege, "defense")));
        Assert.Equal("Foe|Mine", me.Seen[1]);
    }

    [Fact]
    public void Invasion_of_Regatha_burns_another_battle()
    {
        var me = new Mind("P1;-;Invasion of Regatha;-");
        var game = Open(me);
        Lay(game, "Mine 2/2");
        var first = Buy(game, "Invasion of Regatha // Disciples of the Inferno", "{2}{R}");
        var second = Buy(game, "Invasion of Regatha // Disciples of the Inferno", "{2}{R}");
        Assert.Equal((16, 1, 5, "Invasion of Regatha|P1"), (Life(game, P1), Counters(game, first, "defense"), Counters(game, second, "defense"), me.Seen[2]));
    }

    [Fact]
    public void Disciples_of_the_Inferno_come_from_the_beaten_Invasion_of_Regatha_and_add_to_noncreature_damage()
    {
        var game = Open(new Mind("P1;P1;Mine"));
        var siege = Buy(game, "Invasion of Regatha // Disciples of the Inferno", "{2}{R}");
        var all = Lay(game, "Mine 5/9, Rock is Artifact");
        Hit(game, all[0], siege, 5);
        Assert.Equal(("4/4 Red Creature Human Monk", Zone.Battlefield, true), (Looks(game, siege), In(game, siege), Has(game, siege, "Prowess")));
        Assert.Equal(16, Life(game, P1));
        Cast(game, "Shock");
        Assert.Equal((12, "5/5"), (Life(game, P1), PT(game, siege)));
        Cast(game, "Shock");
        Assert.Equal(4, Damage(game, all[0]));
        Hit(game, all[0], P1, 1);
        Hit(game, all[1], P0, 1);
        Hit(game, all[1], P1, 1);
        Assert.Equal("19:8", Lives(game));
    }

    [Theory]
    [InlineData("Keldon Marauders", false)]
    [InlineData("Keldon Marauders", true)]
    public void Keldon_Marauders_burn_as_they_come_and_as_they_go(string name, bool bounced)
    {
        var game = Open(new Mind("P1;" + (bounced ? "Keldon Marauders;P1" : "P1")));
        var it = Buy(game, name, "{1}{R}");
        Assert.Equal(("3/3", 2, 19), (PT(game, it), Counters(game, it, "time"), Life(game, P1)));
        if (bounced)
        {
            Cast(game, "Unsummon");
            Assert.Equal((Zone.Hand, 18), (In(game, it), Life(game, P1)));
            return;
        }
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(2, Counters(game, it, "time"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 1, 19), (In(game, it), Counters(game, it, "time"), Life(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, 18), (In(game, it), Life(game, P1)));
    }

    [Fact]
    public void Keldon_Marauders_may_burn_a_planeswalker()
    {
        var me = new Mind("Jace Beleren");
        var game = Open(me);
        var all = Lay(game, "their Jace Beleren, their Foe 2/2");
        var before = Loyalty(game, all[0]);
        Buy(game, "Keldon Marauders", "{1}{R}");
        Assert.Equal((1, 20, "Jace Beleren|P0|P1"), (before - Loyalty(game, all[0]), Life(game, P1), me.Seen[0]));
    }

    [Fact]
    public void Keranos_God_of_Storms_strikes_with_the_first_nonland_card_of_your_turn()
    {
        var game = Open(new Mind("P1"));
        Turn(game, P0);
        var keranos = Buy(game, "Keranos, God of Storms", "{3}{U}{R}");
        Assert.Equal((false, true), (Now(game, keranos).Types.Contains("Creature"), Has(game, keranos, "Indestructible")));
        Lay(game, "top Opt, top Shock");
        Draw(game, P0);
        Assert.Equal(("20:17", 1), (Lives(game), Hand(game)));
        Draw(game, P0);
        Assert.Equal(("20:17", 2), (Lives(game), Hand(game)));
        Turn(game, P1);
        Lay(game, "top Opt, their top Opt");
        Draw(game, P0);
        Draw(game, P1);
        Assert.Equal(("20:17", 3), (Lives(game), Hand(game)));
        Turn(game, P0, Step.Draw);
        Assert.Equal(("20:17", 5), (Lives(game), Hand(game)));
        Draw(game, P0);
        Assert.Equal(("20:17", 6), (Lives(game), Hand(game)));
    }

    [Theory]
    [InlineData("Keranos, God of Storms", "{U}{U}{U}{R}", false)]
    [InlineData("Keranos, God of Storms", "{U}{U}{R}{R}{R}", true)]
    public void Keranos_God_of_Storms_is_a_creature_for_enough_devotion(string name, string cost, bool creature)
    {
        var game = Open();
        var keranos = Put(game, name);
        Put(game, Thing("Shrine", cost, "Enchantment"), P0);
        Assert.Equal(creature ? "6/5 Blue Red Creature Enchantment God" : "Blue Red Enchantment", Looks(game, keranos));
    }

    [Fact]
    public void Karplusan_Minotaur_flips_for_its_upkeep_and_burns_for_each()
    {
        var me = new Mind("P1;Foe");
        var them = new Mind("P0");
        var game = Open(me, them);
        var it = Buy(game, "Karplusan Minotaur", "{2}{R}{R}");
        var foe = One(game, "their Foe 2/9");
        Assert.Equal("3/3", PT(game, it));
        Turn(game, P1, Step.Upkeep);
        Toss(game, true);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("20:19", 1, Zone.Battlefield), (Lives(game), Counters(game, it, "age"), In(game, it)));
        Turn(game, P1);
        for (var seed = 0; game.Rng.Copy() is { } rng && !(rng.Next(2) == 0 && rng.Next(2) != 0); seed++)
            game.Rng.Next();
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("19:19", 1, 2), (Lives(game), Damage(game, foe), Counters(game, it, "age")));
        Assert.Equal((2, 1), (me.Seen.Count, them.Seen.Count));
    }

    [Fact]
    public void Karplusan_Minotaur_is_sacrificed_unless_you_flip()
    {
        var game = Open(new Mind(yes: false));
        var it = Put(game, "Karplusan Minotaur");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, "20:20"), (In(game, it), Lives(game)));
    }

    [Theory]
    [InlineData("Karplusan Minotaur", P, true, 20, 19)]
    [InlineData("Karplusan Minotaur", P, false, 19, 20)]
    [InlineData("Karplusan Minotaur", Q, true, 20, 20)]
    public void Karplusan_Minotaur_burns_for_your_other_coins_and_not_for_theirs(string name, int flips, bool won, int mine, int theirs)
    {
        var game = Open(new Mind("P1"), new Mind("P0"));
        Put(game, name);
        Turn(game, flips == P ? P0 : P1);
        Toss(game, won);
        Cast(game, "Stitch in Time", flips == P ? P0 : P1);
        Assert.Equal($"{mine}:{theirs}", Lives(game));
    }

    const int P = 0, Q = 1;

    [Fact]
    public void Path_of_Mettle_burns_the_slow_and_becomes_Metzali()
    {
        var game = Open();
        var all = Lay(game, "Mine 2/2 +Vigilance, Swift 2/2 +Haste, Plain 2/2, their Foe 2/2 +FirstStrike, their Twin 2/2 +DoubleStrike, their Slow 2/1");
        var it = Buy(game, "Path of Mettle // Metzali, Tower of Triumph", "{R}{W}");
        Assert.Equal((0, 0, 1, 0, 0, Zone.Graveyard, "20:20"), (Damage(game, all[0]), Damage(game, all[1]), Damage(game, all[2]), Damage(game, all[3]), Damage(game, all[4]), In(game, all[5]), Lives(game)));
        Attacks(game, all[0], all[2]);
        Strike(game);
        Assert.Equal("White Red Enchantment", Looks(game, it));
        Turn(game, P0);
        Attacks(game, all[0], all[1], all[2]);
        Assert.Equal(("Colorless Land", "BGRUW"), (Looks(game, it), TapsFor(game, it)));
        Strike(game);
        Assert.Equal(20 - 4 - 6, Life(game, P1));
        game.Emit(new Untapped(it));
        Pay(game, it, "{1}{R}{T}", "2 damage");
        Assert.Equal("20:8", Lives(game));
    }

    [Fact]
    public void Metzali_Tower_of_Triumph_destroys_one_that_attacked()
    {
        var me = new Mind();
        var game = Open(me);
        var all = Lay(game, "Path of Mettle // Metzali; Tower of Triumph, Mine 2/2 +Haste, Swift 2/2 +Haste, Home 2/2, their Foe 2/2 +Hexproof, their Shy 2/2");
        Attacks(game, all[1], all[2]);
        Strike(game);
        Assert.Equal("Colorless Land", Looks(game, all[0]));
        Turn(game, P1);
        game.Emit(new Untapped(all[0]));
        Attacks(game, all[4]);
        Pay(game, all[0], "{2}{W}{T}", "random");
        Assert.Equal((Zone.Graveyard, 0), (In(game, all[4]), me.Seen.Count));
        Assert.Equal("Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, all[1], all[2], all[3], all[5]));
    }

    [Fact]
    public void Bonecrusher_Giant_strikes_back_at_who_aims_a_spell_at_it()
    {
        var game = Open(new Mind("Bonecrusher Giant"), new Mind("Bonecrusher Giant;Mine"));
        var giant = Buy(game, "Bonecrusher Giant // Stomp", "{2}{R}");
        One(game, "Mine 2/2");
        Assert.Equal("4/3", PT(game, giant));
        Cast(game, "Shock", P1);
        Assert.Equal(("20:18", 2), (Lives(game), Damage(game, giant)));
        Cast(game, "Giant Growth");
        Assert.Equal(("18:18", "7/6"), (Lives(game), PT(game, giant)));
        Cast(game, "Shock", P1);
        Assert.Equal("18:18", Lives(game));
    }

    [Fact]
    public void Bonecrusher_Giant_ignores_abilities_and_Stomp_lets_no_damage_be_prevented()
    {
        var me = new Mind("P1");
        var game = Open(me);
        var card = Put(game, "Bonecrusher Giant // Stomp", zone: Zone.Hand);
        var mine = One(game, "Mine 3/3");
        Cast(game, "Holy Day", P1);
        Buy(game, card, "{1}{R}", "back");
        Assert.Equal((18, Zone.Exile), (Life(game, P1), In(game, card)));
        Fight(game, [mine]);
        Assert.Equal(15, Life(game, P1));
        game.Emit(new StepBegan(Step.Main2, P0));
        Buy(game, card, "{2}{R}");
        Assert.Equal("4/3 Red Creature Giant", Looks(game, card));
        me.Aim("Bonecrusher Giant");
        Pay(game, Put(game, "Prodigal Sorcerer"));
        Assert.Equal((1, 20, 15), (Damage(game, card), Life(game, P0), Life(game, P1)));
    }

    [Fact]
    public void Magmakin_Artillerist_fires_for_discards_and_when_cycled()
    {
        var me = new Mind();
        var game = Open(me);
        var gunner = Buy(game, "Magmakin Artillerist", "{2}{R}");
        Assert.Equal("1/4", PT(game, gunner));
        Lay(game, "hand Shock, hand Opt, hand Divination, their hand Opt, their hand Shock");
        Cast(game, "Faithless Looting");
        Assert.Equal("20:18", Lives(game));
        me.Aim("P1");
        Cast(game, "Mind Rot");
        Assert.Equal((0, "20:18"), (Hand(game, P1), Lives(game)));
        Dies(game, gunner);
        var (other, before) = (Put(game, "Magmakin Artillerist", zone: Zone.Hand), Hand(game));
        Pay(game, other, "{1}{R}");
        Assert.Equal((Zone.Graveyard, before, "20:17"), (In(game, other), Hand(game), Lives(game)));
        Put(game, "Magmakin Artillerist");
        Pay(game, Put(game, "Magmakin Artillerist", zone: Zone.Hand), "{1}{R}");
        Assert.Equal("20:15", Lives(game));
    }

    [Fact]
    public void Far_Fortune_End_Boss_opens_each_attack_with_a_hit()
    {
        var game = Open();
        var boss = Buy(game, "Far Fortune, End Boss", "{2}{B}{R}");
        Assert.Equal(("4/5", 1), (PT(game, boss), game.P0().Speed));
        var all = Lay(game, "Mine 1/1, Other 1/1, their Foe 1/1");
        Attacks(game, all[0], all[1]);
        Assert.Equal(("20:19", 2), (Lives(game), game.P0().Speed));
        Strike(game);
        Assert.Equal("20:17", Lives(game));
        Turn(game, P1);
        Fight(game, [all[2]]);
        Assert.Equal("19:17", Lives(game));
    }

    [Fact]
    public void Far_Fortune_End_Boss_adds_one_to_your_damage_at_full_speed()
    {
        var game = Open(new Mind("P1;Foe;P0"));
        Put(game, "Far Fortune, End Boss");
        var all = Lay(game, "Mine 1/9, their Foe 1/9");
        game.Emit(new SpeedChanged(P0, 4, game.State.Turn));
        Cast(game, "Shock");
        Cast(game, "Shock");
        Cast(game, "Shock");
        Assert.Equal(("18:17", 3), (Lives(game), Damage(game, all[1])));
        Hit(game, all[1], P1, 1);
        Hit(game, all[1], all[0], 1);
        Assert.Equal(("18:16", 1), (Lives(game), Damage(game, all[0])));
        Attacks(game, all[0]);
        Assert.Equal("18:14", Lives(game));
    }

    [Fact]
    public void Ashcloud_Phoenix_rises_face_down_and_bursts_as_it_is_turned_up()
    {
        var game = Open();
        var it = Buy(game, "Ashcloud Phoenix", "{2}{R}{R}");
        Assert.Equal(("4/1", true), (PT(game, it), Has(game, it, "Flying")));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, true, "2/2 Colorless Creature"), (In(game, it), game.State.Object(it).FaceDown, Looks(game, it)));
        foreach (var less in TooLittle("{4}{R}{R}"))
        {
            Pool(game, less);
            game.Emit(new PriorityGiven(P0));
            Assert.Empty(game.LegalActions(P0).OfType<TurnFaceUp>());
        }
        Pool(game, "{4}{R}{R}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == it), P0);
        Settle(game);
        Assert.Equal(("4/1", "18:18"), (PT(game, it), Lives(game)));
    }

    [Fact]
    public void Ashcloud_Phoenix_cast_face_down_stays_dead()
    {
        var game = Open();
        var it = Buy(game, "Ashcloud Phoenix", "{3}", "face down");
        Assert.Equal("2/2 Colorless Creature", Looks(game, it));
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, "20:20"), (In(game, it), Lives(game)));
    }

    [Fact]
    public void Barbed_Foliage_pricks_those_who_walk_and_takes_flanking()
    {
        var game = Open();
        Buy(game, "Barbed Foliage", "{2}{G}{G}");
        var all = Lay(game, "their Foe 2/2 +Flanking, their Flyer 2/2 +Flying,Flanking, their Home 2/2 +Flanking, Mine 2/2 +Flanking");
        Turn(game, P1);
        Attacks(game, all[0], all[1]);
        Assert.Equal((1, 0, 0), (Damage(game, all[0]), Damage(game, all[1]), Damage(game, all[2])));
        Assert.Equal("False,False,True", string.Join(",", all[..3].Select(x => Has(game, x, "Flanking"))));
        Strike(game);
        Turn(game, P0);
        Assert.True(Has(game, all[0], "Flanking"));
        Attacks(game, all[3]);
        Assert.Equal((0, true), (Damage(game, all[3]), Has(game, all[3], "Flanking")));
    }

    [Fact]
    public void Flamescroll_Celebrant_burns_who_activates_abilities()
    {
        var game = Open();
        var it = Buy(game, "Flamescroll Celebrant // Revel in Silence", "{1}{R}");
        var all = Lay(game, "their Viscera Seer, their Fodder 1/1, their Llanowar Elves");
        Assert.Equal("2/1", PT(game, it));
        Pay(game, it, "{1}{R}");
        Assert.Equal(("4/1", "20:20"), (PT(game, it), Lives(game)));
        Use(game, all[0], by: P1);
        Assert.Equal("20:19", Lives(game));
        game.TapsForManaByHand = [P1];
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<TapForMana>().First(x => x.Source == all[2]), P1);
        Settle(game);
        Assert.Equal((true, "20:19"), (Tapped(game, all[2]), Lives(game)));
    }

    [Fact]
    public void Revel_in_Silence_the_back_of_Flamescroll_Celebrant_hushes_an_opponent()
    {
        var game = Open();
        var card = Put(game, "Flamescroll Celebrant // Revel in Silence", zone: Zone.Hand);
        var all = Lay(game, "their hand Shock, their Jace Beleren, their Viscera Seer, hand Shock");
        Turn(game, P1);
        Assert.True(CanCast(game, all[0], P1) && Offered(game, all[1], by: P1));
        Buy(game, card, "{W}{W}", "back");
        Assert.Equal((false, false, true, true), (CanCast(game, all[0], P1), Offered(game, all[1], by: P1), Offered(game, all[2], by: P1), CanCast(game, all[3])));
        Assert.Equal(Zone.Exile, In(game, card));
        Turn(game, P0);
        Turn(game, P1);
        Assert.True(CanCast(game, all[0], P1) && Offered(game, all[1], by: P1));
    }

    [Fact]
    public void Floodgate_bursts_when_it_flies()
    {
        var game = Open(new Mind("Floodgate"));
        var gate = Buy(game, "Floodgate", "{3}{U}");
        Assert.Equal(("0/5", true), (PT(game, gate), Has(game, gate, "Defender")));
        var all = Lay(game, "5 Island, Mine 1/4, their Foe 1/4, their Flyer 1/4 +Flying, their Fish 1/4 {U}, 3 their Island");
        Cast(game, "Flight");
        Assert.Equal((Zone.Graveyard, "2,2,0,0", "20:20"), (In(game, gate), string.Join(",", all[5..9].Select(x => Damage(game, x))), Lives(game)));
    }

    [Fact]
    public void Questing_Beast_hits_a_planeswalker_too()
    {
        var me = new Mind("Jace Beleren");
        var game = Open(me);
        var beast = Buy(game, "Questing Beast", "{2}{G}{G}");
        Assert.Equal(("4/4", "True,True,True"), (PT(game, beast), string.Join(",", new[] { "Vigilance", "Deathtouch", "Haste" }.Select(x => Has(game, beast, x)))));
        var all = Lay(game, "their Jace Beleren, Chandra Nalaar, their Foe 2/2, their Big 3/3");
        Count(game, all[0], "loyalty", 6 - Loyalty(game, all[0]));
        Cast(game, "Holy Day", P1);
        Fight(game, [beast], (all[2], beast));
        Assert.Equal((16, 2, "Jace Beleren"), (Life(game, P1), Loyalty(game, all[0]), me.Seen[0]));
        Turn(game, P0);
        Fight(game, [beast], (all[3], beast));
        Assert.Equal((16, 2, Zone.Graveyard), (Life(game, P1), Loyalty(game, all[0]), In(game, all[3])));
    }

    [Fact]
    public void Tephraderm_returns_what_creatures_and_spells_deal_it()
    {
        var game = Open(them: new Mind("Tephraderm;Tephraderm"));
        var it = Buy(game, "Tephraderm", "{4}{R}");
        Assert.Equal("4/5", PT(game, it));
        var all = Lay(game, "their Foe 2/9, their Rock is Artifact");
        Hit(game, all[0], it, 2);
        Assert.Equal((2, "20:20"), (Damage(game, all[0]), Lives(game)));
        Hit(game, all[1], it, 1);
        Assert.Equal((3, 2, "20:20"), (Damage(game, it), Damage(game, all[0]), Lives(game)));
        Turn(game, P0);
        Cast(game, "Lightning Bolt", P1);
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((Zone.Graveyard, "20:14"), (In(game, it), Lives(game)));
    }

    [Fact]
    public void Gargantos_the_Endbringer_doubles_each_upkeep()
    {
        var game = Open();
        var it = Buy(game, "Gargantos, the Endbringer", "{2}{B}{G}");
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Deathtouch")));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(3, Counters(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("6/6", PT(game, it));
        Fight(game, [it]);
        Assert.Equal("20:14", Lives(game));
    }

    [Fact]
    public void Daredevil_Fearless_Fighter_passes_on_what_he_deals_himself()
    {
        var game = Open();
        var it = Buy(game, "Daredevil, Fearless Fighter", "{2}{R}");
        game.Emit(new SummoningSicknessCleared(P0));
        var (top, foe) = (Top(game, "Divination"), One(game, "their Foe 2/2"));
        Assert.Equal("3/3", PT(game, it));
        Attacks(game, it);
        Assert.Equal((Zone.Exile, "17:17"), (In(game, top), Lives(game)));
        Strike(game);
        Hit(game, foe, P0, 2);
        Assert.Equal("15:14", Lives(game));
        game.Emit(new StepBegan(Step.Main2, P0));
        Buy(game, top, "{2}{U}", left: 0);
        Assert.Equal(2, Hand(game));
        Hit(game, it, foe, 1);
        Assert.Equal("15:14", Lives(game));
    }

    [Fact]
    public void Daredevil_Fearless_Fighter_lets_you_play_the_card_this_turn_only()
    {
        var game = Open();
        var it = Put(game, "Daredevil, Fearless Fighter");
        var top = Top(game, "Opt");
        Attacks(game, it);
        Strike(game);
        Assert.True(CanCast(game, top));
        Turn(game, P1);
        Assert.False(CanCast(game, top));
    }

    [Fact]
    public void Pure_Intentions_takes_back_what_an_opponent_makes_you_discard()
    {
        var game = Open(them: new Mind("P0;P1"));
        Turn(game, P1);
        var all = Lay(game, "hand Opt, hand Shock, their hand Opt, their hand Shock, hand Pure Intentions");
        Cast(game, "Mind Rot", P1, settle: false);
        Buy(game, all[4], "{W}", settle: false);
        game.ResolveStack();
        Settle(game);
        Assert.Equal("Hand,Hand,Hand,Hand,Graveyard", Zones(game, all));
        Assert.Equal(2, game.Log.OfType<Discarded>().Count(x => x.Player == P0));
        Cast(game, "Mind Rot", P1);

        Assert.Equal((2, 0), (Hand(game), Hand(game, P1)));
        Turn(game, P1);
        Cast(game, "Specter's Wail", P1);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("Pure Intentions", true)]
    [InlineData("Pure Intentions", false)]
    public void Pure_Intentions_discarded_to_an_opponent_returns_in_the_end_step(string name, bool theirs)
    {
        var game = Open(new Mind("P0"), new Mind("P0"));
        Turn(game, theirs ? P1 : P0);
        var all = Lay(game, $"hand {name}, hand Shock");
        Cast(game, "Mind Rot", theirs ? P1 : P0);
        Assert.Equal("Graveyard,Graveyard", Zones(game, all));
        Combat(game, Step.End, []);
        Assert.Equal(theirs ? "Hand,Graveyard" : "Graveyard,Graveyard", Zones(game, all));
    }

    [Fact]
    public void Lynde_Cheerful_Tormentor_takes_a_lost_Curse_on_herself_and_passes_it_on()
    {
        var game = Open(new Mind("P1"));
        var lynde = Buy(game, "Lynde, Cheerful Tormentor", "{1}{U}{B}{R}");
        Assert.Equal(("2/4", true), (PT(game, lynde), Has(game, lynde, "Deathtouch")));
        var curse = Buy(game, "Curse of the Bloody Tome", "{2}{U}");
        Assert.Equal(P1, game.State.Object(curse).AttachedToPlayer);
        Dies(game, curse);
        Assert.Equal(Zone.Graveyard, In(game, curse));
        Turn(game, P1, Step.End);
        Assert.Equal((Zone.Battlefield, P0), (In(game, curse), game.State.Object(curse).AttachedToPlayer));
        var other = One(game, "Wild Growth");
        Assert.Equal(Zone.Graveyard, In(game, other));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((P1, 2), (game.State.Object(curse).AttachedToPlayer, Hand(game)));
        Turn(game, P0, Step.Upkeep, Step.End);
        Assert.Equal((2, Zone.Graveyard), (Hand(game), In(game, other)));
    }

    [Fact]
    public void Lynde_Cheerful_Tormentor_may_keep_the_Curse()
    {
        var game = Open(new Mind("P0", yes: false));
        Put(game, "Lynde, Cheerful Tormentor");
        var curse = Buy(game, "Curse of the Bloody Tome", "{2}{U}");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((P0, 0), (game.State.Object(curse).AttachedToPlayer, Hand(game)));
    }

    [Fact]
    public void Ohran_Viper_kills_at_the_end_of_combat()
    {
        var game = Open();
        var viper = Buy(game, "Ohran Viper", "{1}{G}{G}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("1/3", PT(game, viper));
        var all = Lay(game, "their Foe 2/9, their Other 2/9");
        Hit(game, viper, all[1], 1);
        Attacks(game, viper);
        Combat(game, Step.DeclareBlockers, [], (all[0], viper));
        Combat(game, Step.CombatDamage, []);
        Assert.Equal((1, Zone.Battlefield), (Damage(game, all[0]), In(game, all[0])));
        Combat(game, Step.EndCombat, []);
        Assert.Equal(("Graveyard,Battlefield", 0), (Zones(game, all), Hand(game)));
    }

    [Theory]
    [InlineData("Ohran Viper", true, 1)]
    [InlineData("Ohran Viper", false, 0)]
    public void Ohran_Viper_may_draw_for_a_bite(string name, bool yes, int cards)
    {
        var game = Open(new Mind(yes: yes));
        Fight(game, [Put(game, name)]);
        Assert.Equal((19, cards), (Life(game, P1), Hand(game)));
    }

    [Fact]
    public void Dirge_Bat_kills_when_it_mutates()
    {
        var me = new Mind("Mine;Foe");
        var game = Open(me);
        var all = Lay(game, "Mine 2/5, Man 1/1 Human, their Foe 2/2, their Jace Beleren, their Rock is Artifact");
        var bat = Put(game, "Dirge Bat", zone: Zone.Hand);
        Buy(game, bat, "{4}{B}{B}", "mutate");
        Assert.Equal(("Mine", "Foe|Jace Beleren"), (me.Seen[0], me.Seen[1]));
        Assert.Equal("Battlefield,Battlefield,Graveyard,Battlefield,Battlefield", Zones(game, all));
        Assert.Equal((true, true), (Has(game, all[0], "Flying"), Has(game, all[0], "Flash")));
    }

    [Fact]
    public void Dirge_Bat_kills_a_planeswalker_or_just_flies_in()
    {
        var game = Open(new Mind("Mine;Jace Beleren"));
        var all = Lay(game, "Mine 2/5, their Foe 2/2, their Jace Beleren");
        Buy(game, "Dirge Bat", "{4}{B}{B}", "mutate");
        Assert.Equal("Battlefield,Battlefield,Graveyard", Zones(game, all));
        Turn(game, P1);
        var bat = Buy(game, "Dirge Bat", "{2}{B}{B}");
        Assert.Equal(("3/3", true, Zone.Battlefield), (PT(game, bat), Has(game, bat, "Flying"), In(game, all[1])));
    }

    [Fact]
    public void Meteor_Golem_destroys_a_nonland_permanent_of_an_opponent()
    {
        var me = new Mind("Rock");
        var game = Open(me);
        var all = Lay(game, "Mine 2/2, their Foe 2/2, their Rock is Artifact, their Rite is Enchantment, their Forest");
        var golem = Buy(game, "Meteor Golem", "{7}");
        Assert.Equal(("3/3", "Foe|Rite|Rock", "Battlefield,Battlefield,Graveyard,Battlefield,Battlefield"), (PT(game, golem), me.Seen[0], Zones(game, all)));
    }

    [Fact]
    public void Siege_Dragon_breaks_Walls_and_burns_who_has_none()
    {
        var game = Open();
        var all = Lay(game, "their Gate 0/4 Wall, their Hedge 0/5 Plant-Wall, Mine 0/4 Wall, their Foe 2/3, their Flyer 2/3 +Flying, Home 2/3");
        var dragon = Buy(game, "Siege Dragon", "{5}{R}{R}");
        Assert.Equal(("5/5", true, "Graveyard,Graveyard,Battlefield,Battlefield,Battlefield,Battlefield"), (PT(game, dragon), Has(game, dragon, "Flying"), Zones(game, all)));
        game.Emit(new SummoningSicknessCleared(P0));
        Attacks(game, dragon);
        Assert.Equal("2,0,0", string.Join(",", all[3..].Select(x => Damage(game, x))));
        Strike(game);
        Turn(game, P0);
        One(game, "their Gate 0/4 Wall");
        Attacks(game, dragon);
        Assert.Equal("0,0,0", string.Join(",", all[3..].Select(x => Damage(game, x))));
    }

    [Theory]
    [InlineData("Splinter, Aging Champion", "Foe", "Graveyard,Battlefield,Battlefield")]
    [InlineData("Splinter, Aging Champion", "Mine", "Battlefield,Graveyard,Battlefield")]
    [InlineData("Splinter, Aging Champion", "-", "Battlefield,Battlefield,Battlefield")]
    public void Splinter_Aging_Champion_slays_the_tapped_and_leaves_a_card_each(string name, string aim, string zones)
    {
        var me = new Mind(aim);
        var game = Open(me);
        var all = Lay(game, "their tapped Foe 2/2, tapped Mine 2/2, their Awake 2/2");
        var splinter = Buy(game, name, "{2}{W}");
        Assert.Equal(("2/2", "Foe|Mine", zones), (PT(game, splinter), me.Seen[0], Zones(game, all)));
        game.MoveToZone(splinter, Zone.Hand);
        Settle(game);
        Assert.Equal((2, 1), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Street_Sweeper_clears_a_land_of_Auras()
    {
        var me = new Mind("Field");
        var game = Open(me);
        var sweeper = Buy(game, "Street Sweeper", "{6}");
        var all = Lay(game, "their Field is Land, their Other is Land, their Foe 2/2");
        var auras = new[] { Wear(game, "Wild Growth", all[0], P1), Wear(game, "Overgrowth", all[0]), Wear(game, "Wild Growth", all[1], P1), Wear(game, "Flight", all[2], P1) };
        game.Emit(new SummoningSicknessCleared(P0));
        Attacks(game, sweeper);
        Assert.Equal(("4/6", "Graveyard,Graveyard,Battlefield,Battlefield", "Field|Other"), (PT(game, sweeper), Zones(game, auras), me.Seen[0]));
        Assert.Equal("Battlefield,Battlefield,Battlefield", Zones(game, all));
    }

    [Fact]
    public void Grim_Giganotosaurus_grows_monstrous_and_destroys_the_rest()
    {
        var game = Open();
        var it = Buy(game, "Grim Giganotosaurus", "{5}{B}{G}");
        Assert.Equal("10/10", PT(game, it));
        var all = Lay(game, "Mine 5/5, Rock is Artifact, their Foe 4/4, their Big 6/1, their Small 3/9, their Gem is Artifact, their Rite is Enchantment, their Forest");
        Pay(game, it, "{8}{B}{G}");
        Assert.Equal(("20/20", "Graveyard,Graveyard,Graveyard,Graveyard,Graveyard,Graveyard,Battlefield,Battlefield"), (PT(game, it), Zones(game, all)));
        var late = One(game, "Late 1/1");
        Pay(game, it, "{10}{B}{G}");
        Assert.Equal(("20/20", Zone.Battlefield), (PT(game, it), In(game, late)));
    }

    [Fact]
    public void Glyph_of_Doom_kills_what_a_Wall_blocked()
    {
        var game = Open(new Mind("Gate"));
        var all = Lay(game, "Gate 0/9 Wall, Mine 1/9, their Foe 2/2, their Other 2/2, their Third 2/2");
        Turn(game, P1);
        Attacks(game, all[2..]);
        Combat(game, Step.DeclareBlockers, [], (all[0], all[2]), (all[1], all[3]));
        Buy(game, "Glyph of Doom", "{B}");
        Combat(game, Step.CombatDamage, []);
        Assert.Equal(Zone.Battlefield, In(game, all[2]));
        Combat(game, Step.EndCombat, []);
        Assert.Equal("Battlefield,Battlefield,Graveyard,Battlefield,Battlefield", Zones(game, all));
    }

    [Fact]
    public void Glyph_of_Doom_does_nothing_for_a_Wall_that_did_not_block()
    {
        var game = Open(new Mind("Gate"));
        var all = Lay(game, "Gate 0/9 Wall, Mine 1/9, their Foe 2/2");
        var held = Put(game, "Glyph of Doom", zone: Zone.Hand);
        Turn(game, P1);
        Attacks(game, all[2]);
        Buy(game, held, "{B}");
        Strike(game, (all[1], all[2]));
        Assert.Equal("Battlefield,Battlefield,Battlefield", Zones(game, all));
        Dies(game, all[0]);
        Assert.Null(Way(game, Put(game, "Glyph of Doom", zone: Zone.Hand), "{B}"));
    }

    [Fact]
    public void Case_of_the_Gorgons_Kiss_finishes_the_wounded_and_wakes()
    {
        var me = new Mind("Foe");
        var game = Open(me);
        var all = Lay(game, "their Foe 2/9, their Other 2/9, their Cub 1/1, hand Bear 2/2");
        Hit(game, all[0], all[0], 1);
        var it = Buy(game, "Case of the Gorgon's Kiss", "{B}");
        Assert.Equal(("Graveyard,Battlefield,Battlefield,Hand", "Foe", "Black Enchantment Case"), (Zones(game, all), me.Seen[0], Looks(game, it)));
        Dies(game, all[2]);
        Begin(game, Step.End);
        Assert.Equal("Black Enchantment Case", Looks(game, it));
        game.MoveToZone(all[3], Zone.Graveyard);
        Begin(game, Step.End);
        Assert.Equal(("4/4 Black Creature Enchantment Case Gorgon", true, true), (Looks(game, it), Has(game, it, "Deathtouch"), Has(game, it, "Lifelink")));
    }

    [Theory]
    [InlineData("Case of the Gorgon's Kiss", 2, 2, false)]
    [InlineData("Case of the Gorgon's Kiss", 3, 0, true)]
    public void Case_of_the_Gorgons_Kiss_counts_creature_cards_and_not_tokens(string name, int cards, int tokens, bool solved)
    {
        var game = Open();
        var it = Put(game, name);
        for (var i = 0; i < cards; i++)
            Dies(game, One(game, "their Foe 2/2"));
        for (var i = 0; i < tokens; i += 2)
            Cast(game, "Raise the Alarm");
        foreach (var token in Tokens(game))
            Dies(game, token.Id);
        game.MoveToZone(One(game, "hand Shock"), Zone.Graveyard);
        Turn(game, P1, Step.End);
        Assert.Equal("Black Enchantment Case", Looks(game, it));
        game = Open();
        it = Put(game, name);
        for (var i = 0; i < cards; i++)
            Dies(game, One(game, "their Foe 2/2"));
        Begin(game, Step.End);
        Assert.Equal(solved, Now(game, it).Types.Contains("Creature"));
    }

    [Fact]
    public void Blight_destroys_the_land_when_it_is_tapped()
    {
        var game = Open(new Mind("Plains"));
        var all = Lay(game, "their Plains, their Forest");
        var blight = Buy(game, "Blight", "{B}{B}");
        Turn(game, P1);
        game.TapsForManaByHand = [P1];
        foreach (var land in new[] { all[1], all[0] })
        {
            game.Emit(new PriorityGiven(P1));
            game.Take(game.LegalActions(P1).OfType<TapForMana>().Single(x => x.Source == land), P1);
            Assert.Equal(1, game.P1().Pool.Total);
            Settle(game);
            Assert.Equal(land == all[0] ? "Graveyard,Battlefield,Graveyard" : "Battlefield,Battlefield,Battlefield", Zones(game, all[0], all[1], blight));
            Pool(game, "", P1);
        }
    }

    [Fact]
    public void Stinkweed_Imp_kills_what_it_bites_and_is_dredged_back()
    {
        var game = Open();
        var imp = Buy(game, "Stinkweed Imp", "{2}{B}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("1/2", true), (PT(game, imp), Has(game, imp, "Flying")));
        var all = Lay(game, "their Foe 1/9 +Flying, their Other 1/9");
        Hit(game, imp, all[1], 1);
        Attacks(game, imp);
        Combat(game, Step.DeclareBlockers, [], (all[0], imp));
        Combat(game, Step.CombatDamage, []);
        Assert.Equal("Graveyard,Battlefield", Zones(game, all));
        Dies(game, imp);
        Draw(game, P0);
        Assert.Equal((Zone.Hand, 1, 5, 35), (In(game, imp), Hand(game), game.P0().Graveyard.Count, Library(game)));
    }

    [Theory]
    [InlineData("Stinkweed Imp", 5, false, 1)]
    [InlineData("Stinkweed Imp", 4, true, 1)]
    public void Stinkweed_Imp_stays_if_you_draw_or_have_too_few_cards(string name, int library, bool yes, int drawn)
    {
        var game = Open(new Mind(yes: yes));
        var imp = Put(game, name, zone: Zone.Graveyard);
        Leave(game, library);
        Draw(game, P0);
        Assert.Equal((Zone.Graveyard, drawn, library - 1), (In(game, imp), Hand(game), Library(game)));
    }

    [Fact]
    public void Duplicity_trades_your_hand_and_costs_a_card_each_turn()
    {
        var game = Open();
        var five = Lay(game, "top Opt, top Shock, top Divination, top Lava Spike, top Disenchant");
        var it = Buy(game, "Duplicity", "{3}{U}{U}");
        Assert.Equal("Exile,Exile,Exile,Exile,Exile", Zones(game, five));
        Assert.All(five, x => Assert.Equal((true, false), (game.State.Object(x).FaceDown, game.State.Object(x).IsKnownTo(P1))));
        var held = Lay(game, "hand Murder, hand Cancel");
        Turn(game, P1, Step.Upkeep, Step.End);
        Assert.Equal("Hand,Hand", Zones(game, held));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("Exile,Exile", "Hand,Hand,Hand,Hand,Hand", true), (Zones(game, held), Zones(game, five), game.State.Object(held[0]).FaceDown));
        Combat(game, Step.End, []);
        Assert.Equal((4, 1), (Hand(game), game.P0().Graveyard.Count));
        Dies(game, it);
        Assert.Equal("Graveyard,Graveyard", Zones(game, held));
    }

    [Fact]
    public void Duplicity_may_be_left_alone_and_empties_when_it_changes_hands()
    {
        var game = Open(new Mind(yes: false), new Mind("Duplicity"));
        var five = Lay(game, "top Opt, top Shock, top Divination, top Lava Spike, top Disenchant");
        Put(game, "Duplicity");
        Settle(game);
        var held = Lay(game, "hand Murder");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("Hand", "Exile,Exile,Exile,Exile,Exile"), (Zones(game, held), Zones(game, five)));
        Turn(game, P1);
        Cast(game, "Steal Enchantment", P1);
        Assert.Equal((1, 0, "Graveyard,Graveyard,Graveyard,Graveyard,Graveyard"), (On(game, "Duplicity", P1), On(game, "Duplicity"), Zones(game, five)));
    }

    [Fact]
    public void Pyromancers_Swath_adds_two_and_empties_your_hand_each_turn()
    {
        var game = Open(new Mind("P1;Foe"), new Mind("P0"));
        Buy(game, "Pyromancer's Swath", "{2}{R}");
        var all = Lay(game, "their Foe 2/9, Mine 2/2, hand Opt, hand Shock, their hand Opt");
        Cast(game, "Shock");
        Cast(game, "Lightning Bolt");
        Cast(game, "Shock", P1);
        Hit(game, all[1], P1, 1);
        Assert.Equal(("18:15", 5), (Lives(game), Damage(game, all[0])));
        Begin(game, Step.End);
        Assert.Equal((0, 1), (Hand(game), Hand(game, P1)));
        Lay(game, "hand Opt");
        Turn(game, P1, Step.End);
        Assert.Equal((0, 1), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Tanazir_Quandrix_doubles_counters_and_lends_its_size()
    {
        var me = new Mind("Mine");
        var game = Open(me);
        var all = Lay(game, "Mine 2/2, Plain 1/1, their Foe 2/2");
        Count(game, all[0], "+1/+1", 3);
        Count(game, all[2], "+1/+1", 1);
        var it = Buy(game, "Tanazir Quandrix", "{3}{G}{U}");
        Assert.Equal(("4/4", true, true, 6, "Mine|Plain|Tanazir Quandrix"), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Trample"), Counters(game, all[0]), me.Seen[0]));
        Count(game, it, "+1/+1", 1);
        game.Emit(new SummoningSicknessCleared(P0));
        Attacks(game, it);
        Assert.Equal("5/5,11/11,5/5,3/3", string.Join(",", new[] { it, all[0], all[1], all[2] }.Select(x => PT(game, x))));
        Strike(game);
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, all[1]));
    }

    [Fact]
    public void Tanazir_Quandrix_may_leave_the_others_as_they_are()
    {
        var game = Open(new Mind(yes: false));
        var (it, mine) = (Put(game, "Tanazir Quandrix"), One(game, "Mine 2/2"));
        Settle(game);
        Attacks(game, it);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Fractal_Harness_comes_on_a_Fractal_and_doubles_its_counters()
    {
        var game = Open(new Mind("Mine"));
        var harness = Buy(game, "Fractal Harness", "{3}{2}{G}", more: true);
        var token = Tokens(game).Single();
        Assert.Equal(("3/3 Blue Green Creature Fractal", 3, token.Id), (Looks(game, token.Id), Counters(game, token.Id), game.State.Object(harness).AttachedTo));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [token.Id]);
        Assert.Equal((6, 14), (Counters(game, token.Id), Life(game, P1)));
        var mine = One(game, "Mine 2/2");
        game.Emit(new StepBegan(Step.Main2, P0));
        Pay(game, harness, "{2}");
        Assert.Equal(mine, game.State.Object(harness).AttachedTo);
        Turn(game, P0);
        Count(game, mine, "+1/+1", 1);
        Fight(game, [token.Id, mine]);
        Assert.Equal((6, 2), (Counters(game, token.Id), Counters(game, mine)));
    }

    [Fact]
    public void Fractal_Harness_for_nothing_has_nobody_to_wear_it()
    {
        var game = Open();
        var harness = Buy(game, "Fractal Harness", "{2}{G}", more: true);
        Assert.Equal((0, Zone.Battlefield, null), (Tokens(game).Count, In(game, harness), game.State.Object(harness).AttachedTo));
    }

    [Fact]
    public void Death_Kiss_grows_monstrous_and_goads_as_many()
    {
        var me = new Mind("Foe|Other");
        var game = Open(me);
        var it = Buy(game, "Death Kiss", "{5}{R}");
        var all = Lay(game, "their Foe 2/2, their Other 3/3, their Third 1/1, Mine 2/2");
        Assert.Equal("5/5", PT(game, it));
        Pay(game, it, "{4}{R}", x: true);
        Assert.Equal(("7/7", "Foe|Other|Third", "True,True,False"), (PT(game, it), me.Seen[0], string.Join(",", all[..3].Select(x => Goaded(game, x)))));
        Turn(game, P1);
        Assert.Equal("Foe|Other", Attacks(game));
        Assert.Equal(("2/2", "3/3"), (PT(game, all[0]), PT(game, all[1])));
        Turn(game, P0);
        Attacks(game, all[3]);
        Assert.Equal("2/2", PT(game, all[3]));
    }

    [Fact]
    public void Curie_Emergent_Intelligence_draws_her_base_power()
    {
        var game = Open();
        var it = Buy(game, "Curie, Emergent Intelligence", "{1}{U}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("1/3", PT(game, it));
        Count(game, it, "+1/+1", 2);
        Fight(game, [it]);
        Assert.Equal((17, 1), (Life(game, P1), Hand(game)));
    }

    [Fact]
    public void Curie_Emergent_Intelligence_becomes_the_creature_she_exiles()
    {
        var me = new Mind();
        var game = Open(me);
        var it = Put(game, "Curie, Emergent Intelligence");
        var all = Lay(game, "Solemn Simulacrum, Mine 2/2, Rock is Artifact, their Bot is Artifact-Creature");
        me.Aim("Solemn Simulacrum");
        Count(game, all[0], "+1/+1", 1);
        Pay(game, it, "{1}{U}");
        Assert.Equal((Zone.Exile, "2/2 Colorless Artifact Creature Golem", "Solemn Simulacrum"), (In(game, all[0]), Looks(game, it), game.State.Object(it).Card.Name));
        var before = Hand(game);
        Count(game, it, "+1/+1", 1);
        Fight(game, [it]);
        Assert.Equal((17, 2), (Life(game, P1), Hand(game) - before));
        Assert.False(Offered(game, it, "{9}{U}"));
    }

    [Fact]
    public void Curie_Emergent_Intelligence_needs_another_nontoken_artifact_creature()
    {
        var game = Open();
        var it = Put(game, "Curie, Emergent Intelligence");
        Lay(game, "Mine 2/2, Rock is Artifact, their Bot is Artifact-Creature");
        Assert.False(Offered(game, it, "{1}{U}"));
        Put(game, "Ornithopter");
        Assert.True(Offered(game, it, "{1}{U}"));
    }

    [Theory]
    [InlineData("Thought Sponge", 0, "1/1", 1)]
    [InlineData("Thought Sponge", 3, "4/4", 5)]
    public void Thought_Sponge_soaks_up_their_draws_and_gives_them_back(string name, int drawn, string size, int cards)
    {
        var game = Open();
        Draw(game, P0, 5);
        Draw(game, P1, drawn);
        var it = Buy(game, name, "{3}{U}");
        Assert.Equal((size, true), (PT(game, it), Has(game, it, "Flash")));
        if (drawn > 0)
            Count(game, it, "+1/+1", 1);
        Dies(game, it);
        Assert.Equal(5 + cards, Hand(game));
    }

    [Fact]
    public void Waste_Not_profits_from_each_kind_of_discard()
    {
        var game = Open(new Mind("P1"), new Mind());
        Buy(game, "Waste Not", "{1}{B}");
        var (creature, land, spell) = (One(game, "their hand Foe 2/2"), default(ObjectId), default(ObjectId));
        game.Discard(P1, creature);
        Settle(game);
        Assert.Equal(("2/2 Black Creature Zombie", 0), (Made(game), Hand(game)));
        land = One(game, "their hand Forest");
        Pool(game, "");
        game.Discard(P1, land);
        Settle(game);
        Assert.Equal((2, 2, 1, 0), (game.P0().Pool.Of(Color.Black), game.P0().Pool.Total, Tokens(game).Count, Hand(game)));
        spell = One(game, "their hand Shock");
        Pool(game, "");
        game.Discard(P1, spell);
        Settle(game);
        Assert.Equal((1, 1, 0), (Hand(game), Tokens(game).Count, game.P0().Pool.Total));
        foreach (var card in Lay(game, "hand Shock, hand Forest, hand Mine 2/2"))
            game.Discard(P0, card);
        Settle(game);
        Assert.Equal((1, 1, 0), (Hand(game), Tokens(game).Count, game.P0().Pool.Total));
    }

    [Fact]
    public void Acquisition_Octopus_draws_alone_or_worn()
    {
        var me = new Mind("Mine", "unattach");
        var game = Open(me);
        var it = Buy(game, "Acquisition Octopus", "{2}{U}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("2/2 Blue Artifact Creature Equipment Octopus", Looks(game, it));
        var mine = One(game, "Mine 3/3");
        Fight(game, [it, mine]);
        Assert.Equal((15, 1), (Life(game, P1), Hand(game)));
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}");
        Assert.Equal((mine, false), (game.State.Object(it).AttachedTo, Now(game, it).Types.Contains("Creature")));
        Turn(game, P0);
        Fight(game, [mine]);
        Assert.Equal((12, 2), (Life(game, P1), Hand(game)));
        game.Emit(new StepBegan(Step.Main2, P0));
        Pay(game, it, "{2}");
        Assert.Equal((null, "2/2"), (game.State.Object(it).AttachedTo, PT(game, it)));
    }

    [Fact]
    public void Liliana_Dreadhorde_General_draws_for_the_dead_and_has_each_sacrifice_two()
    {
        var game = Open(new Mind("Mine|Cub"), new Mind("Foe|Other"));
        var it = Buy(game, "Liliana, Dreadhorde General", "{4}{B}{B}");
        var all = Lay(game, "Mine 2/2, Cub 1/1, Third 1/1, their Foe 2/2, their Other 1/1, their Last 1/1");
        Dies(game, all[2]);
        Assert.Equal((6, 1), (Loyalty(game, it), Hand(game)));
        Use(game, it, "sacrifices two");
        Assert.Equal((2, 3, "Graveyard,Graveyard,Graveyard,Graveyard,Graveyard,Battlefield"), (Loyalty(game, it), Hand(game), Zones(game, all)));
        Turn(game, P0);
        Use(game, it, "create");
        Assert.Equal((3, "2/2 Black Creature Zombie"), (Loyalty(game, it), Made(game)));
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal(4, Hand(game));
    }

    [Fact]
    public void Liliana_Dreadhorde_General_leaves_an_opponent_one_of_each_type()
    {
        var game = Open(them: new Mind("Gem;Foe;Rite;Plains"));
        var it = Put(game, "Liliana, Dreadhorde General");
        Count(game, it, "loyalty", 9 - Loyalty(game, it));
        var all = Lay(game, "Mine 2/2, Pal 2/2, their Foe 2/2, their Other 2/2, their Gem is Artifact, their Rock is Artifact, their Rite is Enchantment, their Oath is Enchantment, their Plains, their Forest");
        Use(game, it, "chooses a permanent");
        Assert.Equal(("Battlefield,Battlefield", 2, 4, 1), (Zones(game, all[0], all[1]), 2, game.State.Battlefield.Count(x => x.Controller == P1), game.State.Battlefield.Count(x => x.Controller == P1 && x.Card.Types.Contains("Land"))));
        Assert.Equal(4, game.State.Battlefield.Where(x => x.Controller == P1).SelectMany(x => x.Card.Types).Distinct().Count());
    }

    [Fact]
    public void Grim_Haruspex_reads_the_entrails_of_your_dead()
    {
        var game = Open();
        var it = Buy(game, "Grim Haruspex", "{2}{B}");
        Assert.Equal("3/2", PT(game, it));
        var all = Lay(game, "Mine 2/2, their Foe 2/2, Other 2/2");
        Cast(game, "Raise the Alarm");
        Dies(game, Tokens(game)[0].Id);
        Dies(game, all[1]);
        Assert.Equal(0, Hand(game));
        Dies(game, all[0]);
        Assert.Equal(1, Hand(game));
        Dies(game, it);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Grim_Haruspex_sees_nothing_face_down()
    {
        var game = Open();
        var it = Buy(game, "Grim Haruspex", "{3}", "face down");
        var all = Lay(game, "Mine 2/2, Other 2/2");
        Dies(game, all[0]);
        Assert.Equal(("2/2 Colorless Creature", 0), (Looks(game, it), Hand(game)));
        Pool(game, "{B}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == it), P0);
        Dies(game, all[1]);
        Assert.Equal(("3/2", 1, 0), (PT(game, it), Hand(game), game.P0().Pool.Total));
    }

    [Fact]
    public void Shadow_the_Hedgehog_draws_for_the_swift()
    {
        var game = Open();
        var it = Buy(game, "Shadow the Hedgehog", "{B}{B}{R}{R}");
        Assert.Equal(("4/2", true), (PT(game, it), Has(game, it, "Haste")));
        var all = Lay(game, "Mine 2/2, Swift 2/2 +Haste, Sly 2/2 +Flash, their Foe 2/2 +Haste");
        Dies(game, all[0]);
        Dies(game, all[3]);
        Assert.Equal(0, Hand(game));
        Dies(game, all[1]);
        Dies(game, all[2]);
        Assert.Equal(2, Hand(game));
        Dies(game, it);
        Assert.Equal(3, Hand(game));
    }

    [Theory]
    [InlineData("Shadow the Hedgehog", "Darksteel Ingot", false)]
    [InlineData("Shadow the Hedgehog", "Island", true)]
    public void Shadow_the_Hedgehog_splits_the_second_with_mana_from_an_artifact(string name, string source, bool mayRespond)
    {
        var game = Open();
        var all = Lay(game, $"{source}, their hand Shock, hand Opt, their Viscera Seer, their Foe 1/1");
        Put(game, name);
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == all[2]), P0);
        Assert.Equal((true, 1), (Tapped(game, all[0]), game.State.Stack.Count));
        Assert.Equal((mayRespond, mayRespond), (CanCast(game, all[1], P1), Offered(game, all[3], by: P1)));
    }

    [Fact]
    public void The_Blue_Spirit_lets_the_first_creature_ambush_and_draws_for_it()
    {
        var game = Open();
        var it = Buy(game, "The Blue Spirit", "{3}{U}");
        Assert.Equal("2/4", PT(game, it));
        var held = Lay(game, "hand Mine 2/2, hand Other 2/2, hand Third 2/2, hand Divination");
        Turn(game, P1);
        Attacks(game, One(game, "their Foe 2/2"));
        Assert.Equal(4, Hand(game));
        Assert.Equal((true, false), (CanCast(game, held[0]), CanCast(game, held[3])));
        CastIt(game, held[0]);
        Assert.Equal((Zone.Battlefield, 4), (In(game, held[0]), Hand(game)));
        Assert.False(CanCast(game, held[1]));
        Cast(game, "Raise the Alarm");
        Assert.Equal((4, 2), (Hand(game), Tokens(game).Count));
        Strike(game);
        Turn(game, P0);
        CastIt(game, held[1]);
        Assert.Equal(3, Hand(game));
    }

    [Fact]
    public void Aeon_Chronicler_waits_and_draws()
    {
        var game = Open();
        Lay(game, "hand Opt, hand Opt");
        var it = Put(game, "Aeon Chronicler", zone: Zone.Hand);
        Assert.Null(Way(game, it, "{3}{U}", "suspend"));
        Buy(game, it, "{2}{3}{U}", "suspend", more: true);
        Assert.Equal((Zone.Exile, 2, 2), (In(game, it), Counters(game, it, "time"), Hand(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(2, Hand(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Exile, 1, 3), (In(game, it), Counters(game, it, "time"), Hand(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 4, "4/4", true), (In(game, it), Hand(game), PT(game, it), Has(game, it, "Haste")));
    }

    [Fact]
    public void Aeon_Chronicler_is_as_big_as_your_hand()
    {
        var game = Open();
        Lay(game, "hand Opt, hand Opt, hand Opt");
        var it = Buy(game, "Aeon Chronicler", "{3}{U}{U}");
        Assert.Equal("3/3", PT(game, it));
        Draw(game, P0);
        Count(game, it, "time", 1);
        Count(game, it, "time", -1);
        Assert.Equal(("4/4", 4), (PT(game, it), Hand(game)));
    }

    [Fact]
    public void Nezahal_Primal_Tide_cannot_be_countered_and_draws_for_their_spells()
    {
        var game = Open(them: new Mind("Nezahal, Primal Tide"));
        var it = Buy(game, "Nezahal, Primal Tide", "{5}{U}{U}", settle: false);
        Cast(game, "Cancel", P1);
        Assert.Equal((Zone.Battlefield, "7/7", 0), (In(game, it), PT(game, it), Hand(game)));
        Cast(game, "Opt", P1);
        Assert.Equal(1, Hand(game));
        Cast(game, "Divination");
        Assert.Equal(3, Hand(game));
        Draw(game, P0, 7);
        Turn(game, P1);
        Assert.Equal(10, Hand(game));
        Cast(game, Bear, P1);
        Assert.Equal(10, Hand(game));
    }

    [Fact]
    public void Nezahal_Primal_Tide_dives_for_three_cards()
    {
        var game = Open();
        var it = Put(game, "Nezahal, Primal Tide");
        var held = Lay(game, "hand Opt, hand Shock");
        Assert.False(Offered(game, it));
        Lay(game, "hand Cancel");
        Count(game, it, "+1/+1", 1);
        Pay(game, it);
        Assert.Equal((Zone.Exile, 0, 3), (In(game, it), Hand(game), game.P0().Graveyard.Count));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, true, "7/7"), (In(game, it), Tapped(game, it), PT(game, it)));
    }

    [Fact]
    public void Insight_is_drawn_from_their_green_spells()
    {
        var game = Open();
        Buy(game, "Insight", "{2}{U}");
        Lay(game, "Mine 2/2");
        Cast(game, "Giant Growth");
        Cast(game, "Shock", P1);
        Assert.Equal(0, Hand(game));
        Turn(game, P1);
        Cast(game, Bear, P1);
        Assert.Equal((1, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Hermit_and_Lone_Wolf_of_the_Natterknolls_draw_for_spells_in_your_turn()
    {
        var game = Open();
        var it = Buy(game, "Hermit of the Natterknolls // Lone Wolf of the Natterknolls", "{2}{G}");
        Assert.Equal("2/3 Green Creature Human Werewolf", Looks(game, it));
        Cast(game, "Shock", P1);
        Cast(game, "Giant Growth");
        Assert.Equal(1, Hand(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(1, Hand(game));
        Cast(game, "Giant Growth", P1);
        Assert.Equal(1, Hand(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Contains("Human", Now(game, it).Subtypes);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("3/5 Green Creature Werewolf", Looks(game, it));
        Turn(game, P0);
        Cast(game, "Giant Growth", P1);
        Assert.Equal(3, Hand(game));
        Cast(game, "Giant Growth");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("3/5", PT(game, it));
        Cast(game, "Giant Growth", P1);
        Cast(game, "Giant Growth", P1);
        Assert.Equal(3, Hand(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Contains("Human", Now(game, it).Subtypes);
    }

    [Fact]
    public void River_Kelpie_draws_for_what_comes_from_graveyards()
    {
        var game = Open(new Mind("Mine"));
        var it = Buy(game, "River Kelpie", "{3}{U}{U}");
        Assert.Equal(("3/3", 0), (PT(game, it), Hand(game)));
        var all = Lay(game, "grave Mine 2/2, grave Think Twice, their grave Think Twice");
        Cast(game, "Zombify");
        Assert.Equal((Zone.Battlefield, 1), (In(game, all[0]), Hand(game)));
        Buy(game, all[1], "{2}{U}", "flashback");
        Assert.Equal(3, Hand(game));
        Buy(game, all[2], "{2}{U}", "flashback", P1);
        Assert.Equal((4, 1), (Hand(game), Hand(game, P1)));
        Cast(game, "Think Twice");
        Assert.Equal(5, Hand(game));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, "2/2", 6), (In(game, it), PT(game, it), Hand(game)));
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, 6), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Vanquishers_Banner_leads_one_type()
    {
        var game = Open(new Mind(says: "Goblin"));
        Buy(game, "Vanquisher's Banner", "{5}");
        var all = Lay(game, "Mine 2/2, Gob 1/1 Goblin, their Foe 2/2 Goblin");
        Assert.Equal("2/2,2/2,2/2", string.Join(",", all.Select(x => PT(game, x))));
        Cast(game, Creature("Piker", 2, 1, "Goblin", "{1}{R}"));
        Assert.Equal(1, Hand(game));
        Cast(game, Bear);
        Cast(game, "Dragon Fodder");
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        Cast(game, Creature("Piker", 2, 1, "Goblin", "{1}{R}"), P1);
        Assert.Equal((1, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Sungold_Sentinel_exiles_from_graveyards_as_it_comes_and_attacks()
    {
        var me = new Mind("Shock;-");
        var game = Open(me);
        var all = Lay(game, "grave Opt, their grave Shock, their hand Cancel");
        var it = Buy(game, "Sungold Sentinel", "{1}{W}");
        Assert.Equal(("3/2", "Opt|Shock", "Graveyard,Exile,Hand"), (PT(game, it), me.Seen[0], Zones(game, all)));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [it]);
        Assert.Equal(Zone.Graveyard, In(game, all[0]));
        me.Aim("Opt");
        Turn(game, P0);
        Attacks(game, it);
        Assert.Equal(Zone.Exile, In(game, all[0]));
    }

    [Fact]
    public void Sungold_Sentinel_hides_from_a_color_with_a_coven()
    {
        var game = Open(new Mind(says: "red"), new Mind("Mine"));
        var it = Put(game, "Sungold Sentinel");
        var all = Lay(game, "Mine 2/2, Twin 2/1, their Red 1/1 {R}, their Green 1/1 {G}, their hand Shock, their hand Unsummon");
        Assert.False(Offered(game, it, "{1}{W}"));
        Lay(game, "Cub 1/1");
        Pay(game, it, "{1}{W}");
        Fight(game, [it], (all[2], it));
        Assert.Equal(17, Life(game, P1));
        game.Emit(new Untapped(it));
        Fight(game, [it], (all[3], it));
        Assert.Equal((17, Zone.Graveyard), (Life(game, P1), In(game, all[3])));
    }

    [Theory]
    [InlineData("Sungold Sentinel", "red", false)]
    [InlineData("Sungold Sentinel", "blue", true)]
    public void Sungold_Sentinel_has_hexproof_from_that_color_this_turn(string name, string color, bool hit)
    {
        var them = new Mind("P0;P0");
        var game = Open(new Mind(says: color), them);
        var it = Put(game, name);
        Lay(game, "Mine 2/2, Cub 1/1");
        Pay(game, it, "{1}{W}");

        Cast(game, "Shock", P1);
        Assert.Equal(hit, them.Seen[0].Contains(name));
        Turn(game, P1);
        Cast(game, "Shock", P1);
        Assert.Contains(name, them.Seen[1]);
    }

    [Fact]
    public void Brutal_Cathar_locks_up_a_creature_by_day_and_turns_by_night()
    {
        var me = new Mind("Foe");
        var game = Open(me, new Mind("Brutal Cathar"));
        var all = Lay(game, "their Foe 2/2, their Other 2/2, Mine 2/2");
        var it = Buy(game, "Brutal Cathar // Moonrage Brute", "{2}{W}");
        Assert.Equal(("2/2", "Exile,Battlefield,Battlefield", "Foe|Other"), (PT(game, it), Zones(game, all), me.Seen[0]));
        Turn(game, P1, Step.Untap);
        Assert.Equal("2/2", PT(game, it));
        Turn(game, P0, Step.Untap);
        Assert.Equal(("3/3 Red Creature Werewolf", true, Zone.Exile), (Looks(game, it), Has(game, it, "FirstStrike"), In(game, all[0])));
        game.Emit(new StepBegan(Step.Main1, P0));
        Cast(game, "Opt");
        Cast(game, "Opt");
        me.Aim("Other");
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal(("2/2 White Creature Human Soldier Werewolf", "Exile,Exile,Battlefield"), (Looks(game, it), Zones(game, all)));
        Dies(game, it);
        Assert.Equal(("Battlefield,Battlefield,Battlefield", P1), (Zones(game, all), game.State.Object(all[0]).Controller));
    }

    [Theory]
    [InlineData("Brutal Cathar // Moonrage Brute", true, 17, 2)]
    [InlineData("Brutal Cathar // Moonrage Brute", false, 20, 0)]
    public void Moonrage_Brute_the_back_of_Brutal_Cathar_wards_for_life(string name, bool pays, int life, int damage)
    {
        var game = Open(them: new Mind("Moonrage Brute", yes: pays));
        var it = Put(game, name);
        Settle(game);
        Turn(game, P0, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.Equal("3/3 Red Creature Werewolf", Looks(game, it));
        Cast(game, "Shock", P1);
        Assert.Equal((life, damage), (Life(game, P1), Damage(game, it)));
    }

    [Fact]
    public void Henchbots_hold_a_tapped_creature()
    {
        var me = new Mind("Foe");
        var game = Open(me);
        var all = Lay(game, "their tapped Foe 2/2, their Awake 2/2, tapped Mine 2/2");
        var it = Buy(game, "Henchbots", "{4}");
        Assert.Equal(("2/3", "Exile,Battlefield,Battlefield", "Foe"), (PT(game, it), Zones(game, all), me.Seen[0]));
        game.MoveToZone(it, Zone.Hand);
        Assert.Equal((Zone.Battlefield, P1), (In(game, all[0]), game.State.Object(all[0]).Controller));
    }

    [Fact]
    public void World_Breaker_exiles_as_it_is_cast()
    {
        var me = new Mind("Plains");
        var game = Open(me, new Mind("World Breaker"));
        var all = Lay(game, "Mine 2/2, their Foe 2/2, their Rock is Artifact, their Rite is Enchantment, their Plains, tapped Forest");
        var it = Buy(game, "World Breaker", "{6}{G}", settle: false);
        Cast(game, "Cancel", P1);
        Assert.Equal((Zone.Graveyard, "Battlefield,Battlefield,Battlefield,Battlefield,Exile,Battlefield", "Forest|Plains|Rite|Rock"), (In(game, it), Zones(game, all), me.Seen[0]));
        Assert.False(Offered(game, it, "{G}{G}{G}"));
        Pay(game, it, "{3}");
        Assert.Equal("Hand,Graveyard", Zones(game, it, all[5]));
    }

    [Fact]
    public void World_Breaker_has_no_color_and_reach()
    {
        var game = Open(new Mind("Rock"));
        Lay(game, "Rock is Artifact");
        var it = Buy(game, "World Breaker", "{6}{G}");
        Assert.Equal(("5/7 Colorless Creature Eldrazi", true), (Looks(game, it), Has(game, it, "Reach")));
        Assert.False(Offered(game, it, "{3}"));
    }

    [Fact]
    public void Puresteel_Angel_exiles_colored_artifacts()
    {
        var game = Open();
        var all = Lay(game, "Red is Artifact {R}, Gray is Artifact {2}, their Blue is Artifact-Creature {U}, their Plain is Artifact {1}, their Foe 2/2, Rite is Enchantment {W}");
        var it = Buy(game, "Puresteel Angel", "{8}");
        Assert.Equal(("4/4", true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Indestructible")));
        Assert.Equal("Exile,Battlefield,Exile,Battlefield,Battlefield,Battlefield", Zones(game, all));
    }

    [Fact]
    public void Puresteel_Angel_saves_you_from_losing_once()
    {
        var game = Open();
        var it = Put(game, "Puresteel Angel");
        Fight(game, [it]);
        Assert.Equal((16, 1), (Life(game, P1), game.State.Emblems.Count()));
        Lay(game, "grave Opt, grave Shock");
        game.Emit(new PoisonChanged(P0, 3));
        Hit(game, One(game, "their Foe 2/2"), P0, 25);
        Assert.Equal((20, 0, 42, 0, 0, false), (Life(game), game.P0().Graveyard.Count, Library(game), game.P0().Poison, game.State.Emblems.Count(), game.State.Over));
        Hit(game, it, P0, 25);
        Assert.True(game.State.Over);
    }

    [Fact]
    public void Hazezon_Tamar_raises_an_army_from_your_lands_in_your_next_upkeep()
    {
        var game = Open();
        Lay(game, "2 tapped Forest");
        var it = Buy(game, "Hazezon Tamar", "{4}{R}{G}{W}");
        Assert.Equal(("2/4", 0), (PT(game, it), Tokens(game).Count));
        Lay(game, "tapped Plains");
        Turn(game, P1, Step.Upkeep);
        Assert.Empty(Tokens(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(string.Join("; ", Enumerable.Repeat("1/1 White Red Green Creature Sand Warrior", 3)), Made(game));
        var all = Lay(game, "Mine 2/2 Warrior, their Foe 2/2 Sand-Warrior");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(3, Tokens(game).Count);
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal((0, "Battlefield,Exile"), (Tokens(game).Count, Zones(game, all)));
    }

    [Fact]
    public void Dual_Nature_doubles_creatures_and_their_leaving()
    {
        var game = Open();
        var it = Buy(game, "Dual Nature", "{4}{G}{G}");
        var mine = Cast(game, Creature("Mine", 3, 3));
        var foe = One(game, "their Foe 2/2");
        Assert.Equal(("3/3 Green Creature Bear", "2/2 Green Creature Bear"), (Made(game), Made(game, P1)));
        Cast(game, "Raise the Alarm");
        Assert.Equal(3, Tokens(game).Count);
        game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal((3, 0), (Tokens(game).Count, Tokens(game, P1).Count));
        var cub = One(game, "Cub 1/1");
        Assert.Equal(4, Tokens(game).Count);
        Dies(game, mine);
        Assert.Equal((1, 0), (On(game, "Cub") - 1, On(game, "Mine")));
        Dies(game, it);
        Assert.Equal(("1/1 White Creature Soldier; 1/1 White Creature Soldier", Zone.Battlefield), (Made(game), In(game, cub)));
    }

    [Fact]
    public void Dual_Nature_removes_every_token_of_that_name_even_theirs()
    {
        var game = Open();
        Put(game, "Dual Nature");
        var mine = One(game, "Twin 2/2");
        One(game, "their Twin 2/2");
        Assert.Equal((1, 1), (Tokens(game).Count, Tokens(game, P1).Count));
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal((0, 1), (Tokens(game).Count, Tokens(game, P1).Count));
        Dies(game, mine);
        Assert.Equal((0, 1), (Tokens(game, P1).Count, On(game, "Twin", P1)));
    }

    [Fact]
    public void Sword_of_Kaldra_exiles_whatever_its_bearer_hurts()
    {
        var game = Open(new Mind("Mine"));
        var sword = Buy(game, "Sword of Kaldra", "{4}");
        var all = Lay(game, "Mine 1/1, their Foe 2/9, their Other 2/9");
        OnlyAsASorcery(game, sword, "{4}");
        Pay(game, sword, "{4}");
        Assert.Equal("6/6", PT(game, all[0]));
        Hit(game, all[0], all[1], 1);
        Assert.Equal(Zone.Exile, In(game, all[1]));
        Fight(game, [all[0]], (all[2], all[0]));
        Assert.Equal(("Battlefield,Exile,Exile", 20), (Zones(game, all), Life(game, P1)));
        Hit(game, all[0], P1, 1);
        Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void Emrakul_the_Aeons_Torn_brings_another_turn_and_annihilates()
    {
        var game = Open(them: new Mind("Emrakul, the Aeons Torn"));
        var it = Buy(game, "Emrakul, the Aeons Torn", "{15}", settle: false);
        Cast(game, "Cancel", P1);
        Assert.Equal((Zone.Battlefield, "15/15", true), (In(game, it), PT(game, it), Has(game, it, "Flying")));
        Assert.Equal([P0], game.ExtraTurns);
        var all = Lay(game, "their Foe 2/2, 7 their Forest");
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [it]);
        Assert.Equal((5, 2), (Life(game, P1), game.State.Battlefield.Count(x => x.Controller == P1)));
    }

    [Fact]
    public void Emrakul_the_Aeons_Torn_shuns_colored_spells_and_graveyards()
    {
        var them = new Mind("Foe;-");
        var game = Open(them: them);
        var it = Put(game, "Emrakul, the Aeons Torn");
        Lay(game, "their Foe 2/9");
        Cast(game, "Shock", P1);
        Assert.Equal("Foe|P0|P1", them.Seen[0]);
        Lay(game, "grave Opt, grave Shock, their grave Opt");
        Dies(game, it);
        Assert.Equal((Zone.Library, 0, 43, 2, 0), (In(game, it), game.P0().Graveyard.Count, Library(game), game.P1().Graveyard.Count, game.ExtraTurns.Count));
        it = Put(game, "Emrakul, the Aeons Torn", zone: Zone.Hand);
        game.Discard(P0, it);
        Settle(game);
        Assert.Equal(Zone.Library, In(game, it));
    }

    [Fact]
    public void The_Tarrasque_fights_as_it_attacks()
    {
        var me = new Mind("Foe");
        var game = Open(me, new Mind("The Tarrasque"));
        var it = Buy(game, "The Tarrasque", "{6}{G}{G}{G}");
        Assert.Equal(("10/10", true), (PT(game, it), Has(game, it, "Haste")));
        var all = Lay(game, "their Foe 3/3, their Other 2/2, Mine 1/1");
        Attacks(game, it);
        Assert.Equal(("Foe|Other", "Graveyard,Battlefield,Battlefield", 3), (me.Seen[0], Zones(game, all), Damage(game, it)));
        Strike(game);
        Cast(game, "Shock", P1, each: 2);
        Assert.Equal(3, Damage(game, it));
        Cast(game, "Shock", P1, each: 3);
        Assert.Equal(10, Life(game, P1));
    }

    [Theory]
    [InlineData("The Tarrasque", 8, 3)]
    [InlineData("The Tarrasque", 11, 5)]
    public void The_Tarrasque_is_warded_by_ten_mana(string name, int lands, int damage)
    {
        var game = Open(new Mind("Foe"), new Mind("The Tarrasque"));
        var it = Buy(game, name, "{6}{G}{G}{G}");
        Hit(game, it, it, 3);
        Lay(game, $"{lands} their Mountain");
        var shock = Put(game, "Shock", P1, Zone.Hand);
        Pool(game, "", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().Single(x => x.Card == shock), P1);
        Settle(game);
        Assert.Equal(damage, Damage(game, it));
    }

    [Fact]
    public void The_Tarrasque_put_down_uncast_has_neither_haste_nor_ward()
    {
        var game = Open(them: new Mind("The Tarrasque"));
        var it = Put(game, "The Tarrasque");
        Assert.False(Has(game, it, "Haste"));
        var shock = Put(game, "Shock", P1, Zone.Hand);
        Pool(game, "{R}", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().Single(x => x.Card == shock), P1);
        Settle(game);
        Assert.Equal(2, Damage(game, it));
    }

    [Fact]
    public void Wolverine_Fierce_Fighter_fights_and_heals_with_each_new_wound()
    {
        var me = new Mind("Foe");
        var game = Open(me);
        var all = Lay(game, "their Foe 2/9, Mine 2/2");
        var it = Buy(game, "Wolverine, Fierce Fighter", "{2}{R}{G}");
        Assert.Equal(("3/5", true, 3, 2, "Foe|Mine"), (PT(game, it), Has(game, it, "Haste"), Damage(game, all[0]), Damage(game, it), me.Seen[0]));
        Hit(game, all[0], it, 4);
        Assert.Equal((Zone.Battlefield, 4), (In(game, it), Damage(game, it)));
        Hit(game, all[0], it, 1);
        Assert.Equal((Zone.Battlefield, 1), (In(game, it), Damage(game, it)));
        Hit(game, all[0], it, 5);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Edgar_King_of_Figaro_draws_for_artifacts()
    {
        var game = Open();
        Lay(game, "Rock is Artifact, Bot is Artifact-Creature, their Gem is Artifact, Mine 2/2");
        var it = Buy(game, "Edgar, King of Figaro", "{4}{U}{U}");
        Assert.Equal(("4/5", 2), (PT(game, it), Hand(game)));
    }

    [Fact]
    public void Edgar_King_of_Figaro_wins_the_first_flip_of_each_turn()
    {
        var game = Open();
        Put(game, "Edgar, King of Figaro");
        foreach (var turns in new[] { 1, 1 })
        {
            Toss(game, false);
            Cast(game, "Stitch in Time");
            Assert.Equal(turns, game.ExtraTurns.Count);
            Toss(game, false);
            Cast(game, "Stitch in Time");
            Assert.Equal(turns, game.ExtraTurns.Count);
            Turn(game, P1);
            Toss(game, false);
            Cast(game, "Stitch in Time", P1);
            Assert.Equal(turns, game.ExtraTurns.Count);
            game.ExtraTurns.Clear();
            Turn(game, P0);
        }
    }

    [Fact]
    public void Keruga_the_Macrosage_draws_for_your_dear_permanents()
    {
        var game = Open();
        Lay(game, "Mine 2/2 {2}{G}, Rock is Artifact {4}, Cub 1/1 {1}{G}, their Foe 2/2 {3}{G}, tapped Forest");
        var it = Buy(game, "Keruga, the Macrosage", "{3}{G}{U}", more: true);
        Assert.Equal(("5/4", 2), (PT(game, it), Hand(game)));
        it = Put(game, "Keruga, the Macrosage", zone: Zone.Hand);
        Assert.Equal((false, false, true), (Castable(game, it, "{3}{R}{U}"), Castable(game, it, "{2}{U}{U}"), Castable(game, it, "{3}{U}{U}")));
    }

    [Fact]
    public void Plagon_Lord_of_the_Beach_draws_for_the_sturdy_and_lets_them_hit()
    {
        var me = new Mind();
        var game = Open(me);
        var all = Lay(game, "Mine 1/4, Flat 2/2, Cub 3/1, their Foe 1/4");
        var it = Buy(game, "Plagon, Lord of the Beach", "{2}{U}");
        Assert.Equal(("0/3", 2), (PT(game, it), Hand(game)));
        Assert.False(Offered(game, it, "{R}"));
        Assert.True(Offered(game, it, "{W}"));
        me.Aim("Mine");
        Pay(game, it, "{U}");
        Assert.Equal(("Cub|Flat|Mine|Plagon, Lord of the Beach", "1/4"), (me.Seen[^1], PT(game, all[0])));
        Fight(game, [all[0], all[2]]);
        Assert.Equal(20 - 4 - 3, Life(game, P1));
        Turn(game, P0);
        Fight(game, [all[0]]);
        Assert.Equal(12, Life(game, P1));
    }

    [Fact]
    public void Mana_Cache_stores_what_lands_were_left_untapped()
    {
        var game = Open();
        var it = Buy(game, "Mana Cache", "{1}{R}{R}");
        Lay(game, "2 Forest, tapped Forest, 3 their Plains, Mine 2/2");
        Begin(game, Step.End);
        Assert.Equal(2, Counters(game, it, "charge"));
        Turn(game, P1, Step.End);
        Assert.Equal(5, Counters(game, it, "charge"));
        Turn(game, P1);
        Assert.Equal(("", "C"), (MadeBy(game, it, P0), MadeBy(game, it, P1)));
        Assert.Equal(4, Counters(game, it, "charge"));
        Combat(game, Step.End, []);
        Assert.Equal("", MadeBy(game, it, P1));
        Turn(game, P0);
        Assert.Equal("C", MadeBy(game, it, P0));
    }

    /// <summary>Takes a mana ability of this permanent that is offered to the player, and says what mana came of it.</summary>
    static string MadeBy(Game game, ObjectId source, PlayerId who)
    {
        game.TapsForManaByHand = [who];
        Pool(game, "", who);
        game.Emit(new PriorityGiven(who));
        var all = game.LegalActions(who);
        var way = all.OfType<ActivateAbility>().Cast<LegalAction>().Concat(all.OfType<TapForMana>()).FirstOrDefault(x => x is ActivateAbility { } a && a.Source == source || x is TapForMana { } t && t.Source == source);
        if (way is not null)
            game.Take(way, who);
        Settle(game);
        game.TapsForManaByHand = [];
        var pool = game.State.Player(who).Pool;
        return string.Concat(Colors.All.Select(x => string.Concat(Enumerable.Repeat(ManaCost.Symbol(x), pool.Of(x))))) + new string('C', pool.Colorless);
    }

    [Theory]
    [InlineData("Tesak, Judith's Hellhound", true, "4/4", true, 0)]
    [InlineData("Tesak, Judith's Hellhound", false, "3/3", false, 1)]
    public void Tesak_Judiths_Hellhound_is_unleashed_or_not(string name, bool yes, string size, bool haste, int blocks)
    {
        var game = Open(new Mind(yes: yes));
        var it = Buy(game, name, "{3}{R}");
        Assert.Equal((size, haste), (PT(game, it), Has(game, it, "Haste")));
        Turn(game, P1);
        var foe = One(game, "their Foe 2/2");
        Attacks(game, foe);
        Combat(game, Step.DeclareBlockers, [], (it, foe));
        Assert.Equal(blocks, game.State.Battlefield.Count(x => x.Blocking is not null));
    }

    [Fact]
    public void Tesak_Judiths_Hellhound_unleashes_other_Dogs_and_makes_mana_for_the_pack()
    {
        var game = Open();
        var it = Put(game, "Tesak, Judith's Hellhound");
        var (dog, cat) = (Cast(game, Creature("Hound", 2, 2, "Dog")), Cast(game, Creature("Tom", 2, 2, "Cat")));
        Assert.Equal((1, 0, true, false), (Counters(game, dog), Counters(game, cat), Has(game, dog, "Haste"), Has(game, cat, "Haste")));
        var foe = Put(game, Creature("Stray", 2, 2, "Dog"), P1, Zone.Hand);
        var before = game.Log.Count;
        Attacks(game, it, dog);
        Assert.Equal("RR", string.Concat(game.Log.Skip(before).OfType<ManaAdded>().Where(x => x.Player == P0).Select(x => string.Concat(Enumerable.Repeat(ManaCost.Symbol(x.Color.Value), x.Amount)))));
        Strike(game);
        Turn(game, P1);
        Cast(game, game.State.Object(foe).Card, P1);
        Assert.Equal(0, game.State.Battlefield.Where(x => x.Controller == P1).Sum(x => x.CountersOf("+1/+1")));
    }

    [Theory]
    [InlineData("Luminate Primordial", "Foe", "Exile,Battlefield,Battlefield", 25)]
    [InlineData("Luminate Primordial", "-", "Battlefield,Battlefield,Battlefield", 20)]
    public void Luminate_Primordial_exiles_a_creature_for_its_power_in_life(string name, string aim, string zones, int life)
    {
        var me = new Mind(aim);
        var game = Open(me);
        var all = Lay(game, "their Foe 5/2, their Other 2/2, Mine 3/3");
        var it = Buy(game, name, "{5}{W}{W}");
        Assert.Equal(("4/7", true, zones, $"20:{life}", "Foe|Other"), (PT(game, it), Has(game, it, "Vigilance"), Zones(game, all), Lives(game), me.Seen[0]));
    }

    [Fact]
    public void Acererak_the_Archlich_returns_until_his_tomb_is_done()
    {
        var game = Open();
        var it = Buy(game, "Acererak the Archlich", "{2}{B}");
        Assert.Equal((Zone.Hand, 1), (In(game, it), game.Log.OfType<Ventured>().Count(x => x.Player == P0)));
        game.Emit(new DungeonCompleted(P0, "Tomb of Annihilation"));
        Buy(game, it, "{2}{B}");
        Assert.Equal((Zone.Battlefield, "5/5", 1), (In(game, it), PT(game, it), game.Log.OfType<Ventured>().Count()));
    }

    [Theory]
    [InlineData("Acererak the Archlich", true, "Graveyard", "")]
    [InlineData("Acererak the Archlich", false, "Battlefield", "2/2 Black Creature Zombie")]
    public void Acererak_the_Archlich_raises_a_Zombie_unless_a_creature_is_given_up(string name, bool pays, string zone, string made)
    {
        var game = Open(them: new Mind("Foe", yes: pays));
        game.Emit(new DungeonCompleted(P0, "Tomb of Annihilation"));
        var it = Put(game, name);
        var foe = One(game, "their Foe 2/2");
        Attacks(game, it);
        Assert.Equal((zone, made, ""), (Zones(game, foe), Made(game), Made(game, P1)));
    }

    [Fact]
    public void Acererak_the_Archlich_raises_a_Zombie_when_they_have_no_creature()
    {
        var game = Open();
        game.Emit(new DungeonCompleted(P0, "Tomb of Annihilation"));
        Attacks(game, Put(game, "Acererak the Archlich"));
        Assert.Equal("2/2 Black Creature Zombie", Made(game));
    }

    [Theory]
    [InlineData("Bandit's Talent", "Shock", "Hand,Graveyard,Hand")]
    [InlineData("Bandit's Talent", "", "")]
    public void Bandits_Talent_takes_a_nonland_card_or_two(string name, string gives, string zones)
    {
        var game = Open(them: new Mind(gives == "" ? "Plains|Forest" : gives, yes: gives != ""));
        var all = Lay(game, "their hand Forest, their hand Shock, their hand Plains, hand Opt");
        Buy(game, name, "{1}{B}");
        Assert.Equal((gives == "" ? 1 : 2, 1), (Hand(game, P1), Hand(game)));
        if (zones != "")
            Assert.Equal(zones, Zones(game, all[..3]));
    }

    [Fact]
    public void Bandits_Talent_takes_two_lands_from_a_hand_of_lands()
    {
        var game = Open();
        Lay(game, "their hand Forest, their hand Forest, their hand Plains");
        Buy(game, "Bandit's Talent", "{1}{B}");
        Assert.Equal(1, Hand(game, P1));
    }

    [Theory]
    [InlineData("Bandit's Talent", 1, 18, 2)]
    [InlineData("Bandit's Talent", 2, 20, 1)]
    public void Bandits_Talent_preys_on_empty_hands(string name, int cards, int life, int drawn)
    {
        var game = Open();
        var it = Put(game, name);
        Settle(game);
        Lay(game, $"{cards} their hand Shock");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(20, Life(game, P1));
        Turn(game, P0);
        Assert.False(Offered(game, it, "{3}{B}", "level 3"));
        Pay(game, it, "{B}", "level 2");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal($"20:{life}", Lives(game));
        Turn(game, P0, Step.Upkeep, Step.Draw);
        Assert.Equal(($"20:{life}", 1), (Lives(game), Hand(game)));
        game.Emit(new StepBegan(Step.Main1, P0));
        Pay(game, it, "{3}{B}", "level 3");
        Turn(game, P1, Step.Draw);
        Assert.Equal((1, cards + 1), (Hand(game), Hand(game, P1)));
        game.MoveToZone(game.P1().Hand[^1], Zone.Exile);
        Turn(game, P0, Step.Draw);
        Assert.Equal(1 + drawn, Hand(game));
    }

    [Fact]
    public void Geralf_the_Fleshwright_stitches_a_growing_horde()
    {
        var game = Open();
        var it = Buy(game, "Geralf, the Fleshwright", "{2}{U}");
        Assert.Equal(("2/3", 0), (PT(game, it), Tokens(game).Count));
        Cast(game, "Opt");
        Assert.Equal("2/2 Blue Black Creature Rogue Zombie", Made(game));
        Cast(game, "Opt");
        Cast(game, "Opt");
        Assert.Equal("2/2,3/3,4/4", string.Join(",", Tokens(game).Select(x => PT(game, x.Id)).Order()));
        Lay(game, "their Foe 2/2 Zombie");
        var last = One(game, "Mine 1/1 Zombie");
        Assert.Equal("4/4", PT(game, last));
        Turn(game, P0);
        Cast(game, "Opt");
        Assert.Equal(3, Tokens(game).Count);
        Turn(game, P1);
        Cast(game, "Opt");
        Cast(game, "Opt");
        Assert.Equal(3, Tokens(game).Count);
        Assert.Equal("1/1", PT(game, One(game, "New 1/1 Zombie")));
    }

    [Theory]
    [InlineData("Tar Fiend", "Mine|Cub", "8/8", 1)]
    [InlineData("Tar Fiend", "-", "4/4", 3)]
    public void Tar_Fiend_devours_and_empties_a_hand(string name, string eaten, string size, int left)
    {
        var game = Open(new Mind($"{eaten};P1"));
        Lay(game, "Mine 2/2, Cub 1/1, 3 their hand Shock, 3 hand Opt");
        var it = Buy(game, name, "{5}{B}");
        Assert.Equal((size, left, 3), (PT(game, it), Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData("Bladecoil Serpent", "{U}{U}{U}{U}{B}{B}{R}{R}", 2, 1, "6/4", true)]
    [InlineData("Bladecoil Serpent", "{U}{U}{U}{B}{R}{G}", 1, 2, "5/4", false)]
    [InlineData("Bladecoil Serpent", "{R}{R}{R}{R}{B}{B}{B}{B}", 0, 0, "7/4", true)]
    public void Bladecoil_Serpent_pays_out_by_the_colors_spent(string name, string mana, int drawn, int held, string size, bool fast)
    {
        var game = Open();
        Lay(game, "2 their hand Shock");
        var it = Buy(game, name, mana, more: true);
        Assert.Equal((drawn, held, size, fast, fast), (Hand(game), Hand(game, P1), PT(game, it), Has(game, it, "Haste"), Has(game, it, "Trample")));
        Turn(game, P1);
        Assert.Equal(("5/4", false), (PT(game, it), Has(game, it, "Haste")));
    }

    [Fact]
    public void Akroan_Horse_is_given_away_and_lets_out_Soldiers()
    {
        var game = Open();
        var it = Buy(game, "Akroan Horse", "{4}");
        Assert.Equal(("0/4", true, P1, P0), (PT(game, it), Has(game, it, "Defender"), game.State.Object(it).Controller, game.State.Object(it).Owner));
        Turn(game, P0, Step.Upkeep);
        Assert.Empty(Tokens(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("1/1 White Creature Soldier", ""), (Made(game), Made(game, P1)));
    }

    [Fact]
    public void Wolverine_Riders_muster_Elves_and_gain_life_for_them()
    {
        var game = Open();
        var it = Buy(game, "Wolverine Riders", "{4}{G}{G}");
        Assert.Equal(("4/4", "20:20"), (PT(game, it), Lives(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("1/1 Green Creature Elf Warrior", 21), (Made(game), Life(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((2, 22), (Tokens(game).Count, Life(game)));
        Lay(game, "Mine 2/5 Elf, their Foe 2/5 Elf, Cub 2/5");
        Assert.Equal("27:20", Lives(game));
    }

    [Fact]
    public void Path_of_Bravery_rewards_the_healthy_and_every_attacker()
    {
        var game = Open();
        Buy(game, "Path of Bravery", "{2}{W}");
        var all = Lay(game, "Mine 2/2, Other 2/2, Home 2/2, their Foe 2/2");
        Assert.Equal("3/3,2/2", $"{PT(game, all[0])},{PT(game, all[3])}");
        SetLife(game, 18);
        Assert.Equal("2/2", PT(game, all[0]));
        Attacks(game, all[0], all[1]);
        Assert.Equal((20, "3/3"), (Life(game), PT(game, all[2])));
        Strike(game);
        Turn(game, P1);
        Attacks(game, all[3]);
        Assert.Equal("20:14", Lives(game));
    }

    [Fact]
    public void Zoraline_Cosmos_Caller_gains_for_Bats_and_raises_a_permanent()
    {
        var me = new Mind("Gem");
        var game = Open(me);
        var all = Lay(game, "grave Gem is Artifact {3}, grave Opt, grave Forest, grave Big 5/5 {3}{G}, their grave Foe 2/2, Plains, Swamp");
        var it = Put(game, "Zoraline, Cosmos Caller", zone: Zone.Hand);
        Pool(game, "{1}{W}{B}");
        Buy(game, it, "{1}{W}{B}", more: true);
        Assert.Equal(("3/3", true, true, 18, "Gem"), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Vigilance"), Life(game), me.Seen[0]));
        Assert.Equal((Zone.Battlefield, 1, true, true), (In(game, all[0]), Counters(game, all[0], "finality"), Tapped(game, all[5]), Tapped(game, all[6])));
        Dies(game, all[0]);
        Assert.Equal(Zone.Exile, In(game, all[0]));
        game.Emit(new SummoningSicknessCleared(P0));
        var bats = Lay(game, "Bat 1/1 Bat, Mine 1/1, their Vamp 1/1 Bat");
        Attacks(game, it, bats[0], bats[1]);
        Assert.Equal(20, Life(game));
        Strike(game);
        Turn(game, P1);
        Attacks(game, bats[2]);
        Assert.Equal(20, Life(game));
    }

    [Fact]
    public void Zoraline_Cosmos_Caller_may_be_left_unpaid_and_asks_again_as_she_attacks()
    {
        var me = new Mind(yes: false);
        var game = Open(me);
        var it = Put(game, "Zoraline, Cosmos Caller");
        var all = Lay(game, "grave Gem is Artifact {3}, 2 Plains, 2 Swamp");
        Attacks(game, it);
        Assert.Equal((Zone.Graveyard, 21, 0), (In(game, all[0]), Life(game), me.Seen.Count));
        game = Open(new Mind("Gem"));
        it = Put(game, "Zoraline, Cosmos Caller");
        all = Lay(game, "2 tapped Plains, tapped Swamp");
        all = Lay(game, "grave Gem is Artifact {3}, Plains, Swamp");
        Attacks(game, it);
        Assert.Equal((Zone.Battlefield, 19), (In(game, all[0]), Life(game)));
    }

    [Fact]
    public void Authority_of_the_Consuls_taps_newcomers_and_gains_life()
    {
        var game = Open();
        Buy(game, "Authority of the Consuls", "{W}");
        var mine = Cast(game, Bear);
        Assert.Equal((false, 20), (Tapped(game, mine), Life(game)));
        Turn(game, P1);
        var foe = Cast(game, Bear, P1);
        var rock = Cast(game, Thing("Rock", "{1}", "Artifact"), P1);
        Assert.Equal((true, false, "21:20"), (Tapped(game, foe), Tapped(game, rock), Lives(game)));
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal(("23:20", 2), (Lives(game), Tokens(game, P1).Count(x => x.Tapped)));
    }

    [Fact]
    public void Titania_Voice_of_Gaea_gains_for_buried_lands()
    {
        var game = Open(new Mind("P0"));
        var it = Buy(game, "Titania, Voice of Gaea // Titania, Gaea Incarnate", "{1}{G}{G}");
        Assert.Equal(("3/4", true), (PT(game, it), Has(game, it, "Reach")));
        Cast(game, "Tome Scour");
        Assert.Equal((22, 6), (Life(game), game.P0().Graveyard.Count));
        game.Discard(P0, One(game, "hand Forest"));
        Settle(game);
        Dies(game, One(game, "Forest"));
        Assert.Equal(26, Life(game));
        Dies(game, One(game, "their Forest"));
        Dies(game, One(game, "Mine 2/2"));
        Assert.Equal("26:20", Lives(game));
    }

    [Fact]
    public void Titania_Voice_of_Gaea_melds_with_Argoth()
    {
        var game = Open();
        var it = Put(game, "Titania, Voice of Gaea // Titania, Gaea Incarnate");
        var argoth = Put(game, "Argoth, Sanctum of Nature // Titania, Gaea Incarnate");
        var lands = Lay(game, "3 grave Forest, tapped Plains")[..3];
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("3/4", PT(game, it));
        lands = [.. lands, .. Lay(game, "grave Forest")];
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("3/4", PT(game, it));
        Turn(game, P0, Step.Upkeep);
        foreach (var plains in game.State.Battlefield.Where(x => x.Controller == P0 && !x.Tapped && x.Card.Name == "Plains").ToList())
            game.Emit(new Tapped(plains.Id));
        var melded = game.State.Battlefield.Single(x => x.Controller == P0 && Now(game, x.Id).Types.Contains("Creature")).Id;
        Assert.Equal(("5/5 Green Creature Avatar Elemental", 4), (Looks(game, melded), game.State.Battlefield.Count(x => lands.Contains(x.Id) && x.Tapped)));
        Assert.Equal("True,True,True,True", string.Join(",", new[] { "Reach", "Vigilance", "Trample", "Haste" }.Select(x => Has(game, melded, x))));
        Pay(game, melded, "{3}{G}");
        var land = lands.Single(x => Counters(game, x) == 4);
        Assert.Equal(("4/4 Colorless Creature Land Elemental Forest", true, "5/5"), (Looks(game, land), Has(game, land, "Haste"), PT(game, melded)));
    }

    [Fact]
    public void Enduring_Angel_turns_into_the_Enforcer_instead_of_death()
    {
        var them = new Mind("P1;P1");
        var game = Open(them: them);
        var it = Buy(game, "Enduring Angel // Angelic Enforcer", "{2}{W}{W}{W}");
        Assert.Equal(("3/3", true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "DoubleStrike")));
        var foe = One(game, "their Foe 2/9");

        Turn(game, P1);
        Cast(game, "Lava Spike", P1);
        Assert.Equal(("20:17", "P1"), (Lives(game), them.Seen[0]));
        Hit(game, foe, P0, 25);
        Assert.Equal((3, "3/3 White Creature Angel", true, false, false), (Life(game), Looks(game, it), Has(game, it, "Flying"), Has(game, it, "DoubleStrike"), game.State.Over));
        Cast(game, "Lava Spike", P1);
        Assert.Equal(("3:14", "P1", "P1"), (Lives(game), them.Seen[0], them.Seen[1]));
        Turn(game, P0);
        Attacks(game, it);
        Assert.Equal((6, "6/6"), (Life(game), PT(game, it)));
        Strike(game);
        Assert.Equal("6:8", Lives(game));
        Hit(game, foe, P0, 6);
        Assert.True(game.State.Over);
    }

    [Fact]
    public void Glimmerpost_counts_every_Locus()
    {
        var game = Open();
        Lay(game, "Cloudpost, their Cloudpost, Forest");
        var it = PlayLand(game, "Glimmerpost");
        Assert.Equal(("23:20", "C"), (Lives(game), TapsFor(game, it)));
    }

    [Fact]
    public void Arctic_Nishoba_ages_and_leaves_life()
    {
        var game = Open();
        var it = Buy(game, "Arctic Nishoba", "{5}{G}");
        Assert.Equal(("6/6", true), (PT(game, it), Has(game, it, "Trample")));
        Lay(game, "2 Forest, Plains");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, 1), (Counters(game, it, "age"), game.State.Battlefield.Count(x => x.Tapped)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((2, 2), (Counters(game, it, "age"), game.State.Battlefield.Count(x => x.Tapped)));
        Dies(game, it);
        Assert.Equal("24:20", Lives(game));
    }

    [Fact]
    public void Arctic_Nishoba_unpaid_dies_with_its_last_age()
    {
        var game = Open();
        var it = Put(game, "Arctic Nishoba");
        Lay(game, "2 Mountain");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, "22:20"), (In(game, it), Lives(game)));
    }

    [Fact]
    public void Transcendence_turns_loss_into_gain_until_it_is_too_much()
    {
        var game = Open();
        SetLife(game, 5);
        Settle(game);
        Buy(game, "Transcendence", "{3}{W}{W}{W}");
        var foe = One(game, "their Foe 2/2");
        Hit(game, foe, P0, 3, combat: false);
        Assert.Equal((8, false), (Life(game), game.State.Over));
        game.DealDamage(foe, TargetRef.Of(P0), 10, true);
        game.CheckStateAndTriggers();
        Assert.Equal((-2, false), (Life(game), game.State.Over));
        Settle(game);
        Assert.Equal((18, false), (Life(game), game.State.Over));
        Hit(game, foe, P1, 2);
        Assert.Equal("18:18", Lives(game));
        Hit(game, foe, P0, 2);
        Assert.Equal((20, true, P1), (Life(game), game.State.Over, game.State.Winner));
    }

    [Theory]
    [InlineData("Lightkeeper of Emeria", "{3}{W}", 0)]
    [InlineData("Lightkeeper of Emeria", "{3}{W}{W}{W}", 2)]
    public void Lightkeeper_of_Emeria_gains_two_for_each_kick(string name, string mana, int kicks)
    {
        var game = Open();
        var it = Buy(game, name, mana, more: true);
        Assert.Equal(("2/4", true, 20 + 2 * kicks), (PT(game, it), Has(game, it, "Flying"), Life(game)));
    }

    [Fact]
    public void Angel_of_Destiny_heals_both_sides_of_a_hit()
    {
        var game = Open();
        var it = Buy(game, "Angel of Destiny", "{3}{W}{W}");
        Assert.Equal(("2/6", true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "DoubleStrike")));
        game.Emit(new SummoningSicknessCleared(P0));
        var all = Lay(game, "Mine 3/3, their Foe 4/4");
        Fight(game, [it, all[0]]);
        Assert.Equal("27:20", Lives(game));
        Hit(game, all[0], P1, 2, combat: false);
        Assert.Equal("27:18", Lives(game));
        Turn(game, P1);
        Fight(game, [all[1]]);
        Assert.Equal("23:18", Lives(game));
    }

    [Theory]
    [InlineData("Angel of Destiny", 31, true, true)]
    [InlineData("Angel of Destiny", 30, true, false)]
    [InlineData("Angel of Destiny", 40, false, false)]
    public void Angel_of_Destiny_ends_it_with_enough_life(string name, int life, bool attacks, bool over)
    {
        var game = Open();
        var it = Put(game, name);
        var mine = One(game, "Mine 1/1");
        SetLife(game, life);
        if (attacks)
            Fight(game, [it]);
        else
            Fight(game, [mine]);
        Combat(game, Step.End, []);
        Assert.Equal((over, over ? P0 : (PlayerId?)null), (game.State.Over, game.State.Winner));
    }

    [Fact]
    public void Aetherflux_Conduit_stores_the_mana_you_spend()
    {
        var game = Open();
        var it = Buy(game, "Aetherflux Conduit", "{6}");
        Assert.Equal(0, Energy(game));
        Buy(game, "Divination", "{2}{U}");
        Assert.Equal(3, Energy(game));
        Buy(game, "Fireball", "{4}{R}", more: true);
        Assert.Equal(8, Energy(game));
        Buy(game, "Ornithopter", "{0}", more: true);
        Cast(game, "Opt", P1);
        Assert.Equal((8, 0), (Energy(game), Energy(game, P1)));
        game.Emit(new EnergyChanged(P0, 41));
        Assert.False(Offered(game, it));
        game.Emit(new EnergyChanged(P0, 1));
        Lay(game, "top Meteor Golem, hand Forest");
        Pay(game, it, "{T}");
        Assert.Equal((0, 1), (Energy(game), On(game, "Meteor Golem")));
        Assert.Equal(2 + 7, Hand(game));
    }

    [Fact]
    public void Aetherstorm_Roc_gathers_energy_and_strikes()
    {
        var me = new Mind();
        var game = Open(me);
        var it = Buy(game, "Aetherstorm Roc", "{2}{W}{W}");
        Assert.Equal(("3/3", true, 1), (PT(game, it), Has(game, it, "Flying"), Energy(game)));
        var all = Lay(game, "Mine 2/2, their Foe 2/2, their Other 2/2");
        Assert.Equal((2, 0), (Energy(game), Energy(game, P1)));
        game.Emit(new SummoningSicknessCleared(P0));
        me.Aim("Foe");
        Attacks(game, it);
        Assert.Equal((0, "4/4", true, false, "Foe|Other"), (Energy(game), PT(game, it), Tapped(game, all[1]), Tapped(game, all[2]), me.Seen[0]));
    }

    [Theory]
    [InlineData("Aetherstorm Roc", 1, true)]
    [InlineData("Aetherstorm Roc", 2, false)]
    public void Aetherstorm_Roc_needs_two_energy_and_your_word(string name, int energy, bool yes)
    {
        var game = Open(new Mind("Foe", yes: yes));
        var it = Put(game, name);
        Settle(game);
        game.Emit(new EnergyChanged(P0, energy - Energy(game)));
        var foe = One(game, "their Foe 2/2");
        Attacks(game, it);
        Assert.Equal((energy, "3/3", false), (Energy(game), PT(game, it), Tapped(game, foe)));
    }

    [Fact]
    public void Dynavolt_Tower_charges_with_spells_and_discharges()
    {
        var game = Open(new Mind("Mine;Mine;P1"));
        var it = Buy(game, "Dynavolt Tower", "{3}");
        Lay(game, "Mine 2/2");
        Cast(game, "Giant Growth");
        Cast(game, "Giant Growth");
        Cast(game, Bear);
        Cast(game, "Opt", P1);
        Assert.Equal((4, 0), (Energy(game), Energy(game, P1)));
        Assert.False(Offered(game, it));
        Cast(game, "Raise the Alarm");
        Pay(game, it, "{T}");
        Assert.Equal((1, "20:17"), (Energy(game), Lives(game)));
    }

    [Fact]
    public void Sphinx_of_the_Revelation_turns_life_into_energy_into_cards()
    {
        var game = Open(new Mind(number: 3));
        var it = Buy(game, "Sphinx of the Revelation", "{3}{W}{U}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("4/5", true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Lifelink")));
        Fight(game, [it]);
        Assert.Equal(("24:16", 4), (Lives(game), Energy(game)));
        Cast(game, "Angel's Mercy", P1);
        Assert.Equal((4, 0), (Energy(game), Energy(game, P1)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{W}{U}{U}{T}", x: true);
        Assert.Equal((3, 1), (Hand(game), Energy(game)));
    }

    [Fact]
    public void Marit_Lages_Slumber_stirs_with_snow()
    {
        var game = Open();
        var it = Buy(game, "Marit Lage's Slumber", "{1}{U}");
        Assert.Equal(1, Scried(game));
        Lay(game, "Snow-Covered Island, Island, their Snow-Covered Island");
        Assert.Equal(2, Scried(game));
        Lay(game, "7 Snow-Covered Island");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 9), (In(game, it), Scried(game)));
        Lay(game, "Snow-Covered Forest");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0, Step.Upkeep);
        var token = Tokens(game).Single();
        Assert.Equal((Zone.Graveyard, "20/20 Black Creature Avatar", "Marit Lage"), (In(game, it), Looks(game, token.Id), token.Card.Name));
        Assert.Equal((true, true, true), (Has(game, token.Id, "Flying"), Has(game, token.Id, "Indestructible"), token.Card.Supertypes.Contains("Legendary")));
    }

    [Fact]
    public void Great_Goblin_Foul_Hearted_amasses_Goblins()
    {
        var game = Open();
        var it = Buy(game, "Great Goblin, Foul-Hearted", "{3}{B}{R}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("3/3", "3/3 Black Creature Army Goblin"), (PT(game, it), Made(game)));
        var army = Tokens(game)[0].Id;
        Assert.Equal((true, false), (Has(game, army, "Trample"), Has(game, it, "Trample")));
        Attacks(game, it);
        Assert.Equal((1, "6/6", 6), (Tokens(game).Count, PT(game, army), Counters(game, army)));
    }

    [Fact]
    public void Aven_Eternal_amasses_Zombies()
    {
        var game = Open();
        var it = Buy(game, "Aven Eternal", "{2}{U}");
        Assert.Equal(("2/2", true, "1/1 Black Creature Army Zombie"), (PT(game, it), Has(game, it, "Flying"), Made(game)));
        Dies(game, Tokens(game)[0].Id);
        var army = One(game, "Host 2/2 Goblin-Army");
        Cast(game, "Aven Eternal");
        Assert.Equal((0, "3/3 Green Creature Army Goblin Zombie"), (Tokens(game).Count, Looks(game, army)));
    }

    [Fact]
    public void Baron_Helmut_Zemo_connives_with_black_spells_from_the_hand()
    {
        var game = Open(new Mind("Shock;Forest"));
        var it = Buy(game, "Baron Helmut Zemo", "{B}{B}{B}");
        Assert.Equal(("3/3", 0), (PT(game, it), Hand(game)));
        Lay(game, "hand Shock");
        Cast(game, Creature("Rat", 1, 1, "Rat", "{B}"));
        Assert.Equal(("4/4", 1, 1), (PT(game, it), Hand(game), game.P0().Graveyard.Count));
        Cast(game, Creature("Rat", 1, 1, "Rat", "{B}"));
        Assert.Equal(("4/4", 1, 2), (PT(game, it), Hand(game), game.P0().Graveyard.Count));
        Cast(game, Bear);
        Turn(game, P1);
        Cast(game, Creature("Rat", 1, 1, "Rat", "{B}"), P1);
        Assert.Equal(("4/4", 2), (PT(game, it), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Baron_Helmut_Zemo_does_not_connive_for_a_spell_from_the_graveyard()
    {
        var game = Open();
        var it = Put(game, "Baron Helmut Zemo");
        var card = One(game, "grave Bump in the Night");
        Buy(game, card, "{5}{R}", "flashback");
        Assert.Equal(("20:17", "3/3", 0), (Lives(game), PT(game, it), Hand(game)));
    }

    [Fact]
    public void Baron_Helmut_Zemo_boasts_with_fifteen_black_symbols()
    {
        var game = Open(new Mind());
        var it = Put(game, "Baron Helmut Zemo");
        Lay(game, "grave Lich 5/5 Zombie {B}{B}{B}{B}{B}, grave Ghoul 3/3 Zombie {2}{B}{B}{B}{B}{B}, grave Opt");
        Fight(game, [it]);
        game.Emit(new StepBegan(Step.Main2, P0));
        Lay(game, "grave Wisp 1/1 Spirit {B}{B}{B}{B}");
        Assert.False(Offered(game, it));
        Lay(game, "grave Shade 2/2 Shade {B}{B}{B}{B}{B}");
        Assert.True(Offered(game, it));
        Turn(game, P0);
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Baron_Helmut_Zemo_casts_copies_of_the_black_cards_he_exiles()
    {
        var me = new Mind("Lich|Ghoul|Shade");
        var game = Open(me);
        var it = Put(game, "Baron Helmut Zemo");
        var all = Lay(game, "grave Lich 5/5 Zombie {B}{B}{B}{B}{B}, grave Ghoul 3/3 Zombie {2}{B}{B}{B}{B}{B}, grave Shade 2/2 Shade {B}{B}{B}{B}{B}, grave Foe 2/2");
        Fight(game, [it]);
        game.Emit(new StepBegan(Step.Main2, P0));
        Pay(game, it);
        Assert.Equal("Exile,Exile,Exile,Graveyard", Zones(game, all));
        Assert.Equal("2/2 Black Creature Shade; 3/3 Black Creature Zombie; 5/5 Black Creature Zombie", Made(game));
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Ugins_Mastery_manifests_for_colorless_creatures_and_turns_one_up()
    {
        var me = new Mind();
        var game = Open(me);
        Buy(game, "Ugin's Mastery", "{4}");
        var (second, first) = (Top(game, Creature("Hidden", 4, 4)), Top(game, "Shock"));
        Cast(game, Bear);
        Cast(game, Thing("Rock", "{1}", "Artifact"));
        Assert.Equal(Zone.Library, In(game, first));
        Cast(game, "Ornithopter");
        Cast(game, "Ornithopter");
        Assert.Equal(("2/2 Colorless Creature", "2/2 Colorless Creature", true), (Looks(game, first), Looks(game, second), game.State.Object(second).FaceDown));
        game.Emit(new SummoningSicknessCleared(P0));
        var big = One(game, "Big 3/3");
        Attacks(game, first, big);
        Assert.True(game.State.Object(second).FaceDown);
        Strike(game);
        Turn(game, P0);
        me.Aim("Hidden");
        Attacks(game, first, second, big);

        Assert.Equal((true, false, "4/4"), (game.State.Object(first).FaceDown, game.State.Object(second).FaceDown, PT(game, second)));
    }

    [Fact]
    public void Firkraag_Cunning_Instigator_goads_when_Dragons_attack()
    {
        var me = new Mind("Foe");
        var game = Open(me);
        var it = Buy(game, "Firkraag, Cunning Instigator", "{3}{U}{R}");
        Assert.Equal(("3/3", true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Haste")));
        var all = Lay(game, "Wyrm 2/2 Dragon, Mine 1/1, their Foe 2/2, their Other 2/2");
        Fight(game, [all[1]]);
        Assert.Empty(me.Seen);
        Turn(game, P0);
        Fight(game, [it, all[0]]);
        Assert.Equal(("Foe|Other", 1, true, false), (me.Seen[0], me.Seen.Count, Goaded(game, all[2]), Goaded(game, all[3])));
        Assert.Equal((14, "3/3", 0), (Life(game, P1), PT(game, it), Hand(game)));
        Turn(game, P1);
        Assert.Equal("Foe", Attacks(game));
        Strike(game);
        Assert.Equal((18, 0), (Life(game), Hand(game)));
        Turn(game, P0);
        Assert.False(Goaded(game, all[2]));
    }

    [Fact]
    public void Firkraag_Cunning_Instigator_profits_from_whoever_had_to_attack()
    {
        var game = Open();
        var it = Put(game, "Firkraag, Cunning Instigator");
        var all = Lay(game, "Mine 2/2, Other 2/2");
        Wear(game, "Shiny Impetus", all[0], P1);
        Fight(game, [all[0], all[1]]);
        Assert.Equal((14, 1, "4/4"), (Life(game, P1), Hand(game), PT(game, it)));
    }

    [Theory]
    [InlineData("Leader, Super-Genius", "Shock", "3/3")]
    [InlineData("Leader, Super-Genius", "Forest", "2/2")]
    public void Leader_Super_Genius_has_a_creature_connive_with_a_card_more(string name, string tossed, string size)
    {
        var me = new Mind($"Mine;{tossed}");
        var game = Open(me);
        var it = Buy(game, name, "{2}{U}{U}");
        Assert.Equal("1/3", PT(game, it));
        var all = Lay(game, "Mine 2/2, their Foe 2/2, hand Shock");
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(("Leader, Super-Genius|Mine", size, 2, tossed), (me.Seen[0], PT(game, all[0]), Hand(game), Names(game, game.P0().Graveyard)));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Seifer_Balamb_Rival_goads_whenever_you_attack()
    {
        var me = new Mind("Foe");
        var game = Open(me);
        var it = Buy(game, "Seifer, Balamb Rival", "{2}{B}{R}");
        Assert.Equal(("4/3", true), (PT(game, it), Has(game, it, "FirstStrike")));
        var all = Lay(game, "Mine 2/5, their Foe 2/2, their Other 2/2");
        Attacks(game, all[0]);
        Assert.Equal(("Foe|Other", true, false), (me.Seen[0], Goaded(game, all[1]), Goaded(game, all[2])));
        Combat(game, Step.DeclareBlockers, [], (all[1], all[0]), (all[2], all[0]));
        Assert.Equal((true, false), (Has(game, all[0], "Deathtouch"), Has(game, it, "Deathtouch")));
        Combat(game, Step.CombatDamage, []);
        Assert.Equal("Battlefield,Graveyard,Graveyard", Zones(game, all));
        Turn(game, P1);
        Assert.False(Has(game, all[0], "Deathtouch"));
    }

    [Fact]
    public void Seifer_Balamb_Rival_gives_no_deathtouch_for_a_single_blocker()
    {
        var game = Open();
        Put(game, "Seifer, Balamb Rival");
        var all = Lay(game, "Mine 1/5, their Foe 2/2, their Other 2/2");
        Attacks(game, all[0]);
        Strike(game, (all[1], all[0]));
        Assert.Equal((Zone.Battlefield, 1), (In(game, all[1]), Damage(game, all[1])));
    }

    [Fact]
    public void Vengeful_Ancestor_goads_and_punishes_the_goaded()
    {
        var me = new Mind("Foe;Mine");
        var game = Open(me);
        var all = Lay(game, "their Foe 2/2, their Other 2/2, Mine 1/1");
        var it = Buy(game, "Vengeful Ancestor", "{2}{R}{R}");
        Assert.Equal(("3/4", true, true, "Foe|Mine|Other|Vengeful Ancestor"), (PT(game, it), Has(game, it, "Flying"), Goaded(game, all[0]), me.Seen[0]));
        Turn(game, P1);
        Assert.Equal("Foe|Other", Attacks(game, all[1]));
        Assert.Equal("20:19", Lives(game));
        Strike(game);
        Turn(game, P0);
        Assert.False(Goaded(game, all[0]));
        Attacks(game, it);
        Assert.Equal((true, "16:19"), (Goaded(game, all[2]), Lives(game)));
    }

    [Fact]
    public void Student_of_Elements_flips_when_it_flies()
    {
        var game = Open(new Mind("Student of Elements"));
        var it = Buy(game, "Student of Elements // Tobita, Master of Winds", "{1}{U}");
        var all = Lay(game, "Mine 2/2, their Foe 2/2");
        Assert.Equal(("1/1 Blue Creature Human Wizard", false), (Looks(game, it), Has(game, all[0], "Flying")));
        var wings = Buy(game, "Flight", "{U}");
        Assert.Equal(("3/3 Blue Creature Human Wizard", true, false), (Looks(game, it), Has(game, all[0], "Flying"), Has(game, all[1], "Flying")));
        Dies(game, wings);
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("Silver Surfer, Galactus's Herald", true, 1)]
    [InlineData("Silver Surfer, Galactus's Herald", false, 0)]
    public void Silver_Surfer_Galactuss_Herald_may_find_his_master(string name, bool yes, int cards)
    {
        var game = Open(new Mind(yes: yes));
        Lay(game, "top Galactus; Devourer of Worlds, top Shock");
        var it = Buy(game, name, "{5}");
        Assert.Equal(("4/5", true, cards), (PT(game, it), Has(game, it, "Flying"), Hand(game)));
        if (yes)
            Assert.Equal("Galactus, Devourer of Worlds", HandOf(game));
    }

    [Fact]
    public void Silver_Surfer_Galactuss_Herald_points_a_creature_at_who_he_hit()
    {
        var me = new Mind();
        var game = Open(me);
        var all = Lay(game, "Mine 2/2, Other 2/2, their Foe 2/2");
        var it = Put(game, "Silver Surfer, Galactus's Herald");
        Settle(game);
        me.Aim("Mine");
        Fight(game, [it]);
        Assert.Equal((16, "Foe|Mine|Other|Silver Surfer, Galactus's Herald"), (Life(game, P1), me.Seen[^1]));
        Turn(game, P1);
        Assert.Equal("", Attacks(game));
        Turn(game, P0);
        Assert.Equal("Mine", Attacks(game));
        Strike(game);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("", Attacks(game));
    }

    [Fact]
    public void Gwenom_Remorseless_plays_from_the_library_for_life()
    {
        var game = Open(new Mind(yes: true));
        var it = Buy(game, "Gwenom, Remorseless", "{3}{B}{B}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("4/4", true, true), (PT(game, it), Has(game, it, "Deathtouch"), Has(game, it, "Lifelink")));
        var all = Lay(game, "top Divination, top Opt");
        Assert.False(CanCast(game, all[1]));
        Attacks(game, it);
        Assert.Equal((true, false), (game.State.Object(all[1]).IsKnownTo(P0), game.State.Object(all[1]).IsKnownTo(P1)));
        Strike(game);
        Assert.Equal("24:16", Lives(game));
        game.Emit(new StepBegan(Step.Main2, P0));
        Assert.Null(Way(game, all[0], ""));
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == all[1]), P0);
        Assert.Equal(23, Life(game));
        Settle(game);
        var land = One(game, "top Forest");
        Assert.True(CanCast(game, land));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == land), P0);
        Assert.Equal((Zone.Battlefield, 23), (In(game, land), Life(game)));
        var last = One(game, "top Opt");
        Turn(game, P1);
        Assert.False(CanCast(game, last));
    }

    [Fact]
    public void Paladin_Class_taxes_grows_and_leads_a_charge()
    {
        var me = new Mind("Mine");
        var game = Open(me);
        var it = Buy(game, "Paladin Class", "{W}");
        var all = Lay(game, "Mine 2/2, Second 1/1, Third 1/1, Home 1/1, their Foe 2/2, their hand Shock, hand Shock");
        Assert.Equal((false, true, true), (Castable(game, all[5], "{R}", P1), Castable(game, all[5], "{1}{R}", P1), Castable(game, all[6], "{R}")));
        Pay(game, it, "{2}{W}", "level 2");
        Assert.Equal(("3/3", "2/2"), (PT(game, all[0]), PT(game, all[4])));
        Attacks(game, all[0]);
        Strike(game);
        Assert.Equal(17, Life(game, P1));
        Turn(game, P1);
        Assert.True(Castable(game, all[5], "{R}", P1));
        Turn(game, P0);
        Pay(game, it, "{4}{W}", "level 3");
        Attacks(game, all[0], all[1], all[2]);
        Assert.Equal(("Mine|Second|Third", "5/5", "2/2", true, false), (me.Seen[0], PT(game, all[0]), PT(game, all[1]), Has(game, all[0], "DoubleStrike"), Has(game, all[1], "DoubleStrike")));
        Strike(game);
        Assert.Equal(17 - 10 - 4, Life(game, P1));
        Turn(game, P1);
        Assert.Equal(("3/3", false), (PT(game, all[0]), Has(game, all[0], "DoubleStrike")));
    }

    [Fact]
    public void Shantotto_Tactician_Magician_grows_with_the_mana_spent()
    {
        var game = Open(new Mind("P1;P1;P1;P1;P1;P1;P1;P1;P1"));
        var it = Buy(game, "Shantotto, Tactician Magician", "{1}{U}{R}");
        Assert.Equal("0/4", PT(game, it));
        Buy(game, "Lightning Bolt", "{R}");
        Assert.Equal(("1/4", 0), (PT(game, it), Hand(game)));
        Buy(game, "Lightning Strike", "{1}{R}");
        Assert.Equal(("3/4", 0), (PT(game, it), Hand(game)));
        Buy(game, "Fireball", "{3}{R}", more: true);
        Assert.Equal(("7/4", 1), (PT(game, it), Hand(game)));
        Cast(game, Creature("Ogre", 3, 3, "Ogre", "{3}{R}"));
        Cast(game, "Shock", P1);
        Assert.Equal(("7/4", 1), (PT(game, it), Hand(game)));
        Turn(game, P1);
        Assert.Equal("0/4", PT(game, it));
    }

    [Fact]
    public void Doran_Besieged_by_Time_makes_the_sturdy_cheap_and_evens_the_odds()
    {
        var game = Open();
        var it = Buy(game, "Doran, Besieged by Time", "{1}{W}{B}{G}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("0/5", PT(game, it));
        var all = Lay(game, "Wall 1/4 Bear {2}{G}, hand Snail 1/3 Snail {2}{G}, hand Even 3/3 Bear {2}{G}, their Foe 3/1, their hand Snail 1/3 Snail {2}{G}");
        Assert.Equal((true, false, false), (Castable(game, all[1], "{1}{G}"), Castable(game, all[1], "{G}"), Castable(game, all[2], "{1}{G}")));
        Attacks(game, it, all[0]);
        Assert.Equal(("5/10", "4/7"), (PT(game, it), PT(game, all[0])));
        Strike(game);
        Assert.Equal(11, Life(game, P1));
        Turn(game, P1);
        Assert.Equal(("0/5", false), (PT(game, it), Castable(game, all[4], "{1}{G}", P1)));
        Attacks(game, all[3]);
        Assert.Equal("3/1", PT(game, all[3]));
        game.Emit(new Untapped(it));
        Combat(game, Step.DeclareBlockers, [], (it, all[3]));
        Assert.Equal("5/10", PT(game, it));
    }

    [Theory]
    [InlineData("Ivory Tower", 7, 23)]
    [InlineData("Ivory Tower", 4, 20)]
    [InlineData("Ivory Tower", 1, 20)]
    public void Ivory_Tower_rewards_a_full_hand(string name, int cards, int life)
    {
        var game = Open();
        Buy(game, name, "{1}");
        Lay(game, $"{cards} hand Shock, 7 their hand Shock");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal($"{life}:20", Lives(game));
    }

    [Theory]
    [InlineData("The Rack", 0, 17)]
    [InlineData("The Rack", 2, 19)]
    [InlineData("The Rack", 4, 20)]
    public void The_Rack_stretches_an_empty_hand(string name, int cards, int life)
    {
        var game = Open();
        Buy(game, name, "{1}");
        if (cards > 0)
            Lay(game, $"{cards} their hand Shock");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal($"20:{life}", Lives(game));
    }

    [Fact]
    public void Shark_Typhoon_makes_Sharks_of_spells()
    {
        var game = Open(new Mind("P1"));
        Buy(game, "Shark Typhoon", "{5}{U}");
        Cast(game, "Divination");
        Assert.Equal(("3/3 Blue Creature Shark", true), (Made(game), Has(game, Tokens(game)[0].Id, "Flying")));
        Buy(game, "Fireball", "{4}{R}", more: true);
        Assert.Equal("3/3 Blue Creature Shark; 5/5 Blue Creature Shark", Made(game));
        Cast(game, Bear);
        Cast(game, "Opt", P1);
        Assert.Equal((2, 0), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData("Shark Typhoon", "{3}{1}{U}", "3/3 Blue Creature Shark")]
    [InlineData("Shark Typhoon", "{1}{U}", "")]
    public void Shark_Typhoon_is_cycled_for_a_Shark(string name, string mana, string made)
    {
        var game = Open();
        var card = Put(game, name, zone: Zone.Hand);
        Pay(game, card, mana, x: true);
        Assert.Equal((Zone.Graveyard, 1, made), (In(game, card), Hand(game), Made(game)));
        if (made != "")
            Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
    }

    [Fact]
    public void Fang_Rokus_Companion_lends_his_power_and_returns_as_a_Spirit()
    {
        var me = new Mind("Meatsqueak, Hoard Lord");
        var game = Open(me);
        var it = Buy(game, "Fang, Roku's Companion", "{3}{R}{R}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Flying")));
        var all = Lay(game, "Meatsqueak; Hoard Lord, Mine 2/2, their Geralf; the Fleshwright");
        Count(game, it, "+1/+1", 1);
        Attacks(game, it);
        Assert.Equal(("Meatsqueak, Hoard Lord", "7/3"), (me.Seen[0], PT(game, all[0])));
        Strike(game);
        Turn(game, P1);
        Assert.Equal("2/3", PT(game, all[0]));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, "4/4 Red Creature Dragon Spirit", P0), (In(game, it), Looks(game, it), game.State.Object(it).Controller));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Chandra_Legacy_of_Fire_burns_and_fuels_for_each_planeswalker()
    {
        var game = Open();
        var it = Buy(game, "Chandra, Legacy of Fire", "{4}{R}");
        Assert.Equal(3, Loyalty(game, it));
        Begin(game, Step.End);
        Assert.Equal("20:19", Lives(game));
        Lay(game, "Jace Beleren, their Liliana; Dreadhorde General");
        Begin(game, Step.End);
        Assert.Equal("20:17", Lives(game));
        Turn(game, P1, Step.End);
        Assert.Equal("20:17", Lives(game));
        Turn(game, P0);
        Pool(game, "");
        game.Take(Abilities(game, it).Single(x => x.Text.Contains("+1")), P0);
        Settle(game);
        Assert.Equal((4, 2, 2), (Loyalty(game, it), game.P0().Pool.Of(Color.Red), game.P0().Pool.Total));
    }

    [Fact]
    public void Chandra_Legacy_of_Fire_trades_loyalty_for_cards()
    {
        var game = Open(new Mind("Chandra, Legacy of Fire|Jace Beleren"));
        var it = Put(game, "Chandra, Legacy of Fire");
        var all = Lay(game, "Jace Beleren, top Shock, top Opt, top Forest");
        var loyalty = Loyalty(game, all[0]);
        game.Take(Abilities(game, it).Single(x => x.Text.Contains("[0]")), P0);
        Settle(game);
        Assert.Equal((2, loyalty - 1, "Library,Exile,Exile"), (Loyalty(game, it), Loyalty(game, all[0]), Zones(game, all[1..])));
        Assert.Equal((true, true), (CanCast(game, all[2]), CanCast(game, all[3])));
        Assert.Equal((false, true), (Castable(game, all[2], ""), Castable(game, all[2], "{U}")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, false), (CanCast(game, all[2]), CanCast(game, all[3])));
    }

    [Fact]
    public void Treeguard_Duo_strengthens_a_creature_by_your_number()
    {
        var me = new Mind("Mine");
        var game = Open(me);
        var all = Lay(game, "Mine 2/2, Cub 1/1, their Foe 2/2");
        var it = Buy(game, "Treeguard Duo", "{3}{G}");
        Assert.Equal(("3/4", "5/5", true, "Cub|Mine|Treeguard Duo"), (PT(game, it), PT(game, all[0]), Has(game, all[0], "Vigilance"), me.Seen[0]));
        One(game, "Late 1/1");
        Assert.Equal("5/5", PT(game, all[0]));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, all[0]), Has(game, all[0], "Vigilance")));
    }

    [Fact]
    public void Eriette_of_the_Charmed_Apple_drains_for_your_Auras_and_keeps_the_charmed_away()
    {
        var game = Open();
        var it = Buy(game, "Eriette of the Charmed Apple", "{1}{W}{B}");
        Assert.Equal("2/4", PT(game, it));
        var all = Lay(game, "Mine 2/2, their Foe 2/2, their Other 2/2, their Third 2/2");
        Wear(game, "Flight", all[1]);
        Wear(game, "Holy Strength", all[0]);
        Wear(game, "Flight", all[2], P1);
        Begin(game, Step.End);
        Assert.Equal("22:18", Lives(game));
        Turn(game, P1, Step.End);
        Assert.Equal("22:18", Lives(game));
        Turn(game, P1);
        Assert.Equal("Other|Third", Attacks(game, all[1], all[2], all[3]));
    }

    [Fact]
    public void Akroan_Hoplite_grows_with_the_attack()
    {
        var game = Open();
        var it = Buy(game, "Akroan Hoplite", "{R}{W}");
        game.Emit(new SummoningSicknessCleared(P0));
        var all = Lay(game, "Mine 2/2, Other 1/1, Home 1/1, their Foe 1/1");
        Attacks(game, it, all[0], all[1]);
        Assert.Equal(("4/2", "2/2"), (PT(game, it), PT(game, all[0])));
        Strike(game);
        Assert.Equal(13, Life(game, P1));
        Turn(game, P1);
        Assert.Equal("1/2", PT(game, it));
    }

    [Fact]
    public void Smaug_Wicked_Worm_counts_their_artifacts_and_draws_for_Treasure_mana()
    {
        var game = Open();
        Lay(game, "2 their Rock is Artifact, their Bot is Artifact-Creature, Gem is Artifact, their Foe 2/2");
        var it = Buy(game, "Smaug, Wicked Worm", "{3}{B}{R}");
        Assert.Equal(("5/5", true, "Colorless Artifact Treasure; Colorless Artifact Treasure; Colorless Artifact Treasure", 3), (PT(game, it), Has(game, it, "Flying"), Made(game), Tokens(game).Count(x => x.Tapped)));
        Cast(game, Bear);
        Assert.Equal((0, 20), (Hand(game), Life(game)));
        game.Emit(new Untapped(Tokens(game)[0].Id));
        var shock = Put(game, Creature("Cub", 1, 1, "Bear", "{G}"), P0, Zone.Hand);
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == shock), P0);
        Settle(game);
        Assert.Equal((1, 19, 2), (Hand(game), Life(game), On(game, "Treasure")));
    }

    [Fact]
    public void Sierra_Nukas_Biggest_Fan_collects_caps_and_shares_Food()
    {
        var me = new Mind();
        var game = Open(me);
        var it = Buy(game, "Sierra, Nuka's Biggest Fan", "{3}{W}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("3/4", PT(game, it));
        var all = Lay(game, "Mine 2/2, Cub 1/1, their Foe 2/2");
        Fight(game, [it, all[0]]);
        Assert.Equal((1, "Colorless Artifact Food"), (Counters(game, it, "quest"), Made(game)));
        Turn(game, P1);
        Fight(game, [all[2]]);
        Assert.Equal(1, Counters(game, it, "quest"));
        Turn(game, P0);
        Fight(game, [all[0]]);
        Assert.Equal((2, 2), (Counters(game, it, "quest"), On(game, "Food")));
        me.Aim("Cub");
        Pay(game, Tokens(game)[0].Id, "{2}{T}");
        Assert.Equal(("3/3", "Cub|Mine|Sierra, Nuka's Biggest Fan", 21), (PT(game, all[1]), me.Seen[^1], Life(game)));
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, all[1]));
    }

    [Fact]
    public void Servant_of_the_Scale_hands_on_its_counters()
    {
        var me = new Mind("Mine");
        var game = Open(me);
        var it = Buy(game, "Servant of the Scale", "{G}");
        var all = Lay(game, "Mine 2/2, Cub 1/1, their Foe 2/2");
        Assert.Equal("1/1", PT(game, it));
        Count(game, it, "+1/+1", 2);
        Count(game, it, "charge", 1);
        Dies(game, it);
        Assert.Equal(("5/5", 3, "Cub|Mine"), (PT(game, all[0]), Counters(game, all[0]), me.Seen[0]));
    }

    [Fact]
    public void Curse_of_Vengeance_gathers_spite()
    {
        var game = Open(new Mind("P1"));
        var it = Buy(game, "Curse of Vengeance", "{B}");
        Cast(game, "Opt", P1);
        Cast(game, "Shock", P1);
        Cast(game, "Opt");
        Assert.Equal((P1, 2), (game.State.Object(it).AttachedToPlayer, Counters(game, it, "spite")));
    }

    [Theory]
    [InlineData("Tymna the Weaver", true, true, 21, 1)]
    [InlineData("Tymna the Weaver", true, false, 22, 0)]
    [InlineData("Tymna the Weaver", false, true, 20, 0)]
    public void Tymna_the_Weaver_draws_after_a_hit(string name, bool hits, bool pays, int life, int cards)
    {
        var game = Open(new Mind(yes: pays));
        var it = Buy(game, name, "{1}{W}{B}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Lifelink")));
        Begin(game, Step.Main1);
        if (hits)
            Fight(game, [it]);
        Combat(game, Step.Main2, []);
        Assert.Equal((life, cards), (Life(game), Hand(game)));
    }

    [Fact]
    public void Party_Dude_hands_out_Food_and_draws_for_broken_artifacts()
    {
        var game = Open();
        var it = Buy(game, "Party Dude", "{G}");
        Assert.Equal(("Colorless Artifact Food", "Colorless Artifact Food"), (Made(game), Made(game, P1)));
        var all = Lay(game, "2 their Rock is Artifact, Gem is Artifact, their Foe 2/2, their Third is Artifact");
        Dies(game, all[0]);
        Assert.Equal(0, Hand(game));
        Assert.False(Offered(game, it, "{4}{G}", "level 3"));
        Pay(game, it, "{1}{G}", "level 2");
        Dies(game, all[1]);
        Use(game, Tokens(game, P1)[0].Id, by: P1);
        Assert.Equal((2, 23), (Hand(game), Life(game, P1)));
        Dies(game, all[2]);
        Dies(game, all[3]);
        game.MoveToZone(all[4], Zone.Exile);
        Settle(game);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Party_Dude_cheers_an_attacker_by_the_cards_in_hand()
    {
        var me = new Mind("Mine");
        var game = Open(me);
        var it = Put(game, "Party Dude");
        Settle(game);
        Pay(game, it, "{1}{G}", "level 2");
        Pay(game, it, "{4}{G}", "level 3");
        var all = Lay(game, "Mine 2/2, Other 1/1, Home 1/1, 3 hand Shock, their Foe 2/2, their hand Shock");
        Attacks(game, all[0], all[1]);
        Assert.Equal(("Mine|Other", "5/5", "1/1", 1), (me.Seen[0], PT(game, all[0]), PT(game, all[1]), me.Seen.Count));
        Strike(game);
        Turn(game, P1);
        Attacks(game, all[6]);
        Assert.Equal(("2/2", "2/2", 1), (PT(game, all[0]), PT(game, all[6]), me.Seen.Count));
    }

    [Theory]
    [InlineData("Thassa's Oracle", 3, false)]
    [InlineData("Thassa's Oracle", 2, true)]
    public void Thassas_Oracle_wins_with_enough_devotion(string name, int library, bool wins)
    {
        var game = Open();
        Leave(game, library);
        Buy(game, name, "{U}{U}");
        Assert.Equal((wins, wins ? P0 : (PlayerId?)null), (game.State.Over, game.State.Winner));
    }

    [Fact]
    public void Thassas_Oracle_looks_as_deep_as_the_devotion()
    {
        var me = new Mind("Shock");
        var game = Open(me);
        Put(game, Thing("Shrine", "{1}{U}", "Enchantment"), P0);
        Put(game, Thing("Shrine", "{U}{U}", "Enchantment"), P1);
        var all = Lay(game, "top Divination, top Opt, top Shock, top Cancel");
        var it = Buy(game, "Thassa's Oracle", "{U}{U}");
        Assert.Equal(("1/3", "Cancel|Opt|Shock", all[2], all[0], "Cancel|Opt", false), (PT(game, it), me.Seen[0], game.P0().Library[0], game.P0().Library[1], LastOf(game, 2), game.State.Over));
    }

    [Fact]
    public void Thassas_Oracle_may_put_nothing_back_on_top()
    {
        var game = Open(new Mind("-"));
        var all = Lay(game, "top Divination, top Opt, top Shock");
        Buy(game, "Thassa's Oracle", "{U}{U}");
        Assert.Equal((all[0], "Opt|Shock"), (game.P0().Library[0], LastOf(game, 2)));
    }

    [Fact]
    public void Korvold_Gleeful_Glutton_feasts_by_the_types_in_your_graveyard()
    {
        var game = Open();
        var it = Buy(game, "Korvold, Gleeful Glutton", "{5}{B}{R}{G}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("4/4", true, true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Trample"), Has(game, it, "Haste")));
        Lay(game, "grave Shock, grave Ornithopter, grave Forest, grave Foe 2/2, grave Opt, their grave Rite is Enchantment");
        Fight(game, [it]);
        Assert.Equal((16, 3, 3), (Life(game, P1), Counters(game, it), Hand(game)));
    }

    [Fact]
    public void Korvold_Gleeful_Glutton_costs_less_for_what_you_sacrificed()
    {
        var game = Open(new Mind("Bot"));
        var all = Lay(game, "Viscera Seer, Bot is Artifact-Creature, their Viscera Seer");
        Use(game, all[0]);
        var it = Put(game, "Korvold, Gleeful Glutton", zone: Zone.Hand);
        Use(game, all[2], by: P1);
        Assert.Equal((Zone.Graveyard, true, false), (In(game, all[1]), Castable(game, it, "{3}{B}{R}{G}"), Castable(game, it, "{2}{B}{R}{G}")));
        Turn(game, P0);
        Assert.False(Castable(game, it, "{4}{B}{R}{G}"));
    }

    [Theory]
    [InlineData("Skanos Dragonheart", "Wyrm 5/5 Dragon, grave Old 3/3 Dragon", "9/9")]
    [InlineData("Skanos Dragonheart", "Wyrm 2/2 Dragon, grave Old 6/6 Dragon", "10/10")]
    [InlineData("Skanos Dragonheart", "Big 7/7, their Foe 8/8 Dragon, their grave Gone 9/9 Dragon", "4/4")]
    public void Skanos_Dragonheart_takes_after_the_greatest_Dragon(string name, string board, string size)
    {
        var game = Open();
        var it = Buy(game, name, "{4}{G}");
        game.Emit(new SummoningSicknessCleared(P0));
        Lay(game, board);
        Assert.Equal("4/4", PT(game, it));
        Attacks(game, it);
        Assert.Equal(size, PT(game, it));
        Strike(game);
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, it));
    }


    // Siblings of what was mended, not in the parcel.

    [Fact]
    public void Necropotence_and_Glint_Horn_Buccaneer_do_nothing_as_they_are_discarded()
    {
        var me = new Mind("P0;P0");
        var game = Open(me);
        var all = Lay(game, "hand Necropotence, hand Opt");
        Cast(game, "Mind Rot");
        Assert.Equal("Graveyard,Graveyard", Zones(game, all));
        Lay(game, "hand Glint-Horn Buccaneer, hand Monument to Endurance");
        Cast(game, "Mind Rot");
        Assert.Equal("20:20", Lives(game));
        Put(game, "Necropotence");
        all = Lay(game, "hand Shock, hand Necropotence");
        Cast(game, "Mind Rot");
        Assert.Equal("Exile,Exile", Zones(game, all));
    }

    [Fact]
    public void Spiritual_Focus_does_not_repay_what_opponents_discard_to_themselves()
    {
        var game = Open(new Mind(yes: true), new Mind("P1;P0"));
        Put(game, "Spiritual Focus");
        Turn(game, P1);
        Lay(game, "hand Opt, hand Shock, their hand Opt, their hand Shock");
        Cast(game, "Mind Rot", P1);
        Assert.Equal(("20:20", 2, 0), (Lives(game), Hand(game), Hand(game, P1)));
        Cast(game, "Mind Rot", P1);
        Assert.Equal(("24:20", 2), (Lives(game), Hand(game)));
    }

    [Fact]
    public void Bustle_turns_one_of_your_face_down_creatures_up()
    {
        var me = new Mind("Battering Craghorn");
        var game = Open(me);
        var (one, other) = (Buy(game, "Battering Craghorn", "{3}", "face down"), Buy(game, "Snapping Thragg", "{3}", "face down"));
        Buy(game, "Hustle // Bustle", "{4}{R}{G}", "back");
        Assert.Equal((false, true), (game.State.Object(one).FaceDown, game.State.Object(other).FaceDown));
    }
}
