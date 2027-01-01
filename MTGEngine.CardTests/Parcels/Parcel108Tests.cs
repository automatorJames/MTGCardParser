using System.Text.RegularExpressions;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 108: planeswalkers' loyalty abilities, seasons, spree, tiered, commands, confluences, charms and other choices among modes.</summary>
public sealed class Parcel108Tests : CardPlay
{
    /// <summary>
    /// Chooses the modes with <paramref name="modes"/>' words ("destroy|draw a card", or "entwine"), then for each choice of objects the names in the next part of
    /// <paramref name="aims"/> ("Foe|Mine;Rock"; "-" for none), and for the other options <paramref name="says"/>' ("Swamp;Island"); keeps what each was offered; the rest is <paramref name="rest"/>'s to say.
    /// </summary>
    sealed class Say(string modes, string aims, Do rest, string says = "") : IDecisionMaker
    {
        readonly List<string> _modes = [.. modes.Split('|', StringSplitOptions.RemoveEmptyEntries)];
        readonly Queue<string> _aims = new(aims.Split(';', StringSplitOptions.RemoveEmptyEntries));
        readonly Queue<string> _says = new(says.Split(';', StringSplitOptions.RemoveEmptyEntries));

        public Do Rest => rest;
        public List<string> Seen { get; } = [];
        public List<string> Offered { get; } = [];

        /// <summary>A card by its front face, a player as "P1", an ability on the stack as its source with "!".</summary>
        static string NameOf(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value
            : x.IsObject ? state.Object(x.Object.Value)?.Card.Name.Split(" // ")[0] : state.Object(state.Stack.First(s => s.Id == x.Ability).Source.Value).Card.Name.Split(" // ")[0] + "!";

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case YesNo { Prompt: "Choose another mode?" }:
                    return new DecisionResponse(Yes: _modes.Count > 0);
                case YesNo { Prompt: var asked } when asked.StartsWith("Pay entwine"):
                    return new DecisionResponse(Yes: modes == "entwine");
                case ChooseOne one when one.Prompt.StartsWith("Choose a mode"):
                    Offered.Add(string.Join(" / ", one.Options));
                    var wanted = _modes.FirstOrDefault(m => one.Options.Any(x => x.Contains(m, StringComparison.OrdinalIgnoreCase)));
                    Assert.True(wanted is not null, $"no mode \"{string.Join("|", _modes)}\" among {Offered[^1]}");
                    _modes.Remove(wanted);
                    return DecisionResponse.Choose(one.Options.FindIndex(x => x.Contains(wanted, StringComparison.OrdinalIgnoreCase)));
                case ChooseOne one when _says.Count > 0 && one.Options.FindIndex(x => x.Contains(_says.Peek(), StringComparison.OrdinalIgnoreCase)) is >= 0 and var said:
                    _says.Dequeue();
                    return DecisionResponse.Choose(said);
                case ChooseTargets targets:
                    Seen.Add(string.Join("|", targets.Candidates.Select(x => NameOf(state, x)).Order(StringComparer.Ordinal)));
                    if (_aims.Count == 0)
                        return rest.Decide(state, decision);
                    var names = _aims.Dequeue().Split('|');
                    if (names is ["-"])
                        return DecisionResponse.Of(Array.Empty<TargetRef>());
                    var picked = names.Select(n => targets.Candidates.Cast<TargetRef?>().FirstOrDefault(x => NameOf(state, x.Value) == n)).ToList();
                    Assert.True(picked.All(x => x is not null), $"{string.Join("|", names)} not all among {Seen[^1]} ({targets.Prompt})");
                    return DecisionResponse.Of(picked.Select(x => x.Value));
                default:
                    return rest.Decide(state, decision);
            }
        }
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Game, Say[]> _says = [];

    static Say Said(Game game, PlayerId? who = null) => _says.GetValue(game, _ => null)[(who ?? P0).Value];

    static Game Open(string modes = "", string aims = "", Do me = null, Do them = null, string says = "", string theirModes = "", string theirAims = "")
    {
        Say[] both = [new(modes, aims, me ?? new Do(), says), new(theirModes, theirAims, them ?? new Do())];
        var game = Start(both[0], both[1]);
        _says.Add(game, both);
        // A fight tells the attackers and blockers to the decision makers it finds here.
        _agents.AddOrUpdate(game, [both[0].Rest, both[1].Rest]);
        return game;
    }

    /// <summary>"Foe 3/3 Zombie white {3} +Flying" (a green 2/2 Bear unless said), "Rock is Artifact {2}", or a card of the corpus.</summary>
    static CardDefinition Card(string name)
    {
        if (Regex.Match(name, @"^(.*) \+([\w+]+)$") is { Success: true } keyed)
            return Card(keyed.Groups[1].Value) with { Keywords = [.. keyed.Groups[2].Value.Split('+')] };
        if (Regex.Match(name, @"^(\S+) is ([\w-]+)(?: (\{\S+))?$") is { Success: true } thing)
            return Thing(thing.Groups[1].Value, thing.Groups[3].Success ? thing.Groups[3].Value : "{2}", thing.Groups[2].Value.Split('-')) with { Loyalty = thing.Groups[2].Value == "Planeswalker" ? 9 : null };
        if (Regex.Match(name, @"^(\S+) (\d+)/(\d+)(?: ([A-Z][\w-]+))?(?: (white|blue|black|red|green|colorless))?(?: (\{\S+))?$") is not { Success: true } made)
            return Named(name);
        var cost = made.Groups[6].Success ? made.Groups[6].Value : made.Groups[5].Value switch { "white" => "{1}{W}", "blue" => "{1}{U}", "black" => "{1}{B}", "red" => "{1}{R}", "colorless" => "{2}", _ => "{1}{G}" };
        return Cards.Vanilla(made.Groups[1].Value, cost, int.Parse(made.Groups[2].Value), int.Parse(made.Groups[3].Value), made.Groups[4].Success ? made.Groups[4].Value.Split('-') : ["Bear"]);
    }

    /// <summary>
    /// Puts down what is listed, in this order: "2 tapped Forest, their Foe 2/2, grave Shock, their hand Forest, exiled Opt, top Shock, grown Runt 1/1" (with a +1/+1
    /// counter), "worn Short Sword" (on the one before), "their casts Shock" (left on the stack).
    /// </summary>
    static ObjectId[] Lay(Game game, string board)
    {
        List<ObjectId> all = [];
        ObjectId host = default;
        foreach (var item in board.Split(", ", StringSplitOptions.RemoveEmptyEntries))
        {
            var (who, zone, times, tapped, grown, worn, casts, top, rest) = (P0, Zone.Battlefield, 1, false, 0, false, false, false, item);
            while (true)
            {
                var word = rest.Split(' ')[0];
                if (int.TryParse(word, out var number)) times = number;
                else if (word == "their") who = P1;
                else if (word == "grave") zone = Zone.Graveyard;
                else if (word == "exiled") zone = Zone.Exile;
                else if (word == "hand") zone = Zone.Hand;
                else if (word == "top") top = true;
                else if (word == "tapped") tapped = true;
                else if (word == "grown") grown++;
                else if (word == "worn") worn = true;
                else if (word == "casts") casts = true;
                else break;
                rest = rest[(word.Length + 1)..];
            }
            for (var i = 0; i < times; i++)
            {
                if (casts) { all.Add(Cast(game, Card(rest), who, settle: false)); continue; }
                if (top) { all.Add(Top(game, Card(rest), who)); continue; }
                var it = Put(game, Card(rest), who, zone);
                if (tapped) game.Emit(new Tapped(it));
                if (grown > 0) game.Emit(new CountersChanged(it, "+1/+1", grown));
                if (worn) game.Emit(new Attached(it, host));
                else host = it;
                all.Add(it);
            }
        }
        if (game.State.Stack.Count == 0) Settle(game);
        return [.. all];
    }

    static ObjectId Id(Game game, string name) => game.State.All.Where(x => x.Card.Name.Split(" // ")[0] == name || x.OriginalCard?.Name == name).OrderBy(x => x.Zone == Zone.Library).Select(x => (ObjectId?)x.Id).FirstOrDefault() ?? throw new InvalidOperationException($"no {name}");

    /// <summary>
    /// What <paramref name="item"/> says, as it is: "Foe grave", "Foe 3/3", "Foe x2" (+1/+1 counters), "Foe d1" (damage), "Jace L3" (loyalty), "Foe +Flying", "Foe tapped", "Foe theirs",
    /// "life 23", "their hand 2", "aimed Foe|Rock" (what the first choice of objects offered).
    /// </summary>
    static string AsItIs(Game game, string item)
    {
        if (item.StartsWith("aimed"))
            return $"aimed {Said(game).Seen.FirstOrDefault()}".TrimEnd();
        var at = item.LastIndexOf(' ');
        var (name, what) = (item[..at], item[(at + 1)..]);
        var who = name.StartsWith("their ") ? P1 : P0;
        switch (name.Replace("their ", ""))
        {
            case "life": return $"{name} {Life(game, who)}";
            case "hand": return $"{name} {Hand(game, who)}";
            case "library": return $"{name} {Library(game, who)}";
            case "tokens": return $"{name} {Tokens(game, who).Count}";
            case "graveyard": return $"{name} {game.State.Player(who).Graveyard.Count}";
        }
        var id = Id(game, name);
        var it = game.State.Object(id);
        return name + " " + (what switch
        {
            _ when Regex.IsMatch(what, @"^-?\d+/-?\d+$") => PT(game, id),
            _ when Regex.IsMatch(what, @"^x\d+$") => $"x{Counters(game, id)}",
            _ when Regex.IsMatch(what, @"^d\d+$") => $"d{it.Damage}",
            _ when Regex.IsMatch(what, @"^L\d+$") => $"L{Counters(game, id, "loyalty")}",
            _ when what[0] is '+' or '-' => (Has(game, id, what[1..]) ? "+" : "-") + what[1..],
            "tapped" or "untapped" => it.Tapped ? "tapped" : "untapped",
            "phased" => it.PhasedOut ? "phased" : "here",
            "mine" or "theirs" => it.Controller == P0 ? "mine" : "theirs",
            "top" or "bottom" => game.State.Player(it.Owner).Library is var cards && it.Zone != Zone.Library ? it.Zone.ToString() : cards[0] == id ? "top" : cards[^1] == id ? "bottom" : "within",
            _ => it.Zone switch { Zone.Graveyard => "grave", Zone.Battlefield => "field", var zone => zone.ToString().ToLowerInvariant() },
        });
    }

    static void Shows(Game game, string after)
    {
        var said = after.TrimEnd().Split(", ", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(string.Join(", ", said), string.Join(", ", said.Select(x => AsItIs(game, x))));
    }

    /// <summary>Casts a card from the hand for exactly this mana, all of which it takes.</summary>
    static ObjectId Buy(Game game, string name, string mana, bool settle = true, PlayerId? by = null)
    {
        var who = by ?? P0;
        var card = Put(game, name, who, Zone.Hand);
        Pool(game, mana, who);
        game.Emit(new PriorityGiven(who));
        var offered = game.LegalActions(who).OfType<CastSpell>().FirstOrDefault(x => x.Card == card && x.Alternative == -1);
        Assert.True(offered is not null, "not castable");
        game.Take(offered, who);
        Assert.NotEqual(Zone.Hand, In(game, card));
        Assert.Equal(0, game.State.Player(who).Pool.Total);
        if (settle)
            Settle(game);
        return card;
    }

    static Game Played(string card, string mana, string modes, string aims, string board, string after, Do me = null, Do them = null)
    {
        var game = Open(modes, aims, me, them);
        Lay(game, board);
        Buy(game, card, mana);
        Shows(game, after);
        return game;
    }

    static bool Castable(string card, string mana, string board)
    {
        var game = Open();
        Lay(game, board);
        return Castable(game, Put(game, card, P0, Zone.Hand), mana);
    }

    static string Token(Game game, PlayerId? of = null) => Looks(game, Assert.Single(Tokens(game, of)).Id);

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static int Loyalty(Game game, ObjectId walker) => Counters(game, walker, "loyalty");

    static void Set(Game game, ObjectId walker, int loyalty) => game.Emit(new CountersChanged(walker, "loyalty", loyalty - Loyalty(game, walker)));

    /// <summary>
    /// Activates a loyalty ability by its change, a new turn of its player's begun if one was used, and sees that its loyalty changes by that, and that one loyalty less isn't enough.
    /// </summary>
    static void Loyal(Game game, ObjectId walker, int change, int with = 0, bool settle = true)
    {
        if (with > 0) Set(game, walker, with);
        List<ActivateAbility> Offered() => Abilities(game, walker).Where(x => x.Text.StartsWith($"[{change:+#;-#;0}]")).ToList();
        if (Abilities(game, walker).Count == 0) Next(game, P0);
        var before = Loyalty(game, walker);
        if (change < 0)
        {
            Set(game, walker, -change - 1);
            Assert.Empty(Offered());
            Set(game, walker, before);
        }
        game.Take(Assert.Single(Offered()), P0);
        Assert.Equal(before + change, Loyalty(game, walker));
        if (settle)
            Settle(game);
    }

    /// <summary>The next turn, this player's, through its untap step.</summary>
    static void Untaps(Game game, PlayerId whose)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, whose));
        Combat(game, Step.Untap, []);
    }

    static GameObject Emblem(Game game) => Assert.Single(game.State.Emblems);

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    /// <summary>Whether this creature can block that one: a combat run by the engine as far as the blocks, and ended.</summary>
    static bool Stops(Game game, ObjectId blocker, ObjectId attacker)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [attacker], (blocker, attacker));
        Assert.True(game.State.Object(attacker).Attacking);
        var stops = game.State.Object(blocker).Blocking is not null;
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(attacker));
        Combat(game, Step.Main2, []);
        return stops;
    }

    /// <summary>Casts a card from wherever it is, or plays it as a land, for exactly this mana.</summary>
    static void From(Game game, ObjectId card, string mana = "", bool settle = true)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        var way = game.LegalActions(P0).FirstOrDefault(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
        Assert.True(way is not null, "not playable");
        game.Take(way, P0);
        Assert.Equal(0, game.P0().Pool.Total);
        if (settle)
            Settle(game);
    }

    static int Theirs(Game game) => game.State.Battlefield.Count(x => x.Controller == P1);

    // ---- Planeswalkers ----

    [Theory]
    [InlineData("Dead;Shock", "life 22, Dead exile, Shock exile, Mine grave")]
    [InlineData("Shock;-", "life 20, Dead grave, Shock exile, Mine grave")]
    public void Kaya_Orzhov_Usurper_exiles_up_to_two_cards_of_a_graveyard_and_gains_for_a_creature(string aims, string after)
    {
        var game = Open(aims: aims);
        Lay(game, "their grave Dead 1/1, their grave Shock, grave Mine 1/1");
        var kaya = Buy(game, "Kaya, Orzhov Usurper", "{1}{W}{B}");
        Assert.Equal(3, Loyalty(game, kaya));
        Loyal(game, kaya, 1);
        Assert.Equal(aims == "Dead;Shock" ? "Dead|Mine|Shock;Shock" : "Dead|Mine|Shock;Dead", string.Join(";", Said(game).Seen));
        Shows(game, after);
    }

    [Fact]
    public void Kaya_Orzhov_Usurper_exiles_a_nonland_permanent_of_mana_value_one_or_less()
    {
        var game = Open(aims: "Cheap");
        var kaya = Put(game, "Kaya, Orzhov Usurper");
        Lay(game, "their Cheap 1/1 Bear green {G}, their Dear 2/2, their Plains, Ring is Artifact {1}, Free is Enchantment {0}");
        Loyal(game, kaya, -1);
        Shows(game, "aimed Cheap|Free|Ring, Cheap exile");
    }

    [Theory]
    [InlineData("P1", 23, 17)]
    [InlineData("P0", 20, 20)]
    public void Kaya_Orzhov_Usurper_deals_damage_for_the_cards_a_player_owns_in_exile(string aims, int life, int theirs)
    {
        var game = Open(aims: aims);
        var kaya = Put(game, "Kaya, Orzhov Usurper");
        Lay(game, "3 their exiled Shock, 2 exiled Shock, their grave Shock");
        Loyal(game, kaya, -5, with: 5);
        Assert.Equal((life, theirs, Zone.Graveyard), (Life(game), Life(game, P1), In(game, kaya)));
        // Two damage to myself and two life gained: the log shows both.
        Assert.Equal(aims == "P1" ? 3 : 2, game.Log.OfType<DamageDealt>().Single().Amount);
    }

    [Fact]
    public void Nicol_Bolas_Planeswalker_destroys_a_noncreature_permanent_and_takes_a_creature()
    {
        var game = Open(aims: "Plains;Foe");
        Lay(game, "their Foe 2/2, their Plains, their Rock is Artifact, Mine 2/2");
        var bolas = Buy(game, "Nicol Bolas, Planeswalker", "{4}{U}{B}{B}{R}");
        Assert.Equal(5, Loyalty(game, bolas));
        Loyal(game, bolas, 3);
        Shows(game, "Plains grave, Rock field");
        Assert.Equal("Nicol Bolas, Planeswalker|Plains|Rock", Said(game).Seen[0]);
        Loyal(game, bolas, -2);
        Next(game, P1);
        Shows(game, "Foe mine, Foe field");
    }

    [Theory]
    [InlineData("P1", "their life 13, their hand 1, Gem hand, Dear field, Walker L9, hand 8, life 20", 2, 11)]
    [InlineData("Walker", "their life 20, their hand 1, Gem hand, Dear field, Walker L2, hand 8, life 20", 2, 11)]
    [InlineData("Own", "life 20, hand 1, Pearl hand, Mine field, Own L2, their hand 8, their life 20", 9, 4)]
    public void Nicol_Bolas_Planeswalker_hits_a_player_or_planeswalker_whose_controller_discards_and_sacrifices_seven(string aims, string after, int theirs, int mine)
    {
        var game = Open(aims: aims, me: new Do("Junk|Plains"), them: new Do("Junk|Plains"));
        var bolas = Put(game, "Nicol Bolas, Planeswalker");
        Lay(game, "7 their Plains, their Dear 5/5, their Walker is Planeswalker, 7 Plains, Mine 5/5, Own is Planeswalker, Stone is Artifact");
        Lay(game, "7 their hand Junk is Sorcery {1}, their hand Gem is Sorcery {1}, 7 hand Junk is Sorcery {1}, hand Pearl is Sorcery {1}");
        Loyal(game, bolas, -9, with: 10);
        Shows(game, after);
        Assert.Equal((theirs, mine), (Theirs(game), game.State.Battlefield.Count(x => x.Controller == P0)));
    }

    [Fact]
    public void Arlinn_Kord_makes_a_wolf_and_turns_over_and_back()
    {
        var game = Open(aims: "Mine;P1");
        var mine = Lay(game, "Mine 2/2, their Foe 2/2")[0];
        var arlinn = Buy(game, "Arlinn Kord // Arlinn, Embraced by the Moon", "{2}{R}{G}");
        Assert.Equal(3, Loyalty(game, arlinn));
        Loyal(game, arlinn, 1);
        Shows(game, "Mine 4/4, Mine +Vigilance, Mine +Haste, Foe 2/2");
        Next(game, P0);
        Shows(game, "Mine 2/2, Mine -Vigilance");
        Loyal(game, arlinn, 0);
        Assert.Equal(("2/2 Green Creature Wolf", 4, "Arlinn, Embraced by the Moon"), (Token(game), Loyalty(game, arlinn), game.State.Object(arlinn).Card.Name));
        // It is the same permanent: no second loyalty ability this turn.
        Assert.Empty(Abilities(game, arlinn));
        Loyal(game, arlinn, -1);
        Assert.Equal((17, 3, "Arlinn Kord // Arlinn, Embraced by the Moon"), (Life(game, P1), Loyalty(game, arlinn), game.State.Object(arlinn).Card.Name));
        Loyal(game, arlinn, 0);
        Loyal(game, arlinn, 1);
        Shows(game, "Mine 3/3, Mine +Trample, Foe 2/2, Foe -Trample");
    }

    [Fact]
    public void Arlinn_Embraced_by_the_Moon_leaves_an_emblem_whose_creatures_shoot()
    {
        var game = Open(aims: "P1");
        var arlinn = Put(game, "Arlinn Kord // Arlinn, Embraced by the Moon");
        Loyal(game, arlinn, 0);
        foreach (var wolf in Tokens(game)) Dies(game, wolf.Id);
        Loyal(game, arlinn, -6, with: 6);
        Assert.Equal((Zone.Graveyard, P0), (In(game, arlinn), Emblem(game).Controller));
        var (big, foe) = (Put(game, Creature("Big", 5, 5), P0), Put(game, Creature("Foe"), P1));
        Assert.Equal((true, false), (Has(game, big, "Haste"), Has(game, foe, "Haste")));
        Use(game, big);
        Assert.Equal((15, true), (Life(game, P1), Tapped(game, big)));
        Assert.Empty(Abilities(game, foe, P1));
    }

    [Theory]
    [InlineData(true, 1, "Junk grave, hand 1")]
    [InlineData(false, 1, "Junk hand, hand 1")]
    [InlineData(true, 0, "hand 0")]
    public void Nahiri_the_Harbinger_may_discard_to_draw(bool yes, int cards, string after)
    {
        var game = Open(me: new Do(yes: yes));
        var nahiri = Buy(game, "Nahiri, the Harbinger", "{2}{R}{W}");
        if (cards > 0) Lay(game, "hand Junk is Sorcery");
        Loyal(game, nahiri, 2);
        Assert.Equal(6, Loyalty(game, nahiri));
        Shows(game, after);
    }

    [Fact]
    public void Nahiri_the_Harbinger_exiles_an_enchantment_or_something_tapped()
    {
        var game = Open(aims: "Down");
        var nahiri = Put(game, "Nahiri, the Harbinger");
        Lay(game, "their Shrine is Enchantment, their tapped Down 2/2, their Up 2/2, their tapped Cog is Artifact, their Rock is Artifact, their tapped Plains");
        Loyal(game, nahiri, -2);
        Shows(game, "aimed Cog|Down|Shrine, Down exile");
    }

    [Theory]
    [InlineData("Big", false, Zone.Hand)]
    [InlineData("Cog", false, Zone.Hand)]
    [InlineData("Big", true, Zone.Graveyard)]
    public void Nahiri_the_Harbinger_lends_an_artifact_or_creature_of_the_library_until_the_end_step(string aims, bool dies, Zone after)
    {
        var game = Open(aims: aims);
        var nahiri = Put(game, "Nahiri, the Harbinger");
        Lay(game, "top Big 5/5, top Cog is Artifact, top Shrine is Enchantment");
        Loyal(game, nahiri, -8, with: 8);
        var it = Id(game, aims);
        Assert.Equal(("Big|Cog", Zone.Battlefield, true, P0), (Said(game).Seen[0], In(game, it), Has(game, it, "Haste"), game.State.Object(it).Controller));
        if (dies) Dies(game, it);
        Begin(game, Step.End);
        Assert.Equal(after, In(game, it));
    }

    [Fact]
    public void Venser_Visionary_Traveler_strengthens_creatures_not_cast_from_hand()
    {
        var game = Open();
        var venser = Buy(game, "Venser, Visionary Traveler", "{3}{W}{U}");
        Assert.Equal(4, Loyalty(game, venser));
        Lay(game, "grave Risen 1/1, their grave Theirs 1/1");
        game.MoveToZone(Id(game, "Risen"), Zone.Battlefield, P0);
        game.MoveToZone(Id(game, "Theirs"), Zone.Battlefield, P1);
        Cast(game, Creature("Cast", 1, 1));
        Cast(game, "Raise the Alarm");
        Shows(game, "Risen x2, Theirs x0, Cast x0, tokens 2");
        Assert.Equal("1/1", PT(game, Tokens(game)[0].Id));
    }

    [Fact]
    public void Venser_Visionary_Traveler_lends_another_permanent_to_exile_until_the_end_step()
    {
        var game = Open(aims: "Mine");
        var venser = Put(game, "Venser, Visionary Traveler");
        Lay(game, "Mine 2/2, Rock is Artifact, their Foe 2/2");
        Loyal(game, venser, 1);
        Shows(game, "aimed Mine|Rock, Mine exile");
        Begin(game, Step.End);
        Shows(game, "Mine field, Mine x2, Mine mine");
    }

    [Fact]
    public void Venser_Visionary_Traveler_gives_a_borrowed_permanent_back_to_its_owner()
    {
        var game = Open(aims: "Lent");
        var venser = Put(game, "Venser, Visionary Traveler");
        var lent = Lay(game, "their Lent 2/2")[0];
        game.Emit(new ControlChanged(lent, P0));
        Loyal(game, venser, 1);
        Begin(game, Step.End);
        Shows(game, "Lent field, Lent theirs, Lent x0");
    }

    [Theory]
    [InlineData("Foe", "Foe hand, Rock field, their hand 1")]
    [InlineData("-", "Foe field, Rock field, their hand 0")]
    public void Venser_Visionary_Traveler_returns_up_to_one_nonland_permanent_of_the_opponent(string aims, string after)
    {
        var game = Open(aims: aims);
        var venser = Put(game, "Venser, Visionary Traveler");
        Lay(game, "their Foe 2/2, their Rock is Artifact, their Plains, Mine 2/2");
        Loyal(game, venser, -2);
        Shows(game, "aimed Foe|Rock, " + after);
    }

    [Fact]
    public void Venser_the_Sojourner_returns_a_permanent_i_own_under_my_control()
    {
        var game = Open(aims: "Lent");
        var venser = Buy(game, "Venser, the Sojourner", "{3}{W}{U}");
        Assert.Equal(3, Loyalty(game, venser));
        var (lent, _, theirs) = (Lay(game, "Lent 2/2")[0], Lay(game, "Rock is Artifact"), Lay(game, "their Foe 2/2")[0]);
        game.Emit(new ControlChanged(lent, P1));
        game.Emit(new ControlChanged(theirs, P0));
        Loyal(game, venser, 2);
        Assert.Equal("Lent|Rock|Venser, the Sojourner", Said(game).Seen[0]);
        Shows(game, "Lent exile");
        Begin(game, Step.End);
        Shows(game, "Lent field, Lent mine");
    }

    [Fact]
    public void Venser_the_Sojourner_makes_creatures_unblockable_for_the_turn()
    {
        var game = Open();
        var venser = Put(game, "Venser, the Sojourner");
        var (mine, foe) = (Lay(game, "Mine 2/2")[0], Lay(game, "their Foe 2/2")[0]);
        Loyal(game, venser, -1);
        Assert.False(Stops(game, foe, mine));
        Next(game, P0);
        Assert.True(Stops(game, foe, mine));
    }

    [Fact]
    public void Venser_the_Sojourner_leaves_an_emblem_that_exiles_a_permanent_for_each_spell()
    {
        var game = Open(aims: "Rock;Foe");
        var venser = Put(game, "Venser, the Sojourner");
        Lay(game, "their Rock is Artifact, their Foe 2/2");
        Loyal(game, venser, -8, with: 8);
        Cast(game, Card("Trick is Instant"), P1);
        Shows(game, "Rock field, Foe field");
        var trick = Cast(game, Card("Trick is Instant"), settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        // The emblem's ability resolves before the spell.
        Assert.Equal((Zone.Exile, Zone.Stack), (In(game, Id(game, "Rock")), In(game, trick)));
        Settle(game);
        Cast(game, Creature("Ox"));
        Shows(game, "Foe exile, Ox field");
    }

    [Theory]
    [InlineData("Foe", "target creature", true)]
    [InlineData("Foe", "kaya", false)]
    [InlineData("-", "kaya", false)]
    public void Kaya_Ghost_Assassin_exiles_a_creature_or_herself_until_my_upkeep(string aims, string says, bool foe)
    {
        var game = Open(aims: aims, says: says);
        Lay(game, "their Foe 2/2");
        var kaya = Buy(game, "Kaya, Ghost Assassin", "{2}{W}{B}");
        Assert.Equal(5, Loyalty(game, kaya));
        Set(game, kaya, 2);
        Loyal(game, kaya, 0);
        Assert.Equal((18, foe ? Zone.Exile : Zone.Battlefield, foe ? Zone.Battlefield : Zone.Exile), (Life(game), In(game, Id(game, "Foe")), In(game, kaya)));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Exile, In(game, foe ? Id(game, "Foe") : kaya));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, Zone.Battlefield, foe ? 2 : 5), (In(game, Id(game, "Foe")), In(game, kaya), Loyalty(game, kaya)));
        Shows(game, "Foe theirs");
    }

    [Fact]
    public void Kaya_Ghost_Assassin_drains_and_trades_a_discard_for_a_card()
    {
        var game = Open(theirAims: "Junk");
        var kaya = Put(game, "Kaya, Ghost Assassin");
        Lay(game, "their hand Gem is Sorcery, their hand Junk is Sorcery, hand Mine is Sorcery");
        Loyal(game, kaya, -1);
        Shows(game, "life 22, their life 18");
        Loyal(game, kaya, -2);
        Shows(game, "Junk grave, Gem hand, their hand 1, hand 2, Mine hand");
    }

    [Theory]
    [InlineData("Shock", 16)]
    [InlineData("Opt", 20)]
    public void Chandra_Ablaze_deals_four_for_a_red_card_discarded(string card, int life)
    {
        var game = Open(me: new Do("P1"));
        var chandra = Buy(game, "Chandra Ablaze", "{4}{R}{R}");
        Assert.Equal(5, Loyalty(game, chandra));
        Lay(game, "hand " + card);
        Loyal(game, chandra, 1);
        Assert.Equal((life, 0, 1), (Life(game, P1), Hand(game), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Chandra_Ablaze_has_each_player_discard_the_hand_and_draw_three()
    {
        var game = Open();
        var chandra = Put(game, "Chandra Ablaze");
        Lay(game, "hand Junk is Sorcery, 5 their hand Shock");
        Loyal(game, chandra, -2);
        Shows(game, "hand 3, their hand 3, Junk grave, graveyard 1, their graveyard 5, library 37, their library 37");
    }

    [Fact]
    public void Chandra_Ablaze_casts_the_red_instants_and_sorceries_of_my_graveyard()
    {
        var game = Open(me: new Do("P1|Shock|Lava Spike"));
        var chandra = Put(game, "Chandra Ablaze");
        Lay(game, "grave Shock, grave Lava Spike, grave Opt, grave Goblin Guide, their grave Lightning Bolt");
        Loyal(game, chandra, -7, with: 7);
        // Two and three: not the blue instant, the red creature, or their card.
        Shows(game, "their life 15, life 20, Opt grave, Goblin Guide grave, Lightning Bolt grave");
        Assert.Equal(2, game.Log.OfType<SpellCast>().Count());
    }

    [Fact]
    public void Ajani_Unrelenting_makes_a_cadet_first_and_then_lifts_it()
    {
        var game = Open();
        Lay(game, "Mine 2/2, their Foe 2/2");
        var ajani = Buy(game, "Ajani Unrelenting", "{4}{R}{R}");
        Assert.Equal(5, Loyalty(game, ajani));
        Loyal(game, ajani, 1);
        var cadet = Assert.Single(Tokens(game));
        Assert.Equal(("Cadet", "3/2 Colorless Creature Soldier Wizard", true), (cadet.Card.Name, Looks(game, cadet.Id), Has(game, cadet.Id, "Haste")));
        Shows(game, "Mine 3/2, Mine +Haste, Foe 2/2, Foe -Haste");
        Next(game, P1);
        Assert.Equal("2/2", PT(game, cadet.Id));
    }

    [Fact]
    public void Ajani_Unrelenting_discards_the_hand_and_draws_for_each_creature()
    {
        var game = Open();
        var ajani = Put(game, "Ajani Unrelenting");
        Lay(game, "2 Mine 2/2, their Foe 2/2, hand Junk is Sorcery, their hand Gem is Sorcery");
        Loyal(game, ajani, -2);
        // The cadet is there by then: three creatures.
        Shows(game, "Junk grave, hand 3, their hand 1, graveyard 1");
    }

    [Fact]
    public void Ajani_Unrelenting_spares_only_my_tokens()
    {
        var game = Open();
        var ajani = Put(game, "Ajani Unrelenting");
        Lay(game, "Mine 5/5, their Foe 5/5");
        Cast(game, "Raise the Alarm", P1);
        Cast(game, "Raise the Alarm");
        Loyal(game, ajani, -3);
        Shows(game, "Mine d4, Foe d4, tokens 3, their tokens 0, life 20, their life 20");
    }

    [Fact]
    public void Arzakon_hits_any_other_target_and_makes_a_Black_Lotus()
    {
        var game = Open(aims: "Foe");
        Lay(game, "their Foe 4/4, Walker is Planeswalker, their Plains");
        var arzakon = Buy(game, "Arzakon", "{W}{U}{B}{R}{G}");
        Assert.Equal(4, Loyalty(game, arzakon));
        Loyal(game, arzakon, 2);
        Shows(game, "aimed Foe|P0|P1|Walker, Foe d3");
        Loyal(game, arzakon, -3);
        var lotus = Assert.Single(Tokens(game));
        Assert.Equal(("Black Lotus", "Colorless Artifact"), (lotus.Card.Name, Looks(game, lotus.Id)));
        Pool(game, "");
        game.Take(Abilities(game, lotus.Id).Single(), P0);
        Settle(game);
        Assert.Equal((3, 0), (game.P0().Pool.Total, Tokens(game).Count));
    }

    [Fact]
    public void Arzakon_shuffles_hands_and_graveyards_away_for_seven_new_cards()
    {
        var game = Open();
        var arzakon = Put(game, "Arzakon");
        Lay(game, "2 hand Junk is Sorcery, 3 grave Shock, 5 their hand Junk is Sorcery, their grave Shock, exiled Opt, Mine 2/2");
        Loyal(game, arzakon, -7, with: 8);
        Shows(game, "hand 7, graveyard 0, library 38, their hand 7, their graveyard 0, their library 39, Opt exile, Mine field");
    }

    [Theory]
    [InlineData("Shock", "Shock exile, hand 1")]
    [InlineData("-", "Shock grave, hand 1")]
    public void Tasha_the_Witch_Queen_draws_and_marks_a_spell_card_of_the_opponents_graveyard(string aims, string after)
    {
        var game = Open(aims: aims);
        Lay(game, "their grave Shock, their grave Dead 1/1, grave Opt");
        var tasha = Buy(game, "Tasha, the Witch Queen", "{3}{U}{B}");
        Assert.Equal(4, Loyalty(game, tasha));
        Loyal(game, tasha, 1);
        Shows(game, "aimed Shock, " + after);
        Assert.Equal(aims == "Shock" ? 1 : 0, Counters(game, Id(game, "Shock"), "page"));
    }

    [Fact]
    public void Tasha_the_Witch_Queen_casts_a_marked_spell_and_makes_a_demon_for_what_i_dont_own()
    {
        var game = Open(me: new Do("Shock|P1"));
        var tasha = Put(game, "Tasha, the Witch Queen");
        Lay(game, "their exiled Shock, their exiled Lava Spike");
        Count(game, Id(game, "Shock"), "page", 1);
        Cast(game, Card("Trick is Instant"));
        Assert.Empty(Tokens(game));
        Loyal(game, tasha, -3);
        Assert.Equal((18, "3/3 Black Creature Demon", Zone.Exile), (Life(game, P1), Token(game), In(game, Id(game, "Lava Spike"))));
    }

    [Fact]
    public void Lukka_Coppercoat_Outcast_exiles_three_and_lets_creatures_be_cast_beside_a_Lukka()
    {
        var game = Open();
        Lay(game, "top Deep 3/3, top Elk 3/3, top Shock, top Rock is Artifact");
        var lukka = Buy(game, "Lukka, Coppercoat Outcast", "{3}{R}{R}");
        Assert.Equal(5, Loyalty(game, lukka));
        Loyal(game, lukka, 1);
        Shows(game, "Elk exile, Shock exile, Rock exile, Deep library");
        Assert.Equal((true, false, false), (CanCast(game, Id(game, "Elk")), CanCast(game, Id(game, "Shock")), CanCast(game, Id(game, "Rock"))));
        Dies(game, lukka);
        Next(game, P0);
        Assert.False(CanCast(game, Id(game, "Elk")));
        Put(game, "Lukka, Coppercoat Outcast");
        From(game, Id(game, "Elk"), "{1}{G}");
        Shows(game, "Elk field");
    }

    [Fact]
    public void Lukka_Coppercoat_Outcast_trades_a_creature_for_one_of_greater_mana_value()
    {
        var game = Open(aims: "Small");
        var lukka = Put(game, "Lukka, Coppercoat Outcast");
        Lay(game, "Small 2/2, Other 1/1, their Foe 2/2, top Huge 7/7 Bear green {5}{G}{G}, top Two 2/2, top Shock");
        Loyal(game, lukka, -2);
        Shows(game, "aimed Other|Small, Small exile, Huge field, Two library, Shock library, library 42");
        Assert.Equal(["Shock", "Two"], game.P0().Library.TakeLast(2).Select(x => game.State.Object(x).Card.Name).Order());
    }

    [Fact]
    public void Lukka_Coppercoat_Outcast_has_each_creature_deal_its_power()
    {
        var game = Open();
        var lukka = Put(game, "Lukka, Coppercoat Outcast");
        Lay(game, "Three 3/3, Two 2/2 +Lifelink, tapped One 1/1, their Foe 4/4");
        Loyal(game, lukka, -7, with: 7);
        Shows(game, "their life 14, life 22");
        Assert.Equal([1, 2, 3], game.Log.OfType<DamageDealt>().Select(x => x.Amount).Order());
    }

    [Theory]
    [InlineData("P1;Foe", "Foe|Other", "their life 19, Foe d1, Walker L9")]
    [InlineData("Walker;Foe", "Foe|Other", "their life 20, Foe d1, Walker L8")]
    [InlineData("P0;Mine", "Mine", "life 19, Mine d1, Foe d0")]
    public void Chandra_Pyromaster_hits_a_player_or_planeswalker_and_a_creature_beside_them(string aims, string among, string after)
    {
        var game = Open(aims: aims);
        var (mine, foe, other) = (Lay(game, "Mine 3/3")[0], Lay(game, "their Foe 2/2, their Walker is Planeswalker")[0], Lay(game, "their Other 2/2")[0]);
        var chandra = Buy(game, "Chandra, Pyromaster", "{2}{R}{R}");
        Assert.Equal(4, Loyalty(game, chandra));
        Loyal(game, chandra, 1);
        Assert.Equal(among, Said(game).Seen[1]);
        Shows(game, after);
        Assert.Equal((aims == "P0;Mine", true), (Stops(game, foe, mine), Stops(game, other, mine)));
        Next(game, P0);
        Assert.True(Stops(game, foe, mine));
    }

    [Fact]
    public void Chandra_Pyromaster_exiles_a_card_to_play_this_turn()
    {
        var game = Open();
        var chandra = Put(game, "Chandra, Pyromaster");
        Lay(game, "top Elk 3/3, top Island");
        Loyal(game, chandra, 0);
        From(game, Id(game, "Island"));
        Shows(game, "Island field");
        Loyal(game, chandra, 0);
        Shows(game, "Elk exile");
        Assert.True(CanCast(game, Id(game, "Elk")));
        Next(game, P0);
        Assert.False(CanCast(game, Id(game, "Elk")));
    }

    [Theory]
    [InlineData(true, 14)]
    [InlineData(false, 20)]
    public void Chandra_Pyromaster_casts_three_copies_of_a_spell_among_ten(bool yes, int life)
    {
        var game = Open(me: new Do("Shock|P1", yes: yes));
        var chandra = Put(game, "Chandra, Pyromaster");
        Lay(game, "exiled Lava Spike, top Opt, top Shock");
        Loyal(game, chandra, -7, with: 7);
        Assert.Equal("Opt|Shock", Said(game).Seen[0]);
        Shows(game, $"their life {life}, Shock exile, Opt exile, library 32");
    }

    [Fact]
    public void Chandra_Fire_Artisan_answers_lost_loyalty_with_as_much_damage()
    {
        var game = Open(aims: "Walker;P1");
        var chandra = Buy(game, "Chandra, Fire Artisan", "{2}{R}{R}");
        Assert.Equal(4, Loyalty(game, chandra));
        var foe = Lay(game, "their Foe 2/2, their Walker is Planeswalker")[0];
        Hit(game, foe, chandra, 3);
        Assert.Equal("Chandra, Fire Artisan|P1|Walker", Said(game).Seen[0]);
        Shows(game, "Walker L6, Foe d0");
        Dies(game, chandra);
        Shows(game, "their life 20");
    }

    [Fact]
    public void Chandra_Fire_Artisan_exiles_a_card_to_play_this_turn()
    {
        var game = Open();
        var chandra = Put(game, "Chandra, Fire Artisan");
        Lay(game, "top Elk 3/3, top Ox 2/2");
        Loyal(game, chandra, 1);
        From(game, Id(game, "Ox"), "{1}{G}");
        Shows(game, "Ox field, their life 20");
        Loyal(game, chandra, 1);
        Assert.True(CanCast(game, Id(game, "Elk")));
        Next(game, P0);
        Shows(game, "Elk exile");
        Assert.False(CanCast(game, Id(game, "Elk")));
    }

    [Fact]
    public void Chandra_Fire_Artisan_exiles_seven_to_play_and_deals_seven_as_she_leaves()
    {
        var game = Open(aims: "P1");
        var chandra = Put(game, "Chandra, Fire Artisan");
        Lay(game, "top Deep 3/3, top Ox 2/2, top Elk 3/3, top Island, top 4 Junk is Sorcery");
        Set(game, chandra, 7);
        game.Take(Abilities(game, chandra).Single(x => x.Text.StartsWith("[-7]")), P0);
        Settle(game);
        Shows(game, "their life 13, Ox exile, Deep library, library 41");
        From(game, Id(game, "Island"));
        From(game, Id(game, "Ox"), "{1}{G}");
        Shows(game, "Island field, Ox field");
        Next(game, P0);
        Assert.False(CanCast(game, Id(game, "Elk")));
    }

    [Theory]
    [InlineData("P1", true, "Gem bottom, Mine top")]
    [InlineData("P1", false, "Gem top, Mine top")]
    [InlineData("P0", true, "Gem top, Mine bottom")]
    public void Jace_the_Mind_Sculptor_looks_at_a_top_card_and_may_put_it_on_the_bottom(string aims, bool yes, string after)
    {
        var game = Open(aims: aims, me: new Do(yes: yes));
        Lay(game, "their top Gem is Sorcery, top Mine is Sorcery");
        var jace = Buy(game, "Jace, the Mind Sculptor", "{2}{U}{U}");
        Assert.Equal(3, Loyalty(game, jace));
        Loyal(game, jace, 2);
        Shows(game, after);
    }

    [Fact]
    public void Jace_the_Mind_Sculptor_draws_three_and_puts_two_of_the_hand_back()
    {
        var game = Open(aims: "Red|Blue");
        var jace = Put(game, "Jace, the Mind Sculptor");
        Lay(game, "hand Red is Sorcery, hand Green is Sorcery, top Blue is Sorcery");
        Loyal(game, jace, 0);
        Shows(game, "hand 3, Green hand, library 40");
        Assert.Equal(["Blue", "Red"], game.P0().Library.Take(2).Select(x => game.State.Object(x).Card.Name).Order());
    }

    [Fact]
    public void Jace_the_Mind_Sculptor_bounces_a_creature_and_exiles_a_library()
    {
        var game = Open(aims: "Foe;P1");
        var jace = Put(game, "Jace, the Mind Sculptor");
        Lay(game, "their Foe 2/2, their Rock is Artifact, Mine 2/2, their hand Gem is Sorcery");
        Loyal(game, jace, -1);
        Shows(game, "aimed Foe|Mine, Foe hand, their hand 2");
        Loyal(game, jace, -12, with: 12);
        Shows(game, "their library 2, their hand 0, Gem library, Foe library, library 40");
        Assert.Equal(40, game.State.All.Count(x => x.Zone == Zone.Exile && x.Owner == P1));
    }

    [Fact]
    public void The_Wandering_Emperor_exiles_a_tapped_creature_as_she_flashes_in()
    {
        var game = Open(aims: "Foe");
        Lay(game, "their tapped Foe 5/5, their Up 2/2, tapped Mine 2/2");
        Next(game, P1);
        var emperor = Buy(game, "The Wandering Emperor", "{2}{W}{W}");
        Assert.Equal(3, Loyalty(game, emperor));
        Assert.Equal(3, Abilities(game, emperor).Count);
        game.Take(Abilities(game, emperor).Single(x => x.Text.StartsWith("[-2]")), P0);
        Settle(game);
        Shows(game, "aimed Foe|Mine, Foe exile, life 22, their life 20");
        Assert.Equal(1, Loyalty(game, emperor));
        Assert.Empty(Abilities(game, emperor));
        Next(game, P0);
        Assert.NotEmpty(Abilities(game, emperor));
        Next(game, P1);
        Assert.Empty(Abilities(game, emperor));
    }

    [Fact]
    public void The_Wandering_Emperor_lifts_a_creature_and_makes_a_samurai()
    {
        var game = Open(aims: "Mine");
        var emperor = Put(game, "The Wandering Emperor");
        Lay(game, "Mine 2/2");
        Loyal(game, emperor, 1);
        Shows(game, "Mine 3/3, Mine x1, Mine +FirstStrike");
        Loyal(game, emperor, -1);
        Shows(game, "Mine 3/3, Mine -FirstStrike");
        Assert.Equal(("2/2 White Creature Samurai", true), (Token(game), Has(game, Tokens(game)[0].Id, "Vigilance")));
    }

    [Theory]
    [InlineData("P1", "Mine grave, Dead exile, library 40, graveyard 1, their graveyard 0, their library 36")]
    [InlineData("P0", "Mine grave, Dead exile, library 36, graveyard 5, their graveyard 0, their library 40")]
    public void Ashiok_Dream_Render_mills_four_and_exiles_the_opponents_graveyard(string aims, string after)
    {
        var game = Open(aims: aims);
        var ashiok = Buy(game, "Ashiok, Dream Render", "{1}{U}{B}");
        Assert.Equal(5, Loyalty(game, ashiok));
        Lay(game, "grave Mine 1/1, their grave Dead 1/1");
        Loyal(game, ashiok, -1);
        Shows(game, after);
        Assert.Equal(aims == "P1" ? 5 : 1, game.State.All.Count(x => x.Zone == Zone.Exile));
    }

    [Fact]
    public void Ashiok_Dream_Render_keeps_opponents_from_searching_by_their_own_spells()
    {
        var game = Open(them: new Do("Mine"));
        Put(game, "Ashiok, Dream Render");
        Lay(game, "Mine 2/2");
        Cast(game, "Path to Exile", P1);
        Shows(game, "Mine exile, library 39");
        Assert.Equal(1, On(game, "Forest"));
        Cast(game, "Rampant Growth");
        Assert.Equal(2, On(game, "Forest"));
        Next(game, P1);
        Cast(game, "Rampant Growth", P1);
        Assert.Equal((0, 40), (On(game, "Plains", P1), Library(game, P1)));
    }

    [Fact]
    public void Mu_Yanling_makes_a_creature_unblockable_draws_and_takes_a_turn()
    {
        var game = Open(aims: "Mine");
        var (mine, other, foe) = (Lay(game, "Mine 2/2")[0], Lay(game, "Other 2/2")[0], Lay(game, "their Foe 2/2, their Rock is Artifact")[0]);
        var yanling = Buy(game, "Mu Yanling", "{4}{U}{U}");
        Assert.Equal(5, Loyalty(game, yanling));
        Loyal(game, yanling, 2);
        Assert.Equal((false, true), (Stops(game, foe, mine), Stops(game, foe, other)));
        Next(game, P0);
        Assert.True(Stops(game, foe, mine));
        Combat(game, Step.Main1, []);
        Loyal(game, yanling, -3);
        Assert.Equal(2, Hand(game));
        Loyal(game, yanling, -10, with: 10);
        Shows(game, "Foe tapped, Rock untapped, Mine untapped");
        Assert.Equal([P0], game.ExtraTurns);
    }

    [Fact]
    public void Geyadrone_Dihada_drains_and_corrupts_what_then_cant_hurt_her()
    {
        var game = Open(aims: "Foe");
        var (foe, clean) = (Lay(game, "their Foe 3/3")[0], Lay(game, "their Clean 1/1")[0]);
        var dihada = Buy(game, "Geyadrone Dihada", "{1}{U}{B}{R}");
        Assert.Equal(4, Loyalty(game, dihada));
        Loyal(game, dihada, 1);
        Shows(game, "aimed Clean|Foe, life 22, their life 18");
        Assert.Equal(1, Counters(game, foe, "corruption"));
        Hit(game, foe, dihada, 3);
        Assert.Equal(5, Loyalty(game, dihada));
        Hit(game, clean, dihada, 1);
        Assert.Equal(4, Loyalty(game, dihada));
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("Walker")]
    public void Geyadrone_Dihada_borrows_a_creature_or_planeswalker(string aims)
    {
        var game = Open(aims: aims);
        var dihada = Put(game, "Geyadrone Dihada");
        Lay(game, "their tapped Foe 3/3, their tapped Walker is Planeswalker, their Rock is Artifact");
        Loyal(game, dihada, -3);
        Assert.Equal("Foe|Geyadrone Dihada|Walker", Said(game).Seen[0]);
        Shows(game, $"{aims} mine, {aims} untapped, {aims} +Haste");
        Assert.Equal(1, Counters(game, Id(game, aims), "corruption"));
        Next(game, P1);
        Shows(game, $"{aims} theirs, {aims} -Haste");
        Assert.Equal(1, Counters(game, Id(game, aims), "corruption"));
    }

    [Fact]
    public void Geyadrone_Dihada_takes_every_corrupted_permanent_for_good()
    {
        var game = Open();
        var dihada = Put(game, "Geyadrone Dihada");
        foreach (var it in Lay(game, "their Foe 3/3, their Rock is Artifact")) Count(game, it, "corruption", 1);
        Lay(game, "their Clean 1/1");
        Loyal(game, dihada, -7, with: 7);
        Next(game, P1);
        Shows(game, "Foe mine, Rock mine, Clean theirs");
    }

    [Theory]
    [InlineData(Zone.Graveyard)]
    [InlineData(Zone.Exile)]
    public void Kaya_the_Inexorable_has_a_creature_come_back_to_hand_and_leave_a_spirit(Zone to)
    {
        var game = Open(aims: "Lent");
        var lent = Lay(game, "their Lent 2/2, their Foe 2/2")[0];
        game.Emit(new ControlChanged(lent, P0));
        Cast(game, "Raise the Alarm");
        var kaya = Buy(game, "Kaya the Inexorable", "{3}{W}{B}");
        Assert.Equal(5, Loyalty(game, kaya));
        Loyal(game, kaya, 1);
        Shows(game, "aimed Foe|Lent");
        Assert.Equal(1, Counters(game, lent, "ghostform"));
        Next(game, P1);
        game.MoveToZone(lent, to);
        Settle(game);
        Shows(game, "Lent hand, their hand 1, their tokens 0");
        var spirit = Assert.Single(Tokens(game), x => x.Card.Subtypes.Contains("Spirit"));
        Assert.Equal(("1/1 White Creature Spirit", true), (Looks(game, spirit.Id), Has(game, spirit.Id, "Flying")));
    }

    [Theory]
    [InlineData("Handy")]
    [InlineData("Buried")]
    [InlineData("Gone")]
    public void Kaya_the_Inexorable_exiles_a_permanent_and_leaves_an_emblem_that_casts_a_legend(string legend)
    {
        var game = Open(aims: "Rock;" + legend);
        var kaya = Put(game, "Kaya the Inexorable");
        Lay(game, "their Rock is Artifact, their Plains");
        foreach (var (name, zone, whose) in new[] { ("Handy", Zone.Hand, P0), ("Buried", Zone.Graveyard, P0), ("Gone", Zone.Exile, P0), ("Theirs", Zone.Exile, P1) })
            Put(game, Creature(name) with { Supertypes = ["Legendary"] }, whose, zone);
        Lay(game, "hand Ox 2/2, grave Elk 2/2");
        Loyal(game, kaya, -3);
        Assert.Equal(("Kaya the Inexorable|Rock", Zone.Exile), (Said(game).Seen[0], In(game, Id(game, "Rock"))));
        Loyal(game, kaya, -7, with: 7);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, On(game, legend));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("Buried|Gone|Handy|Kaya the Inexorable", Said(game).Seen[1]);
        Assert.Equal((1, 2), (On(game, legend), game.State.Battlefield.Count()));
    }

    [Fact]
    public void Nicol_Bolas_God_Pharaoh_exiles_to_a_nonland_card_i_may_cast_free_this_turn()
    {
        var game = Open(me: new Do("P1"));
        Lay(game, "their top Deep 2/2, their top Ox 2/2, their top 2 Plains");
        var bolas = Buy(game, "Nicol Bolas, God-Pharaoh", "{4}{U}{B}{R}");
        Assert.Equal(7, Loyalty(game, bolas));
        Loyal(game, bolas, 2);
        Shows(game, "Ox exile, Deep library, their library 41");
        From(game, Id(game, "Ox"));
        Shows(game, "Ox mine, Ox field");
        Loyal(game, bolas, 2);
        Shows(game, "Deep exile");
        Next(game, P0);
        Assert.False(CanCast(game, Id(game, "Deep")));
    }

    [Theory]
    [InlineData("P1", "their life 13, Foe d0, Walker L9")]
    [InlineData("Foe", "their life 20, Foe d7, Walker L9")]
    [InlineData("Walker", "their life 20, Foe d0, Walker L2")]
    public void Nicol_Bolas_God_Pharaoh_takes_two_cards_of_their_choice_and_deals_seven(string aims, string after)
    {
        var game = Open(aims: aims, theirAims: "Junk|Dross");
        var bolas = Put(game, "Nicol Bolas, God-Pharaoh");
        Lay(game, "their Foe 8/8, their Walker is Planeswalker, Mine 2/2, their hand Gem is Sorcery, their hand Junk is Sorcery, their hand Dross is Sorcery, hand Own is Sorcery");
        Loyal(game, bolas, 1);
        Shows(game, "Junk exile, Dross exile, Gem hand, Own hand");
        Loyal(game, bolas, -4);
        Shows(game, "aimed Foe|P1|Walker, " + after);
    }

    [Fact]
    public void Nicol_Bolas_God_Pharaoh_exiles_their_nonland_permanents()
    {
        var game = Open();
        var bolas = Put(game, "Nicol Bolas, God-Pharaoh");
        Lay(game, "their Foe 2/2, their Rock is Artifact, their Walker is Planeswalker, their Plains, Mine 2/2");
        Loyal(game, bolas, -12, with: 13);
        Shows(game, "Foe exile, Rock exile, Walker exile, Plains field, Mine field");
    }

    [Fact]
    public void Ajani_Valiant_Protector_grows_finds_a_creature_and_gives_my_life_in_counters()
    {
        var game = Open(aims: "Mine;Mine");
        Lay(game, "Mine 2/2, their Foe 2/2, top Deep 3/3, top Ox 2/2, top Shock, top Island");
        var ajani = Buy(game, "Ajani, Valiant Protector", "{4}{G}{W}");
        Assert.Equal(4, Loyalty(game, ajani));
        Loyal(game, ajani, 2);
        Shows(game, "Mine x2");
        Loyal(game, ajani, 1);
        Shows(game, "Ox hand, Shock library, Island library, Deep top, hand 1");
        game.ChangeLife(P0, -5, "test");
        Loyal(game, ajani, -11, with: 11);
        Shows(game, "Mine x17, Mine 19/19, Mine +Trample, Foe x0");
        Next(game, P1);
        Shows(game, "Mine 19/19, Mine -Trample");
    }

    [Fact]
    public void Professor_Onyx_drains_for_each_spell_cast_or_copied()
    {
        var game = Open(me: new Do("Trick"));
        var onyx = Buy(game, "Professor Onyx", "{4}{B}{B}");
        Assert.Equal(5, Loyalty(game, onyx));
        Cast(game, Card("Trick is Instant"), P1);
        Cast(game, Creature("Ox"));
        Shows(game, "life 20, their life 20");
        Cast(game, Card("Trick is Instant"), settle: false);
        Settle(game);
        Shows(game, "life 22, their life 18");
        Cast(game, Card("Trick is Instant"), settle: false);
        Cast(game, "Twincast");
        // Two spells cast and one copy.
        Shows(game, "life 28, their life 12");
    }

    [Fact]
    public void Professor_Onyx_pays_a_life_for_the_best_of_three()
    {
        var game = Open(aims: "Gem");
        var onyx = Put(game, "Professor Onyx");
        Lay(game, "top Deep is Sorcery, top Junk is Sorcery, top Gem is Sorcery, top Dross is Sorcery");
        Loyal(game, onyx, 1);
        Shows(game, "aimed Dross|Gem|Junk, life 19, Gem hand, Junk grave, Dross grave, Deep library");
    }

    [Fact]
    public void Professor_Onyx_has_the_opponent_sacrifice_the_strongest_of_their_creatures()
    {
        var game = Open(theirAims: "Twin");
        var onyx = Put(game, "Professor Onyx");
        Lay(game, "their Foe 3/3, their Twin 3/1, their Small 1/1, Mine 5/5");
        Loyal(game, onyx, -3);
        Assert.Equal("Foe|Twin", Said(game, P1).Seen[0]);
        Shows(game, "Twin grave, Foe field, Small field, Mine field");
    }

    [Theory]
    [InlineData(true, 2, 5, 0)]
    [InlineData(false, 2, -1, 2)]
    [InlineData(true, 8, 20, 1)]
    public void Professor_Onyx_asks_seven_times_for_a_card_or_three_life(bool yes, int cards, int life, int left)
    {
        var game = Open(them: new Do(yes: yes));
        var onyx = Put(game, "Professor Onyx");
        Lay(game, $"{cards} their hand Junk is Sorcery, hand Own is Sorcery");
        Loyal(game, onyx, -8, with: 8);
        Assert.Equal((life, left, 1, 20), (Life(game, P1), Hand(game, P1), Hand(game), Life(game)));
    }

    [Fact]
    public void Ral_Izzet_Viceroy_takes_one_of_two_and_burns_for_his_spells()
    {
        var game = Open(aims: "Gem;Foe");
        Lay(game, "top Deep is Sorcery, top Junk is Artifact, top Gem is Sorcery, their Foe 9/9");
        var ral = Buy(game, "Ral, Izzet Viceroy", "{3}{U}{R}");
        Assert.Equal(5, Loyalty(game, ral));
        Loyal(game, ral, 1);
        Shows(game, "aimed Gem|Junk, Gem hand, Junk grave, Deep top");
        Lay(game, "grave Shock, grave Lava Spike, exiled Opt, exiled Rock is Artifact, grave Ox 2/2, their grave Opt, their exiled Opt");
        Loyal(game, ral, -3);
        Shows(game, "Foe d3");
    }

    [Fact]
    public void Ral_Izzet_Viceroy_leaves_an_emblem_that_burns_and_draws_for_each_spell()
    {
        var game = Open(aims: "P1");
        var ral = Put(game, "Ral, Izzet Viceroy");
        Loyal(game, ral, -8, with: 8);
        Assert.Equal(P0, Emblem(game).Controller);
        Cast(game, Creature("Ox"));
        Cast(game, Card("Trick is Instant"), P1);
        Shows(game, "their life 20, hand 0");
        Cast(game, Card("Trick is Instant"));
        Shows(game, "their life 16, hand 2");
    }

    [Fact]
    public void Tyvar_Jubilant_Brawler_lets_creatures_act_at_once_and_untaps_one()
    {
        var game = Open(aims: "P1;Prodigal Pyromancer");
        var tyvar = Buy(game, "Tyvar, Jubilant Brawler", "{1}{B}{G}");
        var pinger = Cast(game, "Prodigal Pyromancer");
        Assert.Equal((3, false), (Loyalty(game, tyvar), Has(game, pinger, "Haste")));
        game.Take(Abilities(game, pinger).Single(), P0);
        Settle(game);
        Assert.True(Tapped(game, pinger));
        Loyal(game, tyvar, 1);
        Assert.False(Tapped(game, pinger));
        pinger = Cast(game, "Prodigal Pyromancer");
        Assert.Single(Abilities(game, pinger));
        Dies(game, tyvar);
        Assert.Empty(Abilities(game, pinger));
    }

    [Theory]
    [InlineData("Two", true, "Two field, Old grave")]
    [InlineData("Old", true, "Two grave, Old field")]
    [InlineData("Two", false, "Two grave, Old grave")]
    public void Tyvar_Jubilant_Brawler_mills_three_and_may_return_a_small_creature(string aims, bool yes, string after)
    {
        var game = Open(aims: aims, me: new Do(yes: yes));
        var tyvar = Put(game, "Tyvar, Jubilant Brawler");
        Lay(game, "grave Old 1/1, their grave Theirs 1/1, top Two 2/2, top Three 3/3 Bear green {2}{G}, top Rock is Artifact");
        Loyal(game, tyvar, -2);
        Shows(game, (yes ? "aimed Old|Two, " : "") + after + ", Three grave, Rock grave, library 40");
    }

    [Fact]
    public void Estrid_the_Masked_untaps_my_enchanted_permanents()
    {
        var game = Open();
        Lay(game, "tapped Mine 2/2, worn Pacifism, tapped Bare 1/1, tapped Rock is Artifact, their tapped Foe 2/2, worn Pacifism");
        var estrid = Buy(game, "Estrid, the Masked", "{1}{G}{W}{U}");
        Assert.Equal(3, Loyalty(game, estrid));
        Loyal(game, estrid, 2);
        Shows(game, "Mine untapped, Bare tapped, Rock tapped, Foe tapped");
    }

    [Fact]
    public void Estrid_the_Masked_gives_another_permanent_a_mask_that_dies_for_it()
    {
        var game = Open(aims: "Rock;Rock;Rock");
        var estrid = Put(game, "Estrid, the Masked");
        var rock = Lay(game, "Rock is Artifact, their Foe 2/2")[0];
        Loyal(game, estrid, -1);
        var mask = Assert.Single(Tokens(game));
        Assert.Equal(("Foe|Rock", "Mask", "White Enchantment Aura", rock), (Said(game).Seen[0], mask.Card.Name, Looks(game, mask.Id), mask.AttachedTo));
        Cast(game, "Disenchant");
        Shows(game, "Rock field, tokens 0");
        Cast(game, "Disenchant");
        Shows(game, "Rock grave");
    }

    [Fact]
    public void Estrid_the_Masked_returns_enchantments_and_then_the_auras_to_sit_on_them()
    {
        var game = Open(me: new Do("Fiend"));
        var estrid = Put(game, "Estrid, the Masked");
        Lay(game, "grave Shrine is Enchantment, their grave Theirs is Enchantment, top Deep is Enchantment, top 3 Junk is Sorcery, top Rock is Artifact, top Pacifism, top Ox 2/2");
        Top(game, Card("Fiend 3/3") with { Types = ["Enchantment", "Creature"] });
        Loyal(game, estrid, -7, with: 7);
        Shows(game, "Shrine field, Fiend field, Pacifism field, Rock grave, Ox grave, Deep library, Theirs grave, library 41");
        Assert.Equal(Id(game, "Fiend"), game.State.Object(Id(game, "Pacifism")).AttachedTo);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nissa_of_Shadowed_Boughs_gains_loyalty_for_lands_and_wakes_one(bool yes)
    {
        var game = Open(aims: "Swamp", me: new Do(yes: yes));
        Lay(game, "tapped Swamp, their Plains");
        var nissa = Buy(game, "Nissa of Shadowed Boughs", "{2}{B}{G}");
        Assert.Equal(4, Loyalty(game, nissa));
        PlayLand(game, "Island");
        Enter(game, "Mountain", P1);
        Assert.Equal(5, Loyalty(game, nissa));
        Loyal(game, nissa, 1);
        var swamp = Id(game, "Swamp");
        Shows(game, "aimed Island|Swamp, Swamp untapped");
        Assert.Equal(yes ? ("3/3 Colorless Creature Land Elemental Swamp", true, true) : ("Colorless Land Swamp", false, false), (Looks(game, swamp), Has(game, swamp, "Haste"), Has(game, swamp, "Menace")));
        Next(game, P1);
        Assert.Equal("Colorless Land Swamp", Looks(game, swamp));
    }

    [Theory]
    [InlineData("Two")]
    [InlineData("Grim")]
    public void Nissa_of_Shadowed_Boughs_puts_a_creature_down_that_costs_no_more_than_my_lands(string aims)
    {
        var game = Open(aims: aims);
        var nissa = Put(game, "Nissa of Shadowed Boughs");
        Lay(game, "2 Swamp, their Plains, hand Two 2/2, hand Three 3/3 Bear green {2}{G}, hand Rock is Artifact, grave Grim 2/2, grave Big 4/4 Bear green {3}{G}, their grave Theirs 1/1");
        Loyal(game, nissa, -5, with: 5);
        Shows(game, $"aimed Grim|Two, {aims} field, {aims} x2, {aims} 4/4, Three hand, Big grave");
    }

    [Theory]
    [InlineData("{3}", 3, "aimed Gem|Junk|Rock, Gem hand, Junk library, hand 1, Deep top")]
    [InlineData("{3}", 2, "aimed Gem|Rock, Gem hand, Junk top, hand 1")]
    [InlineData("{3}", 0, "hand 0, Rock top")]
    public void Karn_Living_Legacy_makes_a_powerstone_and_looks_at_as_many_cards_as_mana_is_paid(string mana, int pays, string after)
    {
        var game = Open(aims: "Gem", me: new Do(number: pays));
        Lay(game, "top Deep is Sorcery, top Junk is Sorcery, top Gem is Sorcery, top Rock is Artifact");
        var karn = Buy(game, "Karn, Living Legacy", "{4}");
        Assert.Equal(4, Loyalty(game, karn));
        Loyal(game, karn, 1);
        Assert.Equal(("Colorless Artifact Powerstone", true), (Token(game), Tapped(game, Tokens(game)[0].Id)));
        Next(game, P0);
        Loyal(game, karn, -1, settle: false);
        Pool(game, mana);
        Settle(game);
        Shows(game, after);
        Assert.Equal(3 - pays, game.P0().Pool.Total);
    }

    [Fact]
    public void Karn_Living_Legacy_leaves_an_emblem_that_taps_artifacts_for_damage()
    {
        var game = Open(aims: "P1");
        var karn = Put(game, "Karn, Living Legacy");
        Loyal(game, karn, -7, with: 7);
        Lay(game, "their Relic is Artifact, Mine 2/2");
        var emblem = Emblem(game).Id;
        Assert.Empty(Abilities(game, emblem));
        // One that has just come can be tapped for it too.
        Cast(game, Creature("Cog") with { Types = ["Artifact", "Creature"] });
        Use(game, emblem);
        Shows(game, "their life 19, Cog tapped, Mine untapped, Relic untapped");
        Assert.Empty(Abilities(game, emblem));
    }

    [Theory]
    [InlineData(true, 2, true)]
    [InlineData(true, 1, false)]
    [InlineData(false, 3, false)]
    public void Kytheon_Hero_of_Akros_turns_over_after_attacking_with_two_others(bool attacks, int others, bool turned)
    {
        var game = Open();
        var kytheon = Play(game, "Kytheon, Hero of Akros // Gideon, Battle-Forged", "{W}");
        var army = Enumerable.Range(0, others).Select(_ => Put(game, Creature("Mine"), P0)).ToArray();
        Pay(game, kytheon, "{2}{W}");
        Assert.True(Has(game, kytheon, "Indestructible"));
        Fight(game, attacks ? [kytheon, .. army] : army);
        Assert.Equal(turned ? ("White Planeswalker Gideon", 3) : ("2/1 White Creature Human Soldier", 0), (Looks(game, kytheon), Loyalty(game, kytheon)));
    }

    [Fact]
    public void Kytheons_Gideon_protects_a_creature_until_my_next_turn_and_fights()
    {
        var game = Open(aims: "Mine");
        var gideon = Put(game, "Kytheon, Hero of Akros // Gideon, Battle-Forged");
        Fight(game, [gideon, Put(game, Creature("One"), P0), Put(game, Creature("Two"), P0)]);
        Lay(game, "tapped Mine 2/2, their Foe 5/5");
        Loyal(game, gideon, 1);
        Shows(game, "Mine untapped, Mine +Indestructible");
        Next(game, P1);
        Hit(game, Id(game, "Foe"), Id(game, "Mine"), 5);
        Shows(game, "Mine field, Mine +Indestructible");
        Next(game, P0);
        Shows(game, "Mine -Indestructible");
        Loyal(game, gideon, 0);
        Assert.Equal(("4/4 White Creature Planeswalker Gideon Human Soldier", true), (Looks(game, gideon), Has(game, gideon, "Indestructible")));
        Hit(game, Id(game, "Foe"), gideon, 3);
        Assert.Equal((4, 0), (Loyalty(game, gideon), game.State.Object(gideon).Damage));
        Next(game, P1);
        Assert.Equal("White Planeswalker Gideon", Looks(game, gideon));
    }

    [Fact]
    public void Kytheons_Gideon_has_a_creature_attack_him_in_its_next_turn()
    {
        var game = Open(aims: "Foe");
        var gideon = Put(game, "Kytheon, Hero of Akros // Gideon, Battle-Forged");
        Fight(game, [gideon, Put(game, Creature("One"), P0), Put(game, Creature("Two"), P0)]);
        Lay(game, "their Foe 2/2, their Other 2/2");
        Loyal(game, gideon, 2);
        Assert.Equal(5, Loyalty(game, gideon));
        Untaps(game, P1);
        Fight(game, []);
        Shows(game, "Foe tapped, Other untapped, life 20");
        Assert.Equal(3, Loyalty(game, gideon));
        Next(game, P0);
        Untaps(game, P1);
        Fight(game, []);
        Shows(game, "Foe untapped");
    }

    [Fact]
    public void Kaya_Geist_Hunter_gives_deathtouch_and_grows_a_token()
    {
        var game = Open(aims: "Soldier");
        Lay(game, "Mine 2/2, their Foe 2/2");
        Cast(game, "Raise the Alarm");
        var kaya = Buy(game, "Kaya, Geist Hunter", "{1}{W}{B}");
        Assert.Equal(3, Loyalty(game, kaya));
        Loyal(game, kaya, 1);
        Shows(game, "aimed Soldier|Soldier, Mine +Deathtouch, Foe -Deathtouch, Mine x0");
        Assert.Equal((1, 2), (Tokens(game).Sum(x => Counters(game, x.Id)), Tokens(game).Count(x => Has(game, x.Id, "Deathtouch"))));
        Next(game, P1);
        Shows(game, "Mine -Deathtouch");
    }

    [Fact]
    public void Kaya_Geist_Hunter_doubles_my_tokens_for_the_turn()
    {
        var game = Open();
        var kaya = Put(game, "Kaya, Geist Hunter");
        Loyal(game, kaya, -2);
        Cast(game, "Raise the Alarm");
        Cast(game, "Raise the Alarm", P1);
        Shows(game, "tokens 4, their tokens 2");
        Next(game, P0);
        Cast(game, "Raise the Alarm");
        Shows(game, "tokens 6");
    }

    [Fact]
    public void Kaya_Geist_Hunter_makes_a_spirit_for_each_card_of_the_graveyards()
    {
        var game = Open();
        var kaya = Put(game, "Kaya, Geist Hunter");
        Lay(game, "2 grave Shock, 3 their grave Opt, exiled Shock");
        Loyal(game, kaya, -6, with: 7);
        Shows(game, "tokens 5, graveyard 0, their graveyard 0");
        Assert.All(Tokens(game), x => Assert.Equal(("1/1 White Creature Spirit", true), (Looks(game, x.Id), Has(game, x.Id, "Flying"))));
        Assert.Equal(6, game.State.All.Count(x => x.Zone == Zone.Exile));
    }

    [Fact]
    public void Ajani_Goldmane_gains_grows_and_makes_an_avatar_of_my_life()
    {
        var game = Open();
        Lay(game, "Mine 2/2, their Foe 2/2");
        var ajani = Buy(game, "Ajani Goldmane", "{2}{W}{W}");
        Assert.Equal(4, Loyalty(game, ajani));
        Loyal(game, ajani, 1);
        Shows(game, "life 22");
        Loyal(game, ajani, -1);
        Lay(game, "Late 1/1");
        Shows(game, "Mine 3/3, Mine x1, Mine +Vigilance, Late x0, Late -Vigilance, Foe x0");
        Next(game, P1);
        Shows(game, "Mine 3/3, Mine -Vigilance");
        Loyal(game, ajani, -6, with: 6);
        Assert.Equal("22/22 White Creature Avatar", Token(game));
        game.ChangeLife(P0, -7, "test");
        Assert.Equal("15/15 White Creature Avatar", Token(game));
    }

    [Fact]
    public void Ral_Zarek_taps_one_permanent_untaps_another_and_bolts()
    {
        var game = Open(aims: "Foe;Rock;P1");
        Lay(game, "their Foe 2/2, tapped Rock is Artifact");
        var ral = Buy(game, "Ral Zarek", "{2}{U}{R}");
        Assert.Equal(4, Loyalty(game, ral));
        Loyal(game, ral, 1);
        Assert.Equal(["Foe|Ral Zarek|Rock", "Ral Zarek|Rock"], Said(game).Seen);
        Shows(game, "Foe tapped, Rock untapped");
        Loyal(game, ral, -2);
        Shows(game, "their life 17");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(4)]
    public void Ral_Zarek_takes_a_turn_for_each_of_five_coins_that_is_heads(int heads)
    {
        var game = Open();
        var ral = Put(game, "Ral Zarek");
        int Coming()
        {
            var coins = game.Rng.Copy();
            return Enumerable.Range(0, 5).Count(_ => coins.Next(2) == 0);
        }
        while (Coming() != heads) game.Rng.Next();
        Loyal(game, ral, -7, with: 7);
        Assert.Equal(Enumerable.Repeat(P0, heads), game.ExtraTurns);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(3)]
    public void Sorin_Markov_drains_and_sets_an_opponents_life_to_ten(int life)
    {
        var game = Open(aims: "P1;P1");
        var sorin = Buy(game, "Sorin Markov", "{3}{B}{B}{B}");
        Assert.Equal(4, Loyalty(game, sorin));
        Loyal(game, sorin, 2);
        Shows(game, "life 22, their life 18");
        game.Emit(new LifeChanged(P1, life - 18, "test"));
        Loyal(game, sorin, -3);
        Shows(game, "life 22, their life 10");
    }

    [Fact]
    public void Sorin_Markov_has_me_play_the_others_next_turn()
    {
        var game = Open(me: new Do("P1"), them: new Do("P0"));
        var sorin = Put(game, "Sorin Markov");
        Loyal(game, sorin, -7, with: 8);
        Next(game, P1);
        Cast(game, "Lava Spike", P1);
        Shows(game, "life 20, their life 17");
        Next(game, P0);
        Next(game, P1);
        Cast(game, "Lava Spike", P1);
        Shows(game, "life 17, their life 17");
    }

    [Fact]
    public void Garruk_Wildspeaker_untaps_two_lands_makes_a_beast_and_overruns()
    {
        var game = Open(aims: "Swamp|Plains");
        Lay(game, "tapped Swamp, tapped Island, their tapped Plains, tapped Rock is Artifact");
        var garruk = Buy(game, "Garruk Wildspeaker", "{2}{G}{G}");
        Assert.Equal(3, Loyalty(game, garruk));
        Loyal(game, garruk, 1);
        Shows(game, "aimed Island|Plains|Swamp, Swamp untapped, Plains untapped, Island tapped, Rock tapped");
        Loyal(game, garruk, -1);
        Assert.Equal("3/3 Green Creature Beast", Token(game));
        Lay(game, "their Foe 2/2");
        Loyal(game, garruk, -4, with: 4);
        Assert.Equal(("6/6 Green Creature Beast", true), (Token(game), Has(game, Tokens(game)[0].Id, "Trample")));
        Shows(game, "Foe 2/2");
    }

    [Fact]
    public void Kiora_Behemoth_Beckoner_draws_for_big_creatures_and_untaps_a_permanent()
    {
        var game = Open(aims: "Plains");
        var kiora = Buy(game, "Kiora, Behemoth Beckoner", "{2}{U}");
        Assert.Equal(7, Loyalty(game, kiora));
        Lay(game, "Three 3/5, their Big 4/4, their tapped Plains, tapped Rock is Artifact");
        Assert.Equal(0, Hand(game));
        Lay(game, "Four 4/1");
        Assert.Equal(1, Hand(game));
        Loyal(game, kiora, -1);
        Shows(game, "Plains untapped, Rock tapped");
    }

    /// <summary>Activates the "[−X]" ability of a walker whose controller's <see cref="Do"/> chooses X.</summary>
    static void LoyalX(Game game, ObjectId walker, int x)
    {
        var before = Loyalty(game, walker);
        game.Take(Abilities(game, walker).Single(a => a.Text.StartsWith("[−X]")), P0);
        Assert.Equal(before - x, Loyalty(game, walker));
        Settle(game);
    }

    [Fact]
    public void Chandra_Hopes_Beacon_copies_the_first_instant_of_a_turn_and_makes_mana()
    {
        var game = Open(me: new Do("P1"), says: "Blue;Red");
        var chandra = Buy(game, "Chandra, Hope's Beacon", "{4}{R}{R}");
        Assert.Equal(5, Loyalty(game, chandra));
        Cast(game, "Shock");
        Shows(game, "their life 16");
        Cast(game, "Shock");
        Shows(game, "their life 14");
        Next(game, P0);
        Cast(game, "Shock", P1);
        Cast(game, "Shock");
        var life = Life(game, P1);
        Assert.Equal(10, life);
        Pool(game, "");
        Loyal(game, chandra, 2);
        Assert.Equal((2, 1, 1), (game.P0().Pool.Total, game.P0().Pool.Of(Color.Blue), game.P0().Pool.Of(Color.Red)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Chandra_Hopes_Beacon_exiles_five_and_lets_me_cast_one_spell_of_them_until_my_next_turn_ends(int later)
    {
        var game = Open(me: new Do("P1"));
        var chandra = Put(game, "Chandra, Hope's Beacon");
        Lay(game, "top Deep is Sorcery, top Ox 2/2, top Shock, top Lava Spike, top 2 Island");
        Loyal(game, chandra, 1);
        Shows(game, "Deep library, library 41");
        Dies(game, chandra);
        if (later > 0) { Next(game, P1); Next(game, P0); }
        Assert.Equal((true, true, false), (CanCast(game, Id(game, "Shock")), CanCast(game, Id(game, "Lava Spike")), CanCast(game, Id(game, "Ox"))));
        From(game, Id(game, "Shock"), "{R}");
        Shows(game, "their life 18");
        Assert.False(CanCast(game, Id(game, "Lava Spike")));
    }

    [Fact]
    public void Chandra_Hopes_Beacon_leaves_what_she_exiled_after_my_next_turn()
    {
        var game = Open();
        var chandra = Put(game, "Chandra, Hope's Beacon");
        Lay(game, "top Lava Spike");
        Loyal(game, chandra, 1);
        foreach (var who in new[] { P1, P0, P1, P0 }) Next(game, who);
        Assert.False(CanCast(game, Id(game, "Lava Spike")));
    }

    [Theory]
    [InlineData("Foe|P1", "their life 17, Foe d3")]
    [InlineData("P1", "their life 17, Foe d0")]
    public void Chandra_Hopes_Beacon_deals_x_to_each_of_up_to_two_targets(string aims, string after)
    {
        var game = Open(aims: aims, me: new Do(number: 3));
        var chandra = Put(game, "Chandra, Hope's Beacon");
        Lay(game, "their Foe 5/5");
        LoyalX(game, chandra, 3);
        Shows(game, after);
    }

    [Fact]
    public void Kasmina_Enigma_Sage_scries_and_makes_a_fractal_and_shares_her_abilities()
    {
        var game = Open(me: new Do(number: 2));
        var kasmina = Buy(game, "Kasmina, Enigma Sage", "{1}{G}{U}");
        Assert.Equal(2, Loyalty(game, kasmina));
        Lay(game, "Walker is Planeswalker, their Theirs is Planeswalker");
        Loyal(game, kasmina, 2);
        Assert.Single(game.Log.OfType<Scryed>(), x => x.Top.Count + x.Bottom.Count == 1);
        var walker = Id(game, "Walker");
        LoyalX(game, walker, 2);
        Assert.Equal(("2/2 Blue Green Creature Fractal", 7, 4), (Token(game), Loyalty(game, walker), Loyalty(game, kasmina)));
        Next(game, P1);
        Assert.Empty(Abilities(game, Id(game, "Theirs"), P1));
        Next(game, P0);
        LoyalX(game, kasmina, 2);
        Assert.Equal("2/2 Blue Green Creature Fractal, 2/2 Blue Green Creature Fractal", Made(game));
    }

    [Theory]
    [InlineData("Kasmina, Enigma Sage", "Cultivate|Opt")]
    [InlineData("Chandra, Pyromaster", "Shock")]
    public void Kasmina_Enigma_Sage_finds_a_spell_of_the_walkers_color_to_cast(string who, string among)
    {
        var game = Open(me: new Do("Opt|Shock|P1"));
        Put(game, "Kasmina, Enigma Sage");
        var walker = who.StartsWith("Kasmina") ? Id(game, who) : Put(game, who);
        Lay(game, "top Opt, top Shock, top Cultivate, top Ox 2/2, top Duress");
        Loyal(game, walker, -8, with: 9);
        Assert.Equal(among, Said(game).Seen[0]);
        Assert.Equal(who.StartsWith("Kasmina") ? (1, 20) : (0, 18), (Hand(game), Life(game, P1)));
    }

    // ---- Seasons, spree and tiered ----

    [Theory]
    [InlineData("return target permanent|rabbit|rabbit", "Rock", "aimed Land|Rock|Three, Rock field, Rock +Indestructible, tokens 2, hand 0, Three grave")]
    [InlineData("return target permanent|exile target", "Foe;Three", "Three field, Foe exile, their hand 1, tokens 0")]
    [InlineData("exile target|exile target|rabbit", "Foe;Mine", "aimed Foe|Mine|Relic, Foe exile, Mine exile, their hand 1, hand 1, tokens 1")]
    public void Season_of_the_Burrow_spends_five_pawprints(string modes, string aims, string after)
    {
        var game = Played("Season of the Burrow", "{3}{W}{W}", modes, aims, "their Foe 2/2, their Relic is Artifact, Mine 2/2, grave Rock is Artifact {3}, grave Three 3/3 Bear green {2}{G}, grave Four 4/4 Bear green {3}{G}, grave Shock, their grave Theirs 1/1, grave Land is Land {0}", after);
        if (modes.Contains("rabbit")) Assert.Equal("1/1 White Creature Rabbit", Looks(game, Tokens(game)[0].Id));
        if (modes.StartsWith("return")) Assert.Equal(1, Counters(game, Id(game, aims.Split(';')[^1]), "indestructible"));
    }

    [Fact]
    public void Season_of_the_Bold_makes_treasures_and_burns_a_creature_for_each_spell()
    {
        var game = Played("Season of the Bold", "{3}{R}{R}", "treasure|treasure|whenever you cast", "Foe;Foe", "their Foe 9/9", "tokens 2, Foe d0");
        Assert.All(Tokens(game), x => Assert.Equal(("Treasure", true), (x.Card.Name, x.Tapped)));
        Cast(game, Creature("Ox"));
        Cast(game, Card("Trick is Instant"), P1);
        Shows(game, "Foe d2");
        Next(game, P1);
        Next(game, P0);
        Cast(game, Creature("Ox"));
        Shows(game, "Foe d2");
        Next(game, P1);
        Cast(game, Card("Trick is Instant"));
        Shows(game, "Foe d0");
    }

    [Fact]
    public void Season_of_the_Bold_exiles_cards_to_play_until_my_next_turn_ends()
    {
        var game = Played("Season of the Bold", "{3}{R}{R}", "exile the top two|exile the top two|treasure", "", "top Deep 2/2, top Ox 2/2, top Island, top Elk 3/3, top Shock", "Ox exile, Island exile, Elk exile, Shock exile, Deep library, tokens 1");
        From(game, Id(game, "Ox"), "{1}{G}");
        Next(game, P1);
        Next(game, P0);
        From(game, Id(game, "Island"));
        Assert.True(CanCast(game, Id(game, "Elk")));
        Next(game, P1);
        Next(game, P0);
        Shows(game, "Ox field, Island field");
        Assert.False(CanCast(game, Id(game, "Elk")));
    }

    [Theory]
    [InlineData("draw a card|draw a card|draw a card|draw a card|draw a card", "", "hand 5, tokens 2, Mine field")]
    [InlineData("choose an artifact|choose an artifact|draw a card", "Mine;Rock", "hand 1, tokens 4, Mine field")]
    [InlineData("draw a card|draw a card|return each", "", "hand 4, tokens 2, Mine hand, Rock hand, Foe hand, Swamp field")]
    public void Season_of_Weaving_draws_copies_and_returns(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "Mine 2/2, Rock is Artifact, their Foe 2/2, Swamp");
        Cast(game, "Raise the Alarm");
        Buy(game, "Season of Weaving", "{4}{U}{U}");
        Shows(game, after);
        Assert.Equal(aims == "" ? 0 : 2, Tokens(game).Count(x => x.Card.Name is "Mine" or "Rock"));
    }

    [Theory]
    [InlineData("each player sacrifices|draw a card for each|draw a card for each", "hand 4, Mine grave, Foe grave, their life 20")]
    [InlineData("draw a card for each|draw a card for each", "hand 2, Mine field, Foe field")]
    [InlineData("each player sacrifices|each player sacrifices|each opponent loses", "hand 0, Mine grave, Foe grave, their life 17")]
    public void Season_of_Loss_sacrifices_draws_for_the_dead_and_drains(string modes, string after)
    {
        var game = Open(modes);
        var (dead, theirs) = (Lay(game, "Dead 1/1")[0], Lay(game, "their Gone 1/1")[0]);
        Lay(game, "Mine 2/2, their Foe 2/2, grave Old 1/1, grave Shock, their grave Theirs 1/1");
        Dies(game, dead);
        Dies(game, theirs);
        Buy(game, "Season of Loss", "{3}{B}{B}");
        Shows(game, after);
    }

    [Theory]
    [InlineData("Return the Favor", "{R}{R}", "{R}{R}{1}", "their casts Shock")]
    [InlineData("Three Steps Ahead", "{U}", "{U}{2}", "")]
    [InlineData("Explosive Derailment", "{R}", "{R}{2}", "their Foe 2/2")]
    [InlineData("Getaway Glamer", "{W}", "{W}{1}", "their Foe 2/2")]
    [InlineData("Insatiable Avarice", "{B}", "{B}{2}", "")]
    [InlineData("Great Train Heist", "{R}", "{R}{R}", "")]
    public void Spree_cards_are_cast_for_no_less_than_a_mode(string card, string cost, string mana, string board) =>
        Assert.Equal((false, true), (Castable(card, cost, board), Castable(card, mana, board)));

    [Theory]
    [InlineData("Three Steps Ahead", "{U}{1}{U}", "", true)]
    [InlineData("Great Train Heist", "{R}{2}", "", true)]
    [InlineData("Phantom Interference", "{U}{1}", "", false)]
    [InlineData("Phantom Interference", "{U}{1}", "their casts Shock", true)]
    [InlineData("Phantom Interference", "{U}{3}", "", true)]
    public void Spree_cards_are_cast_where_any_mode_can_be_chosen_and_paid_for(string card, string mana, string board, bool can) =>
        Assert.Equal(can, Castable(card, mana, board));

    [Theory]
    [InlineData("{R}{R}{1}", "copy target instant", "Shock;P1", "their life 18, Mine d2")]
    [InlineData("{R}{R}{1}", "change the target", "Shock;P1", "aimed Shock, their life 18, Mine d0")]
    [InlineData("{R}{R}{2}", "copy target instant|change the target", "Shock;Shock;P1;Foe", "their life 18, Mine d0, Foe d2")]
    public void Return_the_Favor_copies_a_spell_or_turns_it_elsewhere(string mana, string modes, string aims, string after) =>
        Played("Return the Favor", mana, modes, aims, "Mine 5/5, their Foe 5/5, casts Trick is Instant, their casts Shock", after, them: new Do("Mine"));

    [Theory]
    [InlineData("copy target instant", "their life 19, Mine d1")]
    [InlineData("change the target", "their life 19, Mine d0")]
    public void Return_the_Favor_answers_an_activated_ability_too(string modes, string after)
    {
        var game = Open(modes, "Prodigal Pyromancer!;P1", them: new Do("Mine"));
        Lay(game, "Mine 5/5, their Prodigal Pyromancer");
        game.Take(Abilities(game, Id(game, "Prodigal Pyromancer"), P1).Single(), P1);
        Buy(game, "Return the Favor", "{R}{R}{1}");
        Shows(game, after);
    }

    [Theory]
    [InlineData("{U}{1}{U}", "counter target spell", "Shock", "aimed Shock|Trick, Shock grave, Mine d0, tokens 0, hand 1")]
    [InlineData("{U}{3}", "create a token", "Mine", "aimed Mine|Rock, Mine d2, tokens 1, hand 1")]
    [InlineData("{U}{2}", "draw two cards", "Junk", "Junk grave, hand 2, tokens 0, Mine d2")]
    [InlineData("{U}{1}{U}{3}{2}", "counter target spell|create a token|draw two cards", "Shock;Rock;Junk", "Shock grave, Mine d0, tokens 1, Junk grave, hand 2")]
    public void Three_Steps_Ahead_counters_copies_and_draws(string mana, string modes, string aims, string after)
    {
        var game = Played("Three Steps Ahead", mana, modes, aims, "Mine 5/5, Rock is Artifact, their Foe 2/2, hand Junk is Sorcery, casts Trick is Instant, their casts Shock", after, them: new Do("Mine"));
        if (after.Contains("tokens 1")) Assert.Equal(aims.Contains("Mine") ? "5/5 Green Creature Bear" : "Colorless Artifact", Token(game));
    }

    [Theory]
    [InlineData("{R}{2}", "4 damage", "Foe", "aimed Foe|Mine, Foe d4, Relic field")]
    [InlineData("{R}{2}", "destroy target artifact", "Relic", "aimed Relic|Rock, Foe d0, Relic grave")]
    [InlineData("{R}{4}", "4 damage|destroy target artifact", "Foe;Relic", "Foe d4, Relic grave, their life 20")]
    public void Explosive_Derailment_burns_a_creature_and_breaks_an_artifact(string mana, string modes, string aims, string after) =>
        Played("Explosive Derailment", mana, modes, aims, "their Foe 9/9, Mine 2/2, their Relic is Artifact, Rock is Artifact", after);

    [Theory]
    [InlineData("{1}{W}", "cross-slash", "Foe", "aimed Foe|Mine|Other, Foe grave, Mine field, Other field, Up field")]
    [InlineData("{1}{W}{1}", "blade beam", "Foe|Mine", "Foe grave, Mine grave, Other field, Up field")]
    [InlineData("{1}{W}{3}{W}", "omnislash", "", "Foe grave, Mine grave, Other grave, Up field, Rock field")]
    public void Clouds_Limit_Break_destroys_tapped_creatures(string mana, string modes, string aims, string after) =>
        Played("Cloud's Limit Break", mana, modes, aims, "their tapped Foe 2/2, tapped Mine 2/2, their tapped Other 2/2, their Up 2/2, tapped Rock is Artifact", after);

    [Fact]
    public void Getaway_Glamer_exiles_a_nontoken_creature_until_the_end_step()
    {
        var game = Open("exile target nontoken", "Foe");
        Cast(game, "Raise the Alarm");
        Lay(game, "Mine 2/2, their grown Foe 2/2");
        Buy(game, "Getaway Glamer", "{W}{1}");
        Shows(game, "aimed Foe|Mine, Foe exile");
        Begin(game, Step.End);
        Shows(game, "Foe field, Foe theirs, Foe x0");
    }

    [Theory]
    [InlineData("Big", "Big grave")]
    [InlineData("Twin", "Twin grave")]
    [InlineData("Small", "Small field")]
    public void Getaway_Glamer_destroys_a_creature_with_none_stronger(string aims, string after) =>
        Played("Getaway Glamer", "{W}{2}", "destroy target creature", aims, "Small 2/2, their Big 4/4, their Twin 4/1", "aimed Big|Small|Twin, " + after);

    [Theory]
    [InlineData("{1}{U}", "blizzard", "Foe hand, Foe theirs, their hand 1", "")]
    [InlineData("{1}{U}{2}", "blizzara", "Foe top", "top")]
    [InlineData("{1}{U}{2}", "blizzara", "Foe bottom", "bottom")]
    public void Ice_Magic_returns_a_creature_to_hand_or_library(string mana, string modes, string after, string says) =>
        Played("Ice Magic", mana, modes, "Foe", "Mine 2/2, their Foe 2/2, their Rock is Artifact", "aimed Foe|Mine, " + after, them: new Do(yes: says != "bottom"));

    [Fact]
    public void Ice_Magic_has_the_owner_shuffle_a_creature_away()
    {
        var game = Played("Ice Magic", "{1}{U}{5}{U}", "blizzaga", "Foe", "Mine 2/2, their Foe 2/2", "Foe library, their library 41, library 40, Mine field");
        Assert.Contains(game.Log, x => x is LibraryShuffled shuffled && shuffled.Player == P1);
    }

    [Theory]
    [InlineData("{W}", "cure", "Rock", "Rock +Hexproof, Rock +Indestructible, Mine -Hexproof, life 20")]
    [InlineData("{W}{1}", "cura —", "Foe", "Foe +Hexproof, Foe +Indestructible, Mine -Hexproof, life 23")]
    [InlineData("{W}{3}{W}", "curaga", "", "Rock +Hexproof, Rock +Indestructible, Mine +Hexproof, Mine +Indestructible, Forest +Indestructible, Foe -Hexproof, Foe -Indestructible, life 26")]
    public void Restoration_Magic_protects_permanents_for_the_turn(string mana, string modes, string aims, string after)
    {
        var game = Played("Restoration Magic", mana, modes, aims, "Mine 2/2, Rock is Artifact, Forest, their Foe 2/2", after);
        Next(game, P1);
        Shows(game, "Rock -Hexproof, Mine -Hexproof, Foe -Hexproof, Foe -Indestructible");
    }

    [Theory]
    [InlineData("{G}", "somersault", "Mine 4/5")]
    [InlineData("{G}{2}", "meteor strikes", "Mine 4/6")]
    [InlineData("{G}{6}{G}", "final heaven", "Mine 6/9")]
    public void Tifas_Limit_Break_grows_a_creature_for_the_turn(string mana, string modes, string after)
    {
        var game = Played("Tifa's Limit Break", mana, modes, "Mine", "Mine 2/3, their Foe 2/2", after + ", Foe 2/2");
        Next(game, P1);
        Shows(game, "Mine 2/3");
    }

    [Theory]
    [InlineData("{B}{2}", "search your library", "Gem", "Gem top, library 42, hand 0")]
    [InlineData("{B}{B}{B}", "target player draws", "P1", "aimed P0|P1, their hand 3, their life 17, life 20")]
    [InlineData("{B}{2}{B}{B}", "search your library|target player draws", "P0;Gem", "Gem hand, hand 3, life 17, library 39")]
    public void Insatiable_Avarice_finds_a_card_and_draws_three(string mana, string modes, string aims, string after) =>
        Played("Insatiable Avarice", mana, modes, aims, "top Gem is Sorcery, top Deep is Sorcery", after);

    /// <summary>Takes an action that is wanted whenever it may act; the rest is another's to say.</summary>
    sealed class Acting(IDecisionMaker by, Func<GameState, LegalAction, bool> wants) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseAction action ? DecisionResponse.Choose(Math.Max(0, action.Options.FindIndex(x => wants(state, x)))) : by.Decide(state, decision);
    }

    [Theory]
    [InlineData("untap all", Step.CombatDamage, 4, "1cc2", 16, 0)]
    [InlineData("untap all", Step.Main1, 4, "1c2", 18, 0)]
    [InlineData("untap all", Step.Main2, 4, "1c2", 18, 0)]
    [InlineData("choose target opponent", Step.Main1, 2, "1c2", 18, 1)]
    [InlineData("untap all|choose target opponent", Step.DeclareAttackers, 5, "1cc2", 16, 2)]
    public void Great_Train_Heist_gives_another_combat_and_treasure(string modes, Step when, int lands, string phases, int life, int treasures)
    {
        ObjectId heist = default;
        var game = CardPlay.Start(new Acting(new Say(modes, "", new Do()), (state, x) => state.Step == when && state.Stack.Count == 0 && x is CastSpell cast && cast.Card == heist));
        var mine = Put(game, Creature("Mine"), P0);
        heist = Put(game, "Great Train Heist", zone: Zone.Hand);
        for (var i = 0; i < lands; i++) Put(game, "Mountain");
        var before = game.Log.Count;
        game.PlayTurn(P0);
        Assert.Equal(Zone.Graveyard, In(game, heist));
        Assert.Equal((phases, life, treasures), (string.Concat(game.Log.Skip(before).OfType<StepBegan>().Select(x => x.Step switch { Step.Main1 => "1", Step.BeginCombat => "c", Step.Main2 => "2", _ => "" })), Life(game, P1), On(game, "Treasure")));
        Assert.Equal(when == Step.Main1 || when == Step.CombatDamage || when == Step.DeclareAttackers, Tapped(game, mine));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped));
    }

    [Fact]
    public void Great_Train_Heist_strengthens_my_creatures_for_the_turn()
    {
        var game = Played("Great Train Heist", "{R}{2}", "get +1/+0", "", "Mine 2/2, tapped Other 1/1, their Foe 2/2", "Mine 3/2, Mine +FirstStrike, Other 2/1, Other +FirstStrike, Other tapped, Foe 2/2, Foe -FirstStrike");
        Next(game, P1);
        Shows(game, "Mine 2/2, Mine -FirstStrike");
    }

    // ---- Charms, commands, confluences and the like ----

    [Fact]
    public void Kamahls_Will_wakes_any_number_of_my_lands_for_the_turn()
    {
        var game = Played("Kamahl's Will", "{3}{G}", "until end of turn, any number", "Forest|Swamp", "Forest, tapped Swamp, Island, their Plains, Rock is Artifact", "aimed Forest|Island|Swamp, Forest +Vigilance, Forest +Indestructible, Forest +Haste, Swamp 1/1, Swamp tapped, Island -Haste");
        Assert.Equal(("1/1 Colorless Creature Land Elemental Forest", "Colorless Land Island"), (Looks(game, Id(game, "Forest")), Looks(game, Id(game, "Island"))));
        Next(game, P1);
        Assert.Equal(("Colorless Land Forest", false), (Looks(game, Id(game, "Forest")), Has(game, Id(game, "Forest"), "Indestructible")));
    }

    [Fact]
    public void Kamahls_Will_has_each_of_my_creatures_hit_one_i_dont_control() =>
        Played("Kamahl's Will", "{3}{G}", "choose target creature", "Foe", "Mine 2/2, tapped Other 3/3, their Foe 9/9, their Third 4/4", "aimed Foe|Third, Foe d5, Third d0, Mine d0");

    [Theory]
    [InlineData("return target creature card", "Bear", "Bear hand, hand 1")]
    [InlineData("return two target", "Zed;Ghoul", "Zed hand, Ghoul hand, Bear grave, hand 2")]
    [InlineData("return two target", "Shaper;Ghoul", "Shaper hand, Ghoul hand, hand 2")]
    public void Raise_the_Draugr_returns_one_creature_or_two_that_share_a_type(string modes, string aims, string after) =>
        Played("Raise the Draugr", "{1}{B}", modes, aims, "grave Bear 2/2, grave Ghoul 1/1 Zombie, grave Zed 3/3 Zombie-Wizard, grave Shaper 1/1 Shapeshifter +Changeling, grave Shock, their grave Theirs 1/1 Zombie", after);

    [Fact]
    public void Raise_the_Draugr_cant_return_two_with_no_type_in_common()
    {
        var game = Open("", "Bear");
        Lay(game, "grave Bear 2/2, grave Ghoul 1/1 Zombie, their grave Theirs 1/1 Zombie");
        Buy(game, "Raise the Draugr", "{1}{B}");
        Assert.Empty(Said(game).Offered);
        Shows(game, "Bear hand, Ghoul grave");
    }

    [Theory]
    [InlineData("{G}{G}", "return target permanent")]
    [InlineData("{G}{G}{2}", "entwine")]
    public void Road_of_Return_returns_a_permanent_card(string mana, string modes)
    {
        var game = Played("Road of Return", mana, modes, "Rock", "grave Rock is Artifact, grave Shock, grave Ox 2/2, grave Island, their grave Theirs 1/1", "aimed Island|Ox|Rock, Rock hand, hand 1, Ox grave");
        Assert.Equal(modes == "entwine" ? 2 : 1, game.Log.OfType<ModesChosen>().Single().Modes.Count);
    }

    [Fact]
    public void Reverse_the_Polarity_counters_all_other_spells() =>
        Played("Reverse the Polarity", "{1}{U}{U}", "counter all", "", "Mine 5/5, casts Ox 2/2, casts Trick is Instant, their casts Shock", "Ox grave, Trick grave, Shock grave, Mine d0, Mine 5/5", them: new Do("Mine"));

    [Fact]
    public void Reverse_the_Polarity_switches_power_and_toughness()
    {
        var game = Played("Reverse the Polarity", "{1}{U}{U}", "switch", "", "Mine 1/4, their Foe 3/2", "Mine 4/1, Foe 2/3");
        Next(game, P1);
        Shows(game, "Mine 1/4, Foe 3/2");
    }

    [Fact]
    public void Reverse_the_Polarity_makes_creatures_unblockable_for_the_turn()
    {
        var game = Open("can't be blocked");
        var (mine, foe) = (Lay(game, "Mine 2/2")[0], Lay(game, "their Foe 2/2")[0]);
        Buy(game, "Reverse the Polarity", "{1}{U}{U}");
        var late = Lay(game, "Late 2/2")[0];
        Assert.Equal((false, false), (Stops(game, foe, mine), Stops(game, foe, late)));
        Next(game, P0);
        Assert.True(Stops(game, foe, mine));
    }

    [Fact]
    public void Gandalf_the_Grey_does_each_of_four_things_once()
    {
        var game = Open("tap or untap|3 damage|copy target|on top", me: new Do("Rock|Shock|P1"), says: "untap");
        Lay(game, "tapped Rock is Artifact");
        var gandalf = Buy(game, "Gandalf the Grey", "{3}{U}{R}");
        Cast(game, Creature("Ox"));
        Assert.Empty(Said(game).Offered);
        Cast(game, Card("Trick is Instant"));
        Shows(game, "Rock untapped, their life 20");
        Cast(game, Card("Trick is Sorcery"));
        Shows(game, "their life 17");
        Cast(game, "Shock");
        Shows(game, "their life 13");
        Cast(game, Card("Trick is Instant"));
        Assert.Equal([4, 3, 2], Said(game).Offered.Select(x => x.Split(" / ").Length));
        Assert.Equal(gandalf, game.P0().Library[0]);
    }

    [Theory]
    [InlineData(false, "Foe", "aimed Cheap|Foe, Foe grave")]
    [InlineData(true, "Trick", "aimed Shock|Trick, Trick grave, Mine d2")]
    public void Drown_in_the_Loch_reaches_what_costs_no_more_than_its_controllers_graveyard(bool spell, string aims, string after) =>
        Played("Drown in the Loch", "{U}{B}", spell ? "counter target spell" : "destroy target creature", aims, "Mine 5/5, their Foe 2/2, their Cheap 1/1 Bear green {G}, their Dear 3/3 Bear green {2}{G}, 2 their grave Opt, "
            + (spell ? "grave Opt, grave Opt, casts Trick is Instant, casts Dearer is Instant {3}, their casts Shock" : "grave Opt"), after, them: new Do("Mine"));

    [Fact]
    public void Captive_Audience_works_on_the_opponent_it_enters_under()
    {
        var game = Open(theirModes: "discard|five 2/2|becomes 4");
        Lay(game, "3 their hand Junk is Sorcery, hand Own is Sorcery");
        var it = Buy(game, "Captive Audience", "{5}{B}{R}");
        Assert.Equal((P1, P0), (game.State.Object(it).Controller, game.State.Object(it).Owner));
        Next(game, P0, Step.Upkeep);
        Assert.Empty(Said(game, P1).Offered);
        Next(game, P1, Step.Upkeep);
        Shows(game, "their hand 0, hand 1, tokens 0");
        Next(game, P1, Step.Upkeep);
        Assert.Equal((5, 0), (Tokens(game).Count(x => Looks(game, x.Id) == "2/2 Black Creature Zombie"), Tokens(game, P1).Count));
        Next(game, P1, Step.Upkeep);
        Shows(game, "their life 4, life 20");
        Next(game, P1, Step.Upkeep);
        Shows(game, "their life 4, tokens 5, their tokens 0");
        Assert.Equal([3, 2], Said(game, P1).Offered.Select(x => x.Split(" / ").Length));
    }

    [Theory]
    [InlineData("creates a treasure|sacrifices a creature|plus 2", 1, "Foe grave, Mine grave", 5)]
    [InlineData("creates a treasure", 1, "Foe field, Mine field", 3)]
    [InlineData("no mode", 0, "Foe field, Mine field", 3)]
    public void Rankle_and_Torbran_does_any_number_of_three_things_for_combat_damage(string modes, int treasures, string after, int spike)
    {
        var game = Open(modes, me: new Do("Mine|P1"));
        var it = Buy(game, "Rankle and Torbran", "{1}{B}{B}{R}{R}");
        Assert.Equal((true, true, true), (Has(game, it, "Flying"), Has(game, it, "FirstStrike"), Has(game, it, "Haste")));
        Lay(game, "Mine 2/2, their Foe 2/2");
        Fight(game, [it]);
        Shows(game, "their life 17, " + after);
        Assert.Equal((treasures, treasures), (On(game, "Treasure"), On(game, "Treasure", P1)));
        Combat(game, Step.Main2, []);
        Cast(game, "Lava Spike");
        Assert.Equal(17 - spike, Life(game, P1));
        Next(game, P0);
        Cast(game, "Lava Spike");
        Assert.Equal(14 - spike, Life(game, P1));
    }

    [Theory]
    [InlineData("an opponent controls", "Foe", "2/2 Blue Creature Bird Coward")]
    [InlineData("target creature you control", "Mine", "4/4 Blue Creature Bird Hero")]
    public void Ember_Island_Production_copies_a_legend_as_an_actor(string modes, string aims, string looks)
    {
        var game = Open(modes, aims);
        foreach (var (name, who) in new[] { ("Mine", P0), ("Foe", P1) })
            Put(game, Card($"{name} 5/6 Bird blue") with { Supertypes = ["Legendary"], Keywords = ["Flying"] }, who);
        Buy(game, "Ember Island Production", "{3}{U}{U}");
        var token = Assert.Single(Tokens(game));
        Assert.Equal((aims, aims, looks, true, false), (Said(game).Seen[0], token.Card.Name, Looks(game, token.Id), Has(game, token.Id, "Flying"), Now(game, token.Id).Supertypes.Contains("Legendary")));
        Shows(game, "Mine field, Foe field");
    }

    [Fact]
    public void Judith_Carnage_Connoisseur_makes_an_imp_or_a_deadly_spell()
    {
        var game = Open("create a 2/2|deathtouch", me: new Do("Foe"));
        Lay(game, "their Foe 9/9");
        Buy(game, "Judith, Carnage Connoisseur", "{3}{B}{R}");
        Cast(game, Creature("Ox"));
        Assert.Empty(Tokens(game));
        Cast(game, Card("Trick is Instant"));
        Assert.Equal("2/2 Red Creature Imp", Token(game));
        Cast(game, "Shock");
        Shows(game, "Foe grave, life 22, their life 20");
        Dies(game, Tokens(game)[0].Id);
        Shows(game, "their life 18, life 22");
    }

    [Fact]
    public void Tetsuo_Imperial_Champion_deals_the_greatest_mana_value_of_his_equipment()
    {
        var game = Open("damage equal", "Foe");
        Lay(game, "their Foe 9/9");
        var tetsuo = Buy(game, "Tetsuo, Imperial Champion", "{U}{B}{R}");
        game.Emit(new SummoningSicknessCleared(P0));
        Lay(game, "Other 1/1, worn Argentum Armor");
        Fight(game, [tetsuo]);
        Shows(game, "Foe d0, their life 17");
        foreach (var gear in new[] { "Bonesplitter", "Vulshok Morningstar" }) game.Emit(new Attached(Put(game, gear), tetsuo));
        game.Emit(new Untapped(tetsuo));
        Fight(game, [tetsuo]);
        Shows(game, "Foe d2");
    }

    [Theory]
    [InlineData("Shock", true)]
    [InlineData("Lightning Helix", true)]
    [InlineData("Volcanic Hammer", false)]
    public void Tetsuo_Imperial_Champion_casts_a_spell_no_dearer_than_his_equipment(string spell, bool cast)
    {
        var game = Open("you may cast", me: new Do(spell + "|P1"));
        var tetsuo = Put(game, "Tetsuo, Imperial Champion");
        game.Emit(new Attached(Put(game, spell == "Volcanic Hammer" ? "Bonesplitter" : "Vulshok Morningstar"), tetsuo));
        var card = Put(game, spell, zone: Zone.Hand);
        Combat(game, Step.BeginCombat, [tetsuo]);
        Combat(game, Step.DeclareAttackers, [tetsuo]);
        Assert.Equal(cast ? Zone.Graveyard : Zone.Hand, In(game, card));
    }

    [Theory]
    [InlineData("khans", 2, false)]
    [InlineData("dragons", 0, true)]
    public void Citadel_Siege_grows_mine_or_taps_theirs_each_combat(string says, int counters, bool tapped)
    {
        var game = Open(says: says);
        Lay(game, "Mine 2/2, their Foe 2/2");
        Buy(game, "Citadel Siege", "{2}{W}{W}");
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((counters, 0, false, false), (Counters(game, Id(game, "Mine")), Counters(game, Id(game, "Foe")), Tapped(game, Id(game, "Foe")), Tapped(game, Id(game, "Mine"))));
        Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((counters, tapped, false), (Counters(game, Id(game, "Mine")), Tapped(game, Id(game, "Foe")), Tapped(game, Id(game, "Mine"))));
    }

    [Theory]
    [InlineData("destroy another", "Foe", "aimed Foe|Mine|Walker, Foe grave, their hand 1, hand 0")]
    [InlineData("destroy another", "Walker", "Walker grave, Foe field, their hand 1")]
    [InlineData("counter target", "Shock", "Shock grave, Mine d0, Foe field, their hand 1, hand 0")]
    [InlineData("no mode", "", "Foe field, Mine d2, their hand 0")]
    public void Ertai_Resurrected_counters_or_destroys_and_its_controller_draws(string modes, string aims, string after) =>
        Played("Ertai Resurrected", "{2}{U}{B}", modes, aims, "Mine 5/5, their Foe 2/2, their Walker is Planeswalker, their casts Shock", after + ", Ertai Resurrected +Flash", them: new Do("Mine"));

    [Theory]
    [InlineData("counter target sorcery", "Spike", "aimed Spike, Spike grave, Foe field")]
    [InlineData("power 2 or less", "Foe", "aimed Foe|Mine, Foe grave, Big field")]
    [InlineData("top three cards", "P1;Gem", "Gem top, Junk grave, Dross grave, their library 42, their graveyard 2, Deep library")]
    public void Dimir_Charm_counters_destroys_or_sorts_three_cards(string modes, string aims, string after) =>
        Played("Dimir Charm", "{U}{B}", modes, aims, "Mine 2/2, their Foe 2/9, their Big 3/1, their top Deep is Sorcery, their top Junk is Sorcery, their top Gem is Sorcery, their top Dross is Sorcery, casts Spike is Sorcery, casts Trick is Instant", after);

    [Theory]
    [InlineData("with no counters", "Foe", "aimed Foe, Foe grave, Grown field")]
    [InlineData("remove up to three", "Grown", "Grown x1, Grown field, Foe field")]
    public void Heartless_Act_destroys_a_creature_without_counters_or_takes_three(string modes, string aims, string after) =>
        Played("Heartless Act", "{1}{B}", modes, aims, "their Foe 2/2, their grown grown grown grown Grown 2/2", after);

    [Theory]
    [InlineData("draws two", "P0", "hand 3, their hand 3")]
    [InlineData("discards two", "P1", "hand 1, their hand 1, Gem hand, Junk grave, Dross grave")]
    public void Consult_the_Necrosages_has_a_player_draw_or_discard_two(string modes, string aims, string after)
    {
        var game = Open(modes, aims, theirAims: "Junk|Dross");
        Lay(game, "hand Own is Sorcery, their hand Junk is Sorcery, their hand Gem is Sorcery, their hand Dross is Sorcery");
        Buy(game, "Consult the Necrosages", "{1}{U}{B}");
        Shows(game, "aimed P0|P1, " + after);
    }

    [Theory]
    [InlineData("exile target", "Foe", "aimed Foe, Foe exile, hand 0")]
    [InlineData("draw two", "", "hand 2, life 18, Foe field")]
    [InlineData("distribute two", "Mine|Other", "Mine x1, Other x1, Foe x0")]
    [InlineData("distribute two", "Mine", "Mine x2, Other x0, Foe x0")]
    public void Abzan_Charm_exiles_draws_or_gives_two_counters(string modes, string aims, string after) =>
        Played("Abzan Charm", "{W}{B}{G}", modes, aims, "Mine 2/2, Other 1/1, their Foe 3/3", after);

    [Theory]
    [InlineData("tap target", false, true, false)]
    [InlineData("doesn't untap", true, true, true)]
    [InlineData("no mode", true, true, false)]
    public void Dreamshackle_Geist_taps_a_creature_or_keeps_it_tapped(string modes, bool before, bool after, bool stays)
    {
        var game = Open(modes, modes == "no mode" ? "" : "Foe");
        var foe = Lay(game, before ? "their tapped Foe 2/2" : "their Foe 2/2")[0];
        Assert.True(Has(game, Buy(game, "Dreamshackle Geist", "{1}{U}{U}"), "Flying"));
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(after, Tapped(game, foe));
        Untaps(game, P1);
        Assert.Equal(stays, Tapped(game, foe));
        Combat(game, Step.BeginCombat, []);
        Untaps(game, P1);
        Assert.False(Tapped(game, foe));
    }

    [Theory]
    [InlineData("on target permanent", 4, 6, 3)]
    [InlineData("you have", 2, 3, 6)]
    public void Aetheric_Amplifier_doubles_each_kind_of_counter(string modes, int grown, int charge, int energy)
    {
        var game = Open(modes, "Cog");
        var it = Buy(game, "Aetheric Amplifier", "{3}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        var cog = Lay(game, "grown grown Cog is Artifact, grown Other 1/1")[0];
        Count(game, cog, "charge", 3);
        game.Emit(new EnergyChanged(P0, 3));
        game.Emit(new PlayerCountersChanged(P0, "experience", 1));
        OnlyAsASorcery(game, it, "{4}", "choose");
        Pay(game, it, "{4}{T}", "choose");
        Assert.Equal((grown, charge, energy, 1), (Counters(game, cog), Counters(game, cog, "charge"), game.P0().Energy, Counters(game, Id(game, "Other"))));
        Assert.Equal(energy / 3, game.P0().CountersOf("experience"));
    }

    [Theory]
    [InlineData("exile target", "Wide", "aimed Tall|Tiny|Wide, Wide exile")]
    [InlineData("counter target sorcery", "Spike", "aimed Spike, Spike grave, Wide field")]
    [InlineData("create a 1/1", "", "tokens 1, Wide field")]
    public void Warping_Wail_exiles_counters_or_makes_a_scion(string modes, string aims, string after)
    {
        var game = Open(modes, aims);
        Lay(game, "their Wide 1/5, their Tall 5/1, Tiny 1/1, their Foe 2/2, casts Spike is Sorcery, casts Trick is Instant");
        Assert.False(Castable(game, Put(game, "Warping Wail", zone: Zone.Hand), "{G}{G}"));
        Buy(game, "Warping Wail", "{2}");
        Shows(game, after);
        if (aims != "") return;
        Assert.Equal("1/1 Colorless Creature Eldrazi Scion", Token(game));
        Pool(game, "");
        game.Take(Abilities(game, Tokens(game)[0].Id).Single(), P0);
        Assert.Equal((0, 1), (Tokens(game).Count, game.P0().Pool.Total));
    }

    [Fact]
    public void Verdant_Command_makes_two_tapped_squirrels_and_exiles_a_card()
    {
        var game = Played("Verdant Command", "{1}{G}", "squirrel|exile target card", "P1;Dead", "their grave Dead 1/1, grave Shock, Mine 2/2", "aimed P0|P1, Dead exile, Shock grave, their tokens 2, tokens 0");
        Assert.Equal("Dead|Shock", Said(game).Seen[1]);
        Assert.All(Tokens(game, P1), x => Assert.Equal(("1/1 Green Creature Squirrel", true), (Looks(game, x.Id), x.Tapped)));
    }

    [Fact]
    public void Verdant_Command_counters_a_loyalty_ability_and_gives_life()
    {
        var game = Open("counter target loyalty|gains 3", "Ajani Goldmane!;P1");
        var ajani = Put(game, "Ajani Goldmane");
        Loyal(game, ajani, 1, settle: false);
        Buy(game, "Verdant Command", "{1}{G}");
        Shows(game, "life 20, their life 23");
        Assert.Equal(5, Loyalty(game, ajani));
    }

    [Theory]
    [InlineData("power 4 or greater", "Big", "Foe")]
    [InlineData("power 3 or less", "Foe", "Big")]
    public void Mob_Rule_borrows_the_strong_or_the_weak(string modes, string taken, string left)
    {
        var game = Played("Mob Rule", "{4}{R}{R}", modes, "", "their tapped Foe 3/3, their tapped Big 4/4, their tapped Rock is Artifact", $"{taken} mine, {taken} untapped, {taken} +Haste, {left} theirs, {left} tapped, {left} -Haste, Rock theirs");
        Next(game, P1);
        Shows(game, $"{taken} theirs, {taken} -Haste");
    }

    [Fact]
    public void Demonic_Pact_gives_three_gifts_and_then_loses_the_game()
    {
        var game = Open("4 damage|discards two|draw two", "P1", theirAims: "Junk|Dross");
        Lay(game, "their hand Junk is Sorcery, their hand Gem is Sorcery, their hand Dross is Sorcery");
        Buy(game, "Demonic Pact", "{2}{B}{B}");
        Next(game, P1, Step.Upkeep);
        Assert.Empty(Said(game).Offered);
        Next(game, P0, Step.Upkeep);
        Shows(game, "their life 16, life 24");
        Next(game, P0, Step.Upkeep);
        Shows(game, "Gem hand, their hand 1, hand 0");
        Next(game, P0, Step.Upkeep);
        Shows(game, "hand 2, life 24");
        Assert.False(game.P0().Lost);
        Next(game, P0, Step.Upkeep);
        Assert.Equal((true, false, P1), (game.P0().Lost, game.P1().Lost, game.State.Winner));
    }

    [Fact]
    public void Demonic_Pact_may_end_it_at_once()
    {
        var game = Open("you lose the game");
        Put(game, "Demonic Pact");
        Next(game, P0, Step.Upkeep);
        Assert.True(game.P0().Lost);
    }

    [Fact]
    public void Maestros_Confluence_returns_shrinks_and_goads()
    {
        var game = Played("Maestros Confluence", "{3}{U}{B}{R}", "monocolored|-3/-3|goad", "Shock;Foe;P1", "their Foe 4/4, their Small 1/1, Mine 2/2, grave Shock, grave Electrolyze, grave Ox 2/2, their grave Opt", "aimed Shock, Shock hand, Foe 1/1, Small 1/1, Mine 2/2");
        Untaps(game, P1);
        Fight(game, []);
        Shows(game, "Foe tapped, Small tapped, life 15");
        Next(game, P0);
        Untaps(game, P1);
        Fight(game, []);
        Shows(game, "Foe untapped, Small untapped, life 15");
    }

    [Fact]
    public void Maestros_Confluence_may_shrink_three_times() =>
        Played("Maestros Confluence", "{3}{U}{B}{R}", "-3/-3|-3/-3|-3/-3", "Foe;Other;Foe", "their Foe 6/6, their Other 4/4, their Third 2/2", "Foe grave, Other 1/1, Third 2/2");

    [Theory]
    [InlineData("Junk is Sorcery", 1)]
    [InlineData("Island", 0)]
    public void Obscura_Confluence_strips_connives_and_returns(string hand, int grown)
    {
        var game = Open("loses all abilities|connives|returns a creature", $"Foe;Mine;P1;{hand.Split(' ')[0]}", theirAims: "Dead");
        Lay(game, "Mine 2/2, their Foe 5/5 +Flying, their grave Dead 1/1, their grave Gone 1/1, their grave Shock, hand " + hand);
        Buy(game, "Obscura Confluence", "{1}{W}{U}{B}");
        Shows(game, $"Foe 1/1, Foe -Flying, Mine x{grown}, {hand.Split(' ')[0]} grave, hand 1, Dead hand, Gone grave, their hand 1");
        Assert.Equal("Dead|Gone", Said(game, P1).Seen[0]);
        Next(game, P1);
        Shows(game, "Foe 5/5, Foe +Flying");
    }

    [Theory]
    [InlineData("you gain", 23, 20)]
    [InlineData("each opponent loses", 20, 17)]
    public void Skemfar_Shadowsage_counts_the_most_of_one_type(string modes, int life, int theirs)
    {
        var game = Open(modes);
        Lay(game, "One 1/1 Elf-Warrior, Two 1/1 Elf, Three 1/1 Cleric, Four 1/1 Bear, their Foe 1/1 Elf");
        Buy(game, "Skemfar Shadowsage", "{3}{B}");
        Assert.Equal((life, theirs), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Sapphire_Charm_has_an_opponents_creature_phase_out()
    {
        var game = Played("Sapphire Charm", "{U}", "phases out", "Foe", "Mine 2/2, their tapped Foe 2/2, their Other 2/2", "aimed Foe|Other, Foe phased, Mine field, Other field");
        Untaps(game, P0);
        Shows(game, "Foe phased");
        Untaps(game, P1);
        Assert.Equal((false, false), (game.State.Object(Id(game, "Foe")).PhasedOut, Tapped(game, Id(game, "Foe"))));
    }

    [Fact]
    public void Sapphire_Charm_draws_at_the_next_upkeep_or_gives_flying()
    {
        var game = Played("Sapphire Charm", "{U}", "draws a card", "P1", "Mine 2/2", "their hand 0");
        Next(game, P1, Step.Upkeep);
        Shows(game, "their hand 1, hand 0");
        Next(game, P0, Step.Upkeep);
        Shows(game, "their hand 1");
        Next(Played("Sapphire Charm", "{U}", "gains flying", "Mine", "Mine 2/2", "Mine +Flying"), P1);
    }

    [Fact]
    public void Brokers_Confluence_proliferates_and_has_creatures_phase_out()
    {
        var game = Played("Brokers Confluence", "{2}{G}{W}{U}", "proliferate|phases out|phases out", "Mine;Foe;Grown", "Mine 2/2, their Foe 2/2, grown Grown 1/1, their Other 2/2", "aimed Foe|Grown|Mine|Other, Mine phased, Foe phased, Grown x2, Other field");
        Untaps(game, P1);
        Assert.Equal((true, false), (game.State.Object(Id(game, "Mine")).PhasedOut, game.State.Object(Id(game, "Foe")).PhasedOut));
        Untaps(game, P0);
        Assert.False(game.State.Object(Id(game, "Mine")).PhasedOut);
    }

    [Fact]
    public void Brokers_Confluence_counters_abilities()
    {
        var game = Open("counter target activated|counter target activated|proliferate", "Prodigal Pyromancer!;Ajani Goldmane!;-", them: new Do("P0"));
        Lay(game, "their Prodigal Pyromancer");
        Loyal(game, Put(game, "Ajani Goldmane"), 1, settle: false);
        game.Take(Abilities(game, Id(game, "Prodigal Pyromancer"), P1).Single(), P1);
        Buy(game, "Brokers Confluence", "{2}{G}{W}{U}");
        Shows(game, "life 20");
    }

    static string Looked(Game game, PlayerId who, bool surveil = false) =>
        string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == who).Select(x => x.Top.Count + x.Bottom.Count));

    [Theory]
    [InlineData(0, "", 0, 0, "")]
    [InlineData(1, "scries 3", 0, 0, "3")]
    [InlineData(2, "three +1/+1 counters on bumi|earthbend", 3, 3, "")]
    [InlineData(4, "three +1/+1 counters on bumi|scries 3|earthbend", 3, 3, "3")]
    [InlineData(2, "no mode", 0, 0, "")]
    public void Bumi_King_of_Three_Trials_does_as_many_things_as_there_are_lessons(int lessons, string modes, int grown, int bent, string scried)
    {
        var game = Open(modes, modes.Contains("scries") ? "P1;Land" : "Land");
        Lay(game, "Land is Land {0}, their Other is Land {0}, grave Shock");
        for (var i = 0; i < 4; i++) Put(game, Card("Lesson is Sorcery") with { Subtypes = i < lessons ? ["Lesson"] : [] }, i < lessons ? P0 : P1, Zone.Graveyard);
        var bumi = Buy(game, "Bumi, King of Three Trials", "{5}{G}");
        Assert.Equal((grown, bent, scried), (Counters(game, bumi), Counters(game, Id(game, "Land")), Looked(game, P1)));
    }

    [Fact]
    public void Bumi_King_of_Three_Trials_bends_a_land_that_comes_back()
    {
        var game = Open("earthbend", "Land");
        Lay(game, "Land is Land {0}, their Other is Land {0}");
        Put(game, Card("Lesson is Sorcery") with { Subtypes = ["Lesson"] }, P0, Zone.Graveyard);
        Buy(game, "Bumi, King of Three Trials", "{5}{G}");
        Assert.Equal(("aimed Land", "3/3 Colorless Creature Land"), (AsItIs(game, "aimed Land"), Looks(game, Id(game, "Land"))));
        Shows(game, "Land +Haste");
        Next(game, P1);
        Shows(game, "Land 3/3");
        Dies(game, Id(game, "Land"));
        Shows(game, "Land field, Land tapped, Land x0, Land -Haste");
    }

    [Theory]
    [InlineData("4 damage|2 damage", "P1", "their life 16, life 20, Mine d2, Foe d2, Den field, hand 1, their hand 3")]
    [InlineData("destroy target nonbasic|each player discards", "Den", "aimed Den|Own, their life 20, Den grave, Foe d0, Junk grave, Dross grave, hand 1, their hand 3, their graveyard 4, graveyard 2")]
    [InlineData("4 damage|each player discards", "Walker", "aimed P0|P1|Walker, Walker L5, their life 20, Den field, Junk grave")]
    public void Incendiary_Command_does_two_of_four(string modes, string aims, string after) =>
        Played("Incendiary Command", "{3}{R}{R}", modes, aims, "Mine 5/5, their Foe 5/5, their Den is Land {0}, Own is Land {0}, their Swamp, their Walker is Planeswalker, hand Junk is Sorcery, 3 their hand Dross is Sorcery", after);

    [Theory]
    [InlineData("sacrifices an enchantment|+1/+1 counter", "P1;Mine", "Shrine field, Fane grave, Mine x1, Mine d0")]
    [InlineData("sacrifices an enchantment|fights", "P0;Mine;Foe", "Own grave, Fane field, Mine d3, Foe d2")]
    [InlineData("+1/+1 counter|fights", "Mine;Mine;Foe", "Fane field, Mine x1, Mine d3, Foe d3")]
    public void Dromokas_Command_does_two_of_four(string modes, string aims, string after) =>
        Played("Dromoka's Command", "{G}{W}", modes, aims, "Mine 2/5, their Foe 3/5, their Shrine is Enchantment, their Fane is Enchantment, Own is Enchantment", after, them: new Do("Fane"));

    [Fact]
    public void Dromokas_Command_prevents_what_a_spell_would_deal_this_turn()
    {
        var game = Open("prevent all damage|+1/+1 counter", "Shock;Mine", them: new Do("Mine"));
        Lay(game, "Mine 2/5, their casts Lightning Helix, their casts Shock");
        Buy(game, "Dromoka's Command", "{G}{W}", settle: false);
        Settle(game);
        Shows(game, "aimed Lightning Helix|Shock, Mine x1, Mine d3, their life 23");
    }

    [Theory]
    [InlineData("loses x life|gets -x/-x", "P1;Foe", "their life 18, Foe 3/3, Two grave, Foe -Fear")]
    [InlineData("return target creature card|fear", "Two;Mine", "aimed One|Two, Two field, Mine +Fear, Foe 5/5")]
    [InlineData("loses x life|fear", "P0;Mine", "life 18, their life 20, Mine +Fear, Foe -Fear")]
    public void Profane_Command_does_two_of_four_for_x(string modes, string aims, string after)
    {
        var game = Open(modes, aims, me: new Do(number: 2));
        Lay(game, "Mine 2/2, their Foe 5/5, grave One 1/1 Bear green {G}, grave Two 2/2, grave Three 3/3 Bear green {2}{G}, their grave Theirs 1/1");
        Buy(game, "Profane Command", "{2}{B}{B}");
        Shows(game, after);
        Next(game, P1);
        Shows(game, "Foe 5/5, Mine -Fear");
    }

    [Theory]
    [InlineData("+1/+1 counters|destroy each", "Mine", "Mine 4/4, Mine x2, Mine +Lifelink, Foe grave, Big field, Twin field")]
    [InlineData("+1/+1 counters|destroy each", "-", "Mine grave, Foe grave, Big field, Mine x0")]
    [InlineData("return up to two|each opponent sacrifices", "Old|Older", "Old hand, Older hand, hand 2, Foe field, Big field, Twin grave, Mine field, Huge field")]
    [InlineData("return up to two|destroy each", "Old", "Old hand, Older grave, hand 1, Foe grave, Mine grave, Big field")]
    public void Gixs_Command_does_two_of_four(string modes, string aims, string after) =>
        Played("Gix's Command", "{3}{B}{B}", modes, aims, "Mine 2/2, Huge 9/9, their Foe 2/2, their Big 4/4, their Twin 4/1, grave Old 1/1, grave Older 1/1, grave Shock, their grave Theirs 1/1", after, them: new Do("Twin"));

    [Fact]
    public void Umezawas_Jitte_charges_on_combat_damage_and_spends_the_counters()
    {
        var game = Open("equipped creature gets|target creature gets|gain 2", "Mine;Foe");
        var (mine, foe) = (Lay(game, "Mine 2/2")[0], Lay(game, "their Foe 1/3")[0]);
        var jitte = Buy(game, "Umezawa's Jitte", "{2}");
        Assert.DoesNotContain(Abilities(game, jitte), x => x.Text.Contains("charge"));
        Pay(game, jitte, "{2}", "equip");
        Assert.Equal(mine, game.State.Object(jitte).AttachedTo);
        Fight(game, [mine], (foe, mine));
        Assert.Equal(2, Counters(game, jitte, "charge"));
        void Spend() { game.Take(Abilities(game, jitte).First(x => x.Text.Contains("charge")), P0); Settle(game); }
        Spend();
        Shows(game, "Mine 4/4, Foe 1/3");
        Spend();
        Shows(game, "Foe grave, Mine 4/4");
        Assert.Equal(0, Counters(game, jitte, "charge"));
        game.Emit(new Untapped(mine));
        Fight(game, [mine]);
        Spend();
        Shows(game, "life 22, their life 16");
        Assert.Equal(1, Counters(game, jitte, "charge"));
        Next(game, P1);
        Shows(game, "Mine 2/2");
    }

    [Theory]
    [InlineData(0, "Cog x1, Mine x0, Relic x0, hand 0, tokens 0, their life 15")]
    [InlineData(1, "Cog x0, hand 2, tokens 0, their life 16")]
    [InlineData(2, "Cog x0, hand 0, tokens 1, their life 16")]
    [InlineData(3, "Cog x0, hand 0, tokens 0, their life 12, life 20")]
    public void Cult_of_Skaro_does_one_of_four_at_random(int which, string after)
    {
        var game = Open();
        Put(game, Creature("Cog") with { Types = ["Artifact", "Creature"] }, P0);
        Lay(game, "Mine 2/2, Relic is Artifact");
        var cult = Buy(game, "Cult of Skaro", "{1}{U}{B}{R}");
        game.Emit(new SummoningSicknessCleared(P0));
        while (game.Rng.Copy().Next(4) != which) game.Rng.Next();
        Fight(game, [cult]);
        Shows(game, after);
        Assert.Equal(which == 0 ? 1 : 0, Counters(game, cult));
        if (which == 2) Assert.Equal(("3/3 Black Artifact Creature Dalek", true), (Token(game), Has(game, Tokens(game)[0].Id, "Menace")));
    }

    [Theory]
    [InlineData("destroy target creature", "Foe", true, "aimed Foe|Mine|Rune-Brand Juggler, Foe grave, Mine x0, Mine +Menace")]
    [InlineData("put a +1/+1 counter", "Mine", true, "aimed Mine, Mine x1, Mine -Menace, Foe field")]
    [InlineData("put a +1/+1 counter", "Mine", false, "Mine x1, Mine +Menace, Foe field")]
    [InlineData("destroy target creature|put a +1/+1 counter", "Foe;Mine", true, "Foe grave, Mine x1, Mine -Menace")]
    public void Deadly_Complication_destroys_a_creature_or_clears_a_suspect(string modes, string aims, bool clears, string after)
    {
        var game = Open(modes, "Mine;" + aims, me: new Do(yes: clears));
        Lay(game, "Mine 2/2, their Foe 2/2");
        Cast(game, "Rune-Brand Juggler");
        Shows(game, "Mine +Menace");
        Said(game).Seen.Clear();
        Buy(game, "Deadly Complication", "{1}{B}{R}");
        Shows(game, after);
    }

    [Theory]
    [InlineData("Ox|Gem", "Ox field, Gem field, Elk library, Land library, Spell library, library 46, Deep library")]
    [InlineData("-", "Ox library, Gem library, library 48")]
    public void Ao_the_Dawn_Sky_looks_at_seven_for_four_mana_of_permanents(string aims, string after)
    {
        var game = Open("top seven", aims);
        var ao = Buy(game, "Ao, the Dawn Sky", "{3}{W}{W}");
        Assert.Equal((true, true), (Has(game, ao, "Flying"), Has(game, ao, "Vigilance")));
        Lay(game, "top Deep 1/1, top Elk 3/3 Bear green {2}{G}, top Ox 2/2, top Gem is Artifact, top Land is Land {0}, top Spell is Sorcery, top 2 Five 5/5 Bear green {4}{G}");
        Dies(game, ao);
        Shows(game, after);
        Assert.Equal(Id(game, "Deep"), game.P0().Library[0]);
    }

    [Fact]
    public void Ao_the_Dawn_Sky_strengthens_creatures_and_vehicles()
    {
        var game = Open("+1/+1 counters");
        Lay(game, "Mine 2/2, Rock is Artifact, their Foe 2/2");
        Put(game, Card("Cart is Artifact") with { Subtypes = ["Vehicle"] }, P0);
        Dies(game, Put(game, "Ao, the Dawn Sky"));
        Shows(game, "Mine x2, Cart x2, Rock x0, Foe x0");
    }

    [Theory]
    [InlineData("five charge", "Ship")]
    [InlineData("five charge", "World")]
    [InlineData("destroy target", "Relic")]
    public void Drill_Too_Deep_charges_a_spacecraft_or_planet_or_breaks_an_artifact(string modes, string aims)
    {
        var game = Open(modes, aims);
        Lay(game, "their Relic is Artifact");
        foreach (var (name, type, who) in new[] { ("Ship", "Artifact-Spacecraft", P0), ("World", "Land-Planet", P0), ("Theirs", "Artifact-Spacecraft", P1) })
            Put(game, Card($"{name} is {type.Split('-')[0]}") with { Subtypes = [type.Split('-')[1]] }, who);
        Buy(game, "Drill Too Deep", "{1}{R}");
        Shows(game, aims == "Relic" ? "aimed Relic|Ship|Theirs, Relic grave, Ship field" : "aimed Ship|World, Relic field");
        Assert.Equal((aims == "Ship" ? 5 : 0, aims == "World" ? 5 : 0), (Counters(game, Id(game, "Ship"), "charge"), Counters(game, Id(game, "World"), "charge")));
    }

    [Theory]
    [InlineData("remove two", 2, 1, 0)]
    [InlineData("put two", 6, 5, 0)]
    public void Dust_of_Moments_moves_time_for_permanents_and_suspended_cards(string modes, int suspended, int mine, int bare)
    {
        var game = Open(modes);
        Lay(game, "Mine 2/2, their Foe 2/2, Bare 2/2, exiled Gone 2/2");
        var oddity = Put(game, "Veiling Oddity", zone: Zone.Hand);
        Pool(game, "{1}{U}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == oddity && Game.AlternativeName(x.Alternative) == "suspend"), P0);
        foreach (var name in new[] { "Mine", "Foe", "Gone" }) Count(game, Id(game, name), "time", 3);
        Buy(game, "Dust of Moments", "{2}{W}");
        Assert.Equal((suspended, mine, mine, bare, 3), (Counters(game, oddity, "time"), Counters(game, Id(game, "Mine"), "time"), Counters(game, Id(game, "Foe"), "time"), Counters(game, Id(game, "Bare"), "time"), Counters(game, Id(game, "Gone"), "time")));
    }

    [Theory]
    [InlineData("{1}{W}", "gains 4 life", "P1", "aimed P0|P1, their life 24, life 20")]
    [InlineData("{1}{W}", "untap up to two", "Mine|Foe", "Mine untapped, Foe untapped, Third tapped")]
    [InlineData("{1}{W}{2}", "gains 4 life|untap up to two", "P0;Foe", "life 24, Foe untapped, Mine tapped")]
    public void Blessed_Alliance_gives_life_and_untaps_for_escalating_mana(string mana, string modes, string aims, string after) =>
        Played("Blessed Alliance", mana, modes, aims, "tapped Mine 2/2, their tapped Foe 2/2, their tapped Third 2/2", after);

    [Fact]
    public void Blessed_Alliance_has_an_opponent_sacrifice_an_attacker()
    {
        var game = Open("gains 4 life|untap up to two|sacrifices an attacking", "P0;Small;P1", theirAims: "Small");
        Lay(game, "Mine 2/2, their Big 5/5, their Small 1/1, their Home 1/1");
        Next(game, P1);
        ObjectId[] army = [Id(game, "Big"), Id(game, "Small")];
        Combat(game, Step.BeginCombat, army);
        Combat(game, Step.DeclareAttackers, army);
        Buy(game, "Blessed Alliance", "{1}{W}{2}{2}");
        Assert.Equal("Big|Small", Said(game, P1).Seen[0]);
        Shows(game, "Small grave, Big field, Home field, life 24");
    }

    [Theory]
    [InlineData("reveals their hand", "P1;Shrine", "Shrine grave, their hand 4, Fane field")]
    [InlineData("reveals their hand", "P1", "Shrine hand, their hand 5")]
    [InlineData("sacrifices an enchantment", "P1", "Fane grave, Other field, Own field, Foe field, their hand 5")]
    public void Extract_the_Truth_takes_a_card_or_an_enchantment(string modes, string aims, string after)
    {
        var game = Played("Extract the Truth", "{1}{B}", modes, aims, "their hand Ox 2/2, their hand Shrine is Enchantment, their hand Walker is Planeswalker, their hand Rock is Artifact, their hand Junk is Sorcery, their Fane is Enchantment, their Other is Enchantment, Own is Enchantment, their Foe 2/2", after, me: new Do(yes: !after.StartsWith("Shrine hand")), them: new Do("Fane"));
        if (aims.EndsWith("Shrine")) Assert.Equal("Ox|Shrine|Walker", Said(game).Seen[1]);
    }

    [Theory]
    [InlineData("Azure")]
    [InlineData("Sable")]
    public void Display_of_Dominance_destroys_a_blue_or_black_noncreature(string aims)
    {
        var game = Open("destroy target", aims);
        Lay(game, "Azure is Artifact {U}, their Sable is Enchantment {B}, their Jade is Artifact {G}, their Rock is Artifact, their Foe 2/2 Bear blue");
        Buy(game, "Display of Dominance", "{1}{G}");
        Shows(game, $"aimed Azure|Sable, {aims} grave, Jade field");
    }

    [Fact]
    public void Display_of_Dominance_shields_my_permanents_from_their_blue_and_black_spells()
    {
        var game = Open("permanents you control", "Mine", them: new Do("Late|Mine"));
        Lay(game, "Mine 5/5");
        bool Mark(string spell, PlayerId who)
        {
            var card = Put(game, spell, who, Zone.Hand);
            Mana(game, who: who);
            game.Emit(new PriorityGiven(who));
            return game.LegalActions(who).OfType<CastSpell>().Any(x => x.Card == card);
        }
        Assert.Equal((true, true), (Mark("Unsummon", P1), Mark("Murder", P1)));
        Buy(game, "Display of Dominance", "{1}{G}");
        Lay(game, "Late 5/5");
        Assert.Equal((false, false, true, true), (Mark("Unsummon", P1), Mark("Murder", P1), Mark("Shock", P1), Mark("Unsummon", P0)));
        Next(game, P1);
        Assert.True(Mark("Murder", P1));
    }

    [Theory]
    [InlineData("2 damage", "", "Mine d2, Foe d2, Walker L7, life 20, their life 20, hand 3")]
    [InlineData("put any number", "Junk|Dross", "Junk library, Dross library, Gem hand, hand 4, Foe d0, library 39")]
    [InlineData("put any number", "-", "hand 4, library 39")]
    public void Into_the_Fire_burns_all_or_swaps_cards(string modes, string aims, string after)
    {
        var game = Played("Into the Fire", "{2}{R}", modes, aims, "Mine 5/5, their Foe 5/5, their Walker is Planeswalker, hand Junk is Sorcery, hand Gem is Sorcery, hand Dross is Sorcery", after);
        if (aims.Contains("Junk")) Assert.Equal(["Dross", "Junk"], game.P0().Library.TakeLast(2).Select(x => game.State.Object(x).Card.Name).Order());
    }

    [Theory]
    [InlineData("return target creature", "Foe", "aimed Foe|Mine, Foe hand, their hand 1", false)]
    [InlineData("searches their library", "P0", "hand 1, Foe field", true)]
    [InlineData("return target creature|searches their library", "Foe;P0", "Foe hand, hand 1", true)]
    public void Auditore_Ambush_returns_a_creature_and_finds_Ezio(string modes, string aims, string after, bool library)
    {
        var game = Open(modes, aims);
        Lay(game, "Mine 2/2, their Foe 2/2");
        var ezio = Top(game, "Ezio, Blade of Vengeance");
        Top(game, Card("Junk is Sorcery"));
        var before = game.Log.Count;
        Buy(game, "Auditore Ambush", "{2}{U}{B}");
        Shows(game, after);
        Assert.Equal((library ? Zone.Hand : Zone.Library, library), (In(game, ezio), game.Log.Skip(before).Any(x => x is LibraryShuffled)));
    }

    [Fact]
    public void Auditore_Ambush_finds_Ezio_in_a_graveyard()
    {
        var game = Open("searches their library", "P1");
        var ezio = Put(game, "Ezio, Blade of Vengeance", P1, Zone.Graveyard);
        Buy(game, "Auditore Ambush", "{2}{U}{B}");
        Assert.Equal((Zone.Hand, 1, 0), (In(game, ezio), Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData("destroy target", "Relic")]
    [InlineData("incubate 2, then", "")]
    public void Sunder_the_Gateway_incubates_and_destroys_or_transforms(string modes, string aims)
    {
        var game = Open(modes, aims, me: new Do("Incubator"));
        Lay(game, "their Relic is Artifact, their Shrine is Enchantment, their Foe 2/2, Own is Artifact");
        Buy(game, "Sunder the Gateway", "{1}{W}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(2, Counters(game, token));
        if (aims == "")
        {
            Shows(game, "Relic field");
            Assert.Equal("2/2 Colorless Artifact Creature Phyrexian", Looks(game, token));
            return;
        }
        Shows(game, "aimed Relic|Shrine, Relic grave");
        Assert.Equal("Colorless Artifact Incubator", Looks(game, token));
        Pay(game, token, "{2}");
        Assert.Equal("2/2 Colorless Artifact Creature Phyrexian", Looks(game, token));
    }

    [Fact]
    public void Storyweave_grows_a_creature() =>
        Played("Storyweave", "{2}{G}", "+1/+1 counters on target creature", "Mine", "Mine 2/2, their Foe 2/2", "aimed Mine, Mine x2, Foe x0");

    [Fact]
    public void Storyweave_tells_two_chapters_and_grows_the_next_enchantment_creature()
    {
        var game = Open("lore counters", "History of Benalia");
        var saga = Enter(game, "History of Benalia");
        Assert.Equal((1, 1), (Counters(game, saga, "lore"), Tokens(game).Count));
        Buy(game, "Storyweave", "{2}{G}");
        Assert.Equal((Zone.Graveyard, 2), (In(game, saga), Tokens(game).Count));
        Assert.All(Tokens(game), x => Assert.Equal("4/3", PT(game, x.Id)));
        ObjectId Comes(string name, PlayerId who, bool enchanted = true) =>
            Cast(game, Creature(name) with { Types = enchanted ? ["Enchantment", "Creature"] : ["Creature"], Keywords = ["Flash"] }, who);
        var counters = new[] { Comes("Plain", P0, false), Comes("Theirs", P1), Comes("First", P0), Comes("Second", P0) }.Select(x => Counters(game, x));
        Assert.Equal([0, 0, 2, 0], counters);
    }

    [Theory]
    [InlineData("gain 3 life", "", "life 23, Shrine field, Ox field")]
    [InlineData("destroy target", "Shrine", "aimed Shrine, Shrine grave, life 20, Ox field")]
    [InlineData("counter target", "Ox", "aimed Ox, Ox grave, Shrine field")]
    public void Fangkeepers_Familiar_gains_destroys_or_counters(string modes, string aims, string after)
    {
        var game = Played("Fangkeeper's Familiar", "{1}{B}{G}{U}", modes, aims, "their Shrine is Enchantment, their Rock is Artifact, casts Ox 2/2, their casts Trick is Instant", after + ", Trick grave");
        Assert.Equal(modes.StartsWith("gain") ? "3" : "", Looked(game, P0, surveil: true));
        Assert.Equal((true, "3/3"), (Has(game, Id(game, "Fangkeeper's Familiar"), "Flash"), PT(game, Id(game, "Fangkeeper's Familiar"))));
    }

    [Theory]
    [InlineData("gain 4 life", "Mine x1, Mine 3/3, Foe 2/2, life 24, their life 20")]
    [InlineData("-1/-1 counter", "Mine 2/2, Foe 1/1, Small grave, life 20, their life 16")]
    public void Misfortune_does_what_the_opponent_chooses(string modes, string after)
    {
        var game = Open(theirModes: modes);
        Lay(game, "Mine 2/2, their Foe 2/2, their Small 1/1");
        Buy(game, "Misfortune", "{1}{B}{R}{G}");
        Shows(game, after);
    }

    [Theory]
    [InlineData("{1}{B}", "sacrifice any number", "Mine|Other", 0, "Mine grave, Other grave, Third field, Foe field, life 26, hand 0, library 43")]
    [InlineData("{1}{B}", "sacrifice any number", "-", 0, "Mine field, life 20, library 43")]
    [InlineData("{1}{B}", "pay any amount", "Gem", 2, "aimed Gem|Junk, Gem hand, Junk exile, Deep library, life 18, hand 1, library 41, Mine field")]
    [InlineData("{1}{B}", "pay any amount", "", 0, "life 20, hand 0, library 43")]
    [InlineData("{1}{B}{B}", "entwine", "Mine;Deep", 3, "Mine grave, Other field, life 20, Deep hand, Junk exile, Gem exile, library 40")]
    public void Plunge_into_Darkness_trades_creatures_for_life_and_life_for_cards(string mana, string modes, string aims, int pays, string after) =>
        Played("Plunge into Darkness", mana, modes, aims, "Mine 2/2, Other 2/2, Third 2/2, their Foe 2/2, top Deep is Sorcery, top Junk is Sorcery, top Gem is Sorcery", after, me: new Do(number: pays));
}
