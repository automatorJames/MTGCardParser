using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 123: eighty long cards, each with an ability that no other card has.</summary>
public sealed class Parcel123Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number; "yes;no" answers the first time so and then otherwise); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        /// <summary>The planeswalker that everything able to attacks.</summary>
        public ObjectId? Raids;

        public readonly Dictionary<string, string> Picks = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseAttackers able && Raids is { } walker)
                return new DecisionResponse(Attacks: [.. able.Candidates.Select(x => (x, TargetRef.Of(walker)))]);
            foreach (var (part, picks) in Picks)
                if (part.StartsWith('=') ? decision.Prompt == part[1..] : decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                {
                    var pick = picks.Split(';')[0];
                    if (picks.Contains(';')) Picks[part] = picks[(pick.Length + 1)..];
                    switch (decision)
                    {
                        case ChooseTargets targets:
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
                        case YesNo: return new DecisionResponse(Yes: pick != "no");
                        case ChooseNumber: return new DecisionResponse(Number: int.Parse(pick));
                        case ChooseOne one: return DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Contains(pick, StringComparison.OrdinalIgnoreCase))));
                    }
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

    /// <summary>From now on this is the answer to prompts with that part, or with "=" before it to that prompt alone.</summary>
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

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Sneak" or "Ninjutsu" or "Cascade" or "Emerge" or "Disguise" or "Mayhem" or "Mutate" or "Backup" or "Suspend" or "Nightbound" or "Daybound" or "Kicker" or "Devour" or "Undying" or "Melee" or "Equip" or "Ward" or "Improvise" or "Convoke" or "Delve" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle")).Order());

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

    static ObjectId Junk(Game game, PlayerId? of = null, string name = "Junk") => Held(game, Trick(name: name), of);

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

    static string Topmost(Game game, PlayerId? of = null) => game.State.Object(game.State.Player(of ?? P0).Library[0]).Card.Name;

    /// <summary>The names every choice of objects has offered so far, one list a choice.</summary>
    static List<string> Offers(Game game, PlayerId? who = null) => [.. Of(game, who).Asked.OfType<ChooseTargets>().Select(x => string.Join(",", x.Candidates.Select(y => Name(game.State, y)).Order()))];

    static CardDefinition Legend(string name, string cost, int power = 2, int toughness = 2, string type = "Bear") => Body(name, power, toughness, type, cost) with { Supertypes = ["Legendary"] };

    static void Unlock(Game game, ObjectId room, string mana, bool back)
    {
        bool Open(string pool)
        {
            Pool(game, pool);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<UnlockDoor>().Any(x => x.Room == room && x.Back == back);
        }
        foreach (var less in TooLittle(mana)) Assert.False(Open(less));
        Assert.True(Open(mana));
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().First(x => x.Room == room && x.Back == back), P0);
        Settle(game);
    }

    /// <summary>The next dice come up as told.</summary>
    static void Load(Game game, int sides, params int[] numbers)
    {
        bool Ready()
        {
            var next = game.Rng.Copy();
            return numbers.All(x => next.Next(1, sides + 1) == x);
        }
        while (!Ready()) game.Rng.Next();
    }

    /// <summary>The next coins come up as told ("WWL").</summary>
    static void Toss(Game game, string coins)
    {
        bool Ready()
        {
            var next = game.Rng.Copy();
            return coins.All(x => next.Next(2) == 0 == (x == 'W'));
        }
        while (!Ready()) game.Rng.Next();
    }

    static int Flips(Game game) => game.Log.Count(x => x is MTGEngine.Core.ChoiceMade { Prompt: "flip" });

    static bool Goaded(Game game, ObjectId id) => game.State.Temporary.Any(x => x.Target == id && x.Restrictions?.Contains("Goaded") == true && x.ActiveIn(game.State));

    static ObjectId Walker(Game game, string name, int loyalty, PlayerId? of = null)
    {
        var id = Put(game, name, of);
        game.Emit(new CountersChanged(id, "loyalty", loyalty - Counters(game, id, "loyalty")));
        return id;
    }

    static bool Out(Game game, ObjectId id) => game.State.Object(id).PhasedOut;

    static string Kinds(Game game, ObjectId id) => string.Join(",", Now(game, id).Subtypes.Order());

    static ObjectId Tap(Game game, ObjectId id)
    {
        game.Emit(new Tapped(id));
        return id;
    }

    [Theory]
    [InlineData("Foe", "3,0", "20:20")]
    [InlineData("P1", "0,0", "20:18")]
    [InlineData("Jace Beleren", "0,3", "20:20")]
    public void Light_Up_the_Night_deals_one_more_to_a_creature_or_planeswalker(string target, string damage, string lives)
    {
        var game = Start(new Do(target));
        var (foe, jace) = (Foe(game, 5, 5), Walker(game, "Jace Beleren", 5, P1));
        var it = As(game, "Light Up the Night", "{2}{R}");
        Assert.Equal((damage, lives, Zone.Graveyard), ($"{Damage(game, foe)},{5 - Loyalty(game, jace)}", Lives(game), In(game, it)));
    }

    static int Loyalty(Game game, ObjectId id) => Counters(game, id, "loyalty");

    [Fact]
    public void Light_Up_the_Night_flashed_back_takes_its_x_from_your_planeswalkers()
    {
        var game = Start(new Do("Foe|Jace Beleren", number: 4));
        var foe = Foe(game, 6, 6);
        var it = Grave(game, "Light Up the Night");
        Walker(game, "Jace Beleren", 5, P1);
        Assert.False(For(game, it, "{3}{R}{R}", "with flashback"));
        var (jace, garruk) = (Walker(game, "Jace Beleren", 3), Walker(game, "Garruk Wildspeaker", 2));
        Assert.False(For(game, it, "{2}{R}", "with flashback"));
        As(game, it, "{3}{R}", "with flashback");
        Assert.Equal((5, 1, Zone.Exile), (Damage(game, foe), Loyalty(game, jace) + Loyalty(game, garruk), In(game, it)));
    }

    [Theory]
    [InlineData(false, "Graveyard,Graveyard,Library,Library,Battlefield,Library", true)]
    [InlineData(true, "Battlefield,Library,Library,Library,Library,Library", false)]
    public void Reweave_turns_a_permanent_into_the_next_card_of_one_of_its_types(bool kept, string zones, bool shuffled)
    {
        var game = Start(new Do("Golem"));
        if (kept) Put(game, "Sigarda, Host of Herons", P1);
        var golem = Put(game, Golem() with { Types = ["Artifact", "Creature"] }, P1);
        var cards = Deck(game, "Rune:1:Instant Forest Charm:2:Enchantment Ox:3 Deep:4", P1);
        Play(game, "Reweave", "{5}{U}");
        zones = zones.Replace("Graveyard,Graveyard", "Graveyard,Library");
        Assert.Equal((zones, shuffled), (Zones(game, [golem, .. cards]), Shuffled(game, P1)));
        Assert.Equal(kept ? 0 : 1, On(game, "Ox", P1));
    }

    [Fact]
    public void Reweave_spliced_onto_an_arcane_spell_stays_in_hand()
    {
        var game = Start(new Do("Stone|Reweave"));
        var stone = Stone(game);
        var cards = Deck(game, "Hex:1 Gem:5:Artifact Deep:4");
        var reweave = Held(game, "Reweave");
        As(game, "Reach Through Mists", "{2}{U}{U}{U}");
        Assert.Equal(("Graveyard,Hand,Battlefield,Library", Zone.Hand), (Zones(game, [stone, .. cards]), In(game, reweave)));
    }

    [Theory]
    [InlineData("Small", "", "yes", "Battlefield", 0)]
    [InlineData("Even", "{3}", "yes", "Battlefield", 3)]
    [InlineData("Big", "{4}", "yes", "Battlefield", 1)]
    [InlineData("Big", "{2}", "yes", "Graveyard", 2)]
    [InlineData("Big", "{4}", "no", "Graveyard", 4)]
    public void Transmute_Artifact_asks_the_difference_for_a_dearer_artifact(string wants, string mana, string pays, string zone, int left)
    {
        var game = Start(new Do("Old|" + wants, yes: pays == "yes"));
        var (old, kept) = (Stone(game, name: "Old"), Stone(game, name: "Kept"));
        var cards = Deck(game, "Ox:1 Small:1:Artifact Even:2:Artifact Big:5:Artifact Deep:4").ToDictionary(x => game.State.Object(x).Card.Name);
        As(game, "Transmute Artifact", "{U}{U}", settle: false);
        Pool(game, mana);
        Settle(game);
        Assert.Equal(("Graveyard,Battlefield", zone, left, true), (Zones(game, old, kept), Zones(game, cards[wants]), game.P0().Pool.Total, Shuffled(game)));
        Assert.Equal("Big,Even,Small", Offer(game));
    }

    [Fact]
    public void Transmute_Artifact_finds_nothing_without_an_artifact_to_sacrifice()
    {
        var game = Start(new Do("Small"));
        Mine(game);
        Stone(game, P1);
        var small = Top(game, Thing("Small", "{1}", "Artifact"));
        As(game, "Transmute Artifact", "{U}{U}");
        Assert.Equal(Zone.Library, In(game, small));
    }

    [Theory]
    [InlineData("WWW", "no", 1, 3, "20:20", 0, "TT")]
    [InlineData("WWW", "yes;no", 2, 3, "20:14", 0, "TT")]
    [InlineData("WWWL", "yes;yes;no", 3, 3, "20:14", 9, "UU")]
    [InlineData("WWWWW", "yes;yes;yes;no", 4, 3, "20:14", 9, "UU")]
    [InlineData("WWL", "yes", 3, 0, "20:20", 0, "TT")]
    [InlineData("LWW", "yes", 1, 0, "20:20", 0, "TT")]
    public void Fiery_Gambit_pays_out_by_the_flips_won_before_you_stop_and_nothing_once_one_is_lost(string coins, string again, int flips, int damage, string lives, int cards, string lands)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 9, 9);
        ObjectId[] land = [Put(game, "Mountain"), Put(game, "Mountain")];
        Tire(game, land);
        Say(game, "flip", again);
        Toss(game, coins);
        Play(game, "Fiery Gambit", "{2}{R}");
        Assert.Equal((flips, damage, lives, cards, lands), (Flips(game), Damage(game, foe), Lives(game), Hand(game), Turned(game, land)));
    }

    [Theory]
    [InlineData("past", "past", 15, "Hog,Ox", "")]
    [InlineData("past", "present", 17, "Ox", "Hog")]
    [InlineData("present", "past", 17, "Ox", "Hog")]
    [InlineData("present", "present", 20, "", "Hog,Ox")]
    public void Fateful_Tempest_mills_for_the_past_and_exiles_for_the_present(string mine, string theirs, int life, string milled, string exiled)
    {
        var game = Start(new Do(says: mine), new Do(says: theirs));
        Deck(game, "Ox:3 Hog:2 Deep:7");
        Play(game, "Fateful Tempest", "{2}{R}");
        Assert.Equal((life, 20, milled, exiled, "Deep"), (Life(game, P1), Life(game), GraveOf(game).Replace("Fateful Tempest,", "").Replace("Fateful Tempest", ""), ExileOf(game), Topmost(game)));
    }

    [Fact]
    public void Fateful_Tempest_lets_you_play_the_exiled_cards_until_the_end_of_your_next_turn()
    {
        var game = Start(new Do(says: "present"), new Do(says: "present"));
        var cards = Deck(game, "Ox:3 Forest");
        Play(game, "Fateful Tempest", "{2}{R}");
        bool Both() => CanCast(game, cards[0]) && CanCast(game, cards[1]);
        bool Either() => CanCast(game, cards[0]) || CanCast(game, cards[1]);
        Assert.False(For(game, cards[0], "{2}"));
        Assert.True(Both());
        Turn(game, P1);
        Assert.False(Either());
        Turn(game, P0);
        Assert.True(Both());
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Either());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Crashing_Wave_taps_x_creatures_and_stuns_any_tapped_ones(bool bends)
    {
        var game = Start(new Do("Ann|Bob"));
        ObjectId[] foes = [Foe(game, name: "Ann"), Foe(game, name: "Bob"), Foe(game, name: "Cid"), Foe(game, name: "Dan")];
        ObjectId[] mine = [Mine(game), Stone(game)];
        Tire(game, foes[2]);
        Say(game, "Distribute", "Ann|Cid");
        Say(game, "Choose X", "2");
        As(game, "Crashing Wave", bends ? "{U}{U}" : "{2}{U}{U}");
        Assert.Equal((bends ? "TT" : "UU", "TTTU"), (Turned(game, mine), Turned(game, foes)));
        var stuns = foes.Select(x => Counters(game, x, "stun")).ToList();
        Assert.Equal((3, 0, 0), (stuns.Sum(), stuns[1], stuns[3]));
        Assert.True(stuns[0] > 0 && stuns[2] > 0);
        Turn(game, P1, Step.Untap);
        Assert.Equal("TUTU", Turned(game, foes));
        Assert.Equal(1, foes.Sum(x => Counters(game, x, "stun")));
    }

    [Theory]
    [InlineData(false, "Exile,Battlefield,Battlefield", 1)]
    [InlineData(true, "Exile,Exile,Battlefield", 2)]
    public void Winds_of_Abandon_exiles_their_creatures_for_tapped_basic_lands(bool overload, string zones, int lands)
    {
        var game = Start(new Do("Foe"));
        var (foe, other, mine) = (Foe(game), Foe(game, name: "Other", keywords: overload ? "Hexproof" : ""), Mine(game));
        if (overload) Way(game, "Winds of Abandon", "{4}{W}{W}", "with overload");
        else Play(game, "Winds of Abandon", "{1}{W}");
        var found = game.State.Battlefield.Where(x => x.Card.Name == "Plains").ToList();
        Assert.Equal((zones, lands, true, 40 - lands, 40), (Zones(game, foe, other, mine), found.Count, found.All(x => x.Tapped && x.Controller == P1), Library(game, P1), Library(game)));
        Assert.True(Shuffled(game, P1));
        if (!overload) Assert.Equal("Foe,Other", Offer(game));
    }

    [Theory]
    [InlineData("{R}{2}", true, "17:20", 0)]
    [InlineData("{R}{2}", false, "17:17", 2)]
    [InlineData("{R}{1}", true, "17:17", 1)]
    public void Wandering_Archaic_copies_the_spell_an_opponent_does_not_pay_two_for(string mana, bool pays, string lives, int left)
    {
        var game = Start(new Do("P1"), new Do("P0", yes: pays));
        Play(game, "Wandering Archaic // Explore the Vastlands", "{5}");
        var bolt = Held(game, "Lightning Bolt", P1);
        As(game, bolt, mana, by: P1, left: mana == "{R}{2}" ? 2 : 1);
        Assert.Equal((lives, left, Zone.Graveyard), (Lives(game), game.P1().Pool.Total, In(game, bolt)));
    }

    [Fact]
    public void Wandering_Archaic_lets_your_own_spells_and_their_creatures_be()
    {
        var game = Start(new Do("P1"), new Do(yes: false));
        Put(game, "Wandering Archaic // Explore the Vastlands");
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal("20:17", Lives(game));
        Turn(game, P1);
        As(game, Creature("Hog"), "{1}{G}", by: P1);
        Assert.Equal((1, 0), (On(game, "Hog", P1), On(game, "Hog")));
    }

    [Fact]
    public void Explore_the_Vastlands_gives_each_player_a_land_and_an_instant_or_sorcery_of_five()
    {
        var game = Start(new Do("Hex|Forest"), new Do("Spell"));
        Deck(game, "Forest Rune:1:Instant Ox:3 Ox:3 Hex:2:Sorcery Deep:1");
        Deck(game, "Ox:3 Ox:3 Spell:1:Sorcery Ox:3 Ox:3 Deep:1", P1);
        Back(game, "Wandering Archaic // Explore the Vastlands", "{3}");
        Assert.Equal(("Forest,Hex", "Spell", "23:23", "Deep", "Deep"), (HandOf(game), HandOf(game, P1), Lives(game), Topmost(game), Topmost(game, P1)));
        Assert.Equal(("Ox,Ox,Rune", "Ox,Ox,Ox,Ox"), (Bottoms(game, 3), Bottoms(game, 4, P1)));
    }

    [Theory]
    [InlineData("Ann|Foe|Stone", "Ann", "2,1,0,3,2", "Ann")]
    [InlineData("Ann|Foe|Stone", "Ann|Stone", "2,1,0,3,2", "Ann,Stone")]
    [InlineData("Bob|Foe", "Ann|Stone|Bob", "1,2,0,2,2", "Bob")]
    public void Ripples_of_Potential_phases_out_your_permanents_that_got_a_counter(string more, string away, string counters, string gone)
    {
        var game = Start();
        ObjectId[] all = [Mine(game, name: "Ann"), Mine(game, name: "Bob"), Mine(game, name: "None"), Stone(game), Foe(game)];
        foreach (var (at, kind, count) in new[] { (0, "+1/+1", 1), (1, "+1/+1", 1), (3, "charge", 2), (4, "+1/+1", 1) }) Count(game, all[at], kind, count);
        Say(game, "roliferate", more);
        Say(game, "=Choose", away);
        Play(game, "Ripples of Potential", "{1}{U}");
        Assert.Equal(counters, string.Join(",", all.Select(x => Counters(game, x) + Counters(game, x, "charge"))));
        Assert.Equal(gone, string.Join(",", all.Where(x => Out(game, x)).Select(x => game.State.Object(x).Card.Name)));
        Turn(game, P1, Step.Untap);
        Assert.Contains(all, x => Out(game, x));
        Turn(game, P0, Step.Untap);
        Assert.DoesNotContain(all, x => Out(game, x));
    }

    [Theory]
    [InlineData("Bob", "Bob")]
    [InlineData("", "")]
    [InlineData("Ann|Bob", "Ann,Bob")]
    public void Change_of_Plans_has_x_creatures_connive_and_any_of_them_phase_out(string away, string gone)
    {
        var game = Start(new Do("Ann|Bob"));
        ObjectId[] all = [Mine(game, name: "Ann"), Mine(game, name: "Bob"), Mine(game, name: "Cid"), Foe(game)];
        Deck(game, "Ox:3 Forest Deep:1");
        Say(game, "=Choose", away);
        As(game, "Change of Plans", "{2}{1}{U}");
        Assert.Equal(("1,0,0,0", "Change of Plans,Forest,Ox", "Deep"), (Counted(game, "+1/+1", all), GraveOf(game), Topmost(game)));
        Assert.Equal(gone, string.Join(",", all.Where(x => Out(game, x)).Select(x => game.State.Object(x).Card.Name)));
        Assert.Equal("Ann,Bob,Cid", Offers(game)[0]);
    }

    [Theory]
    [InlineData(false, "1,0,0")]
    [InlineData(true, "1,1,1")]
    public void Spectacular_Showdown_doubles_strikes_and_goads(bool overload, string counters)
    {
        var game = Start(new Do("Foe"));
        ObjectId[] all = [Foe(game), Foe(game, name: "Other", keywords: overload ? "Hexproof" : ""), Mine(game)];
        if (overload) Way(game, "Spectacular Showdown", "{4}{R}{R}{R}", "with overload");
        else Play(game, "Spectacular Showdown", "{1}{R}");
        Assert.Equal(counters, Counted(game, "double strike", all));
        Assert.All(all, x => Assert.Equal((Counters(game, x, "double strike") > 0, Counters(game, x, "double strike") > 0), (Has(game, x, "DoubleStrike"), Goaded(game, x))));
        Turn(game, P1);
        Fight(game, []);
        Assert.Equal(overload ? 12 : 16, Life(game));
        Turn(game, P0);
        Assert.DoesNotContain(all, x => Goaded(game, x));
        Assert.True(Has(game, all[0], "DoubleStrike"));
    }

    [Theory]
    [InlineData(true, "3/3", "Forest", "Deep")]
    [InlineData(false, "4/4", "", "Ox")]
    public void Defossilize_returns_a_creature_that_explores_twice(bool bury, string size, string hand, string top)
    {
        var game = Start(new Do("Dead", yes: bury));
        var dead = Grave(game, Body("Dead"));
        Grave(game, Thing("Gem", "{1}", "Artifact"));
        Deck(game, "Ox:3 Forest Deep:1");
        Play(game, "Defossilize", "{4}{B}");
        Assert.Equal((Zone.Battlefield, size, hand, top, "Dead"), (In(game, dead), PT(game, dead), HandOf(game), Topmost(game), Offers(game)[0]));
        Assert.Equal(bury, GraveOf(game).Contains("Ox"));
    }

    [Theory]
    [InlineData("Ox|Rune", "Battlefield", "Graveyard")]
    [InlineData("Ox", "Battlefield", "Exile")]
    [InlineData("none", "Exile", "Exile")]
    public void Improvisation_Capstone_casts_any_of_the_cards_it_exiles(string wants, string ox, string rune)
    {
        var game = Start(new Do(wants, few: true));
        Say(game, "", wants);
        var cards = Deck(game, "Forest Rune:1:Instant Ox:3 Deep:2");
        var it = Play(game, "Improvisation Capstone", "{5}{R}{R}");
        Assert.Equal(($"Exile,{rune},{ox},Library", Zone.Exile), (Zones(game, cards), In(game, it)));
    }

    [Fact]
    public void Improvisation_Capstone_comes_again_as_a_copy_in_each_of_your_first_main_phases()
    {
        var game = Start(new Do("Ox|Hog|Elk|Yak"));
        Deck(game, "Ox:4 Hog:4 Elk:4 Yak:4");
        var it = Play(game, "Improvisation Capstone", "{5}{R}{R}");
        Assert.Equal("Ox", Board(game));
        Turn(game, P1, Step.Main1);
        Assert.Equal("Ox", Board(game));
        Turn(game, P0, Step.Main1);
        Assert.Equal(("Hog,Ox", Zone.Exile), (Board(game), In(game, it)));
        Go(game, Step.Main2);
        Assert.Equal("Hog,Ox", Board(game));
        Turn(game, P1);
        Turn(game, P0, Step.Main1);
        Assert.Equal("Elk,Hog,Ox", Board(game));
    }

    [Theory]
    [InlineData(true, "Battlefield", "Hog,Ox")]
    [InlineData(false, "Exile", "")]
    public void Fevered_Suspicion_casts_the_first_nonland_card_of_an_opponent_and_rebounds(bool casts, string zone, string board)
    {
        var game = Start(new Do(casts ? "Ox|Hog" : "none", yes: casts, few: !casts));
        if (!casts) Say(game, "", "no");
        var cards = Deck(game, "Plains Plains Ox:3 Hog:2 Deep:1", P1);
        var it = Play(game, "Fevered Suspicion", "{6}{B}{R}");
        Assert.Equal(($"Exile,Exile,{zone},Library,Library", Zone.Exile), (Zones(game, cards), In(game, it)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(board, Board(game));
        Assert.Equal(casts ? Zone.Graveyard : Zone.Exile, In(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((board, Zone.Library), (Board(game), In(game, cards[^1])));
    }

    [Theory]
    [InlineData(true, 11, "Fat", "")]
    [InlineData(true, 12, "Fat,Foe", "")]
    [InlineData(false, 14, "Foe", "")]
    [InlineData(false, 15, "Foe", "")]
    public void Danse_Macabre_adds_the_toughness_you_sacrificed_to_the_roll(bool creature, int roll, string back, string left)
    {
        var game = Start(new Do("Fat|Foe"), new Do("Foe"));
        if (creature) Mine(game, 2, 3, "Fat");
        Token(game);
        Foe(game, 2, 9);
        Foe(game, name: "Spared");
        Grave(game, Body("Old"));
        Load(game, 20, roll);
        Play(game, "Danse Macabre", "{3}{B}{B}");
        Assert.Equal((back + ",Tok", "Spared", "Danse Macabre,Old" + left), (Board(game), Board(game, P1), GraveOf(game)));
        if (creature) Assert.Equal("Fat,Foe", Offer(game));
    }

    [Theory]
    [InlineData(2, 2, 4, 2)]
    [InlineData(1, 1, 2, 1)]
    public void Bifur_repeats_what_dwarves_trigger_once_you_have_an_enduring_story(int stones, int entered, int attacked, int life)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        for (var i = 0; i < stones; i++) Stone(game);
        var it = As(game, "Bifur, Melodic Rider", "{4}{R}{W}");
        Assert.Equal((entered, "4/5"), (Counters(game, mine), PT(game, it)));
        foreach (var stone in game.State.Battlefield.Where(x => x.Card.Name == "Stone").ToList()) Dies(game, stone.Id);
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it);
        Assert.Equal(attacked, Counters(game, mine));
        Enter(game, "Elvish Visionary");
        Assert.Equal(1, Hand(game));
        Enter(game, "Dwarven Priest");
        Assert.Equal(20 + life * 4, Life(game));
        Enter(game, "Dwarven Priest", P1);
        Assert.Equal(21, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Kili_equips_for_nothing_once_a_turn_when_he_has_an_enduring_story(bool story)
    {
        var game = Start(new Do("Mine"));
        Play(game, "Kíli the Resourceful", "{1}{W}");
        var (mine, blade, scimitar) = (Mine(game), Put(game, "Bonesplitter"), story ? Put(game, "Leonin Scimitar") : default);
        Settle(game);
        Assert.Equal(story, Offered(game, blade, "", "equip"));
        if (!story) return;
        Use(game, blade, "equip");
        Assert.Equal(("4/2", 20), (PT(game, mine), game.P0().Pool.Total));
        Assert.Equal((false, true), (Offered(game, scimitar, "", "equip"), Offered(game, scimitar, "{1}", "equip")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(Offered(game, scimitar, "", "equip"));
    }

    [Fact]
    public void Kili_draws_for_the_first_other_dwarf_or_equipment_each_turn()
    {
        var game = Start();
        Play(game, "Kíli the Resourceful", "{1}{W}");
        Mine(game);
        Settle(game);
        Assert.Equal(0, Hand(game));
        Enter(game, "Bonesplitter", P1);
        Assert.Equal(0, Hand(game));
        Enter(game, "Bonesplitter");
        Assert.Equal(1, Hand(game));
        Come(game, Body("Dori", type: "Dwarf"));
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        Come(game, Body("Nori", type: "Dwarf"));
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Rukarumel_makes_your_nontoken_creatures_and_slivers_everywhere_the_chosen_type()
    {
        var game = Start();
        Say(game, "creature type", "Elf");
        ObjectId[] bears = [Mine(game), Held(game, Body("Held")), Grave(game, Body("Dead")), Put(game, Body("Gone"), P0, Zone.Exile), Top(game, Body("Top"))];
        var (stone, token, sliver) = (Held(game, Thing("Gem", "{1}", "Artifact")), Token(game), Put(game, Body("Sliver", type: "Sliver") with { IsToken = true }, P0));
        ObjectId[] theirs = [Foe(game), Held(game, Body("Their"), P1), Put(game, Body("Sliv", type: "Sliver"), P1)];
        var it = Play(game, "Rukarumel, Biologist", "{W}{U}{B}{R}{G}");
        Assert.Equal("Elf,Human,Wizard", Kinds(game, it));
        Assert.All(bears, x => Assert.Equal("Bear,Elf", Kinds(game, x)));
        Assert.Equal(("", "Goblin", "Elf,Sliver"), (Kinds(game, stone), Kinds(game, token), Kinds(game, sliver)));
        Assert.Equal("Bear;Bear;Sliver", string.Join(";", theirs.Select(x => Kinds(game, x))));
        var spell = As(game, Body("Spell"), "{1}{G}", settle: false);
        Assert.Equal((Zone.Stack, "Bear,Elf"), (In(game, spell), Kinds(game, spell)));
        Settle(game);
        Pay(game, it, "{3}{T}");
        Assert.Contains("1/1 Colorless Creature Elf Sliver", Made(game));
        Dies(game, it);
        Assert.All(bears, x => Assert.Equal("Bear", Kinds(game, x)));
    }

    [Theory]
    [InlineData("", 0, "{6}{R}")]
    [InlineData("Stone", 0, "{4}{R}")]
    [InlineData("Stone|Mine", 0, "{2}{R}")]
    [InlineData("Stone|Mine|Golem", 0, "{R}")]
    [InlineData("", 1, "{4}{R}")]
    [InlineData("Stone", 2, "{R}")]
    public void Dargo_costs_two_less_for_each_artifact_or_creature_sacrificed(string now, int before, string mana)
    {
        var game = Start(new Do(now == "" ? "P1" : now + "|P1", few: true), new Do("P0"));
        Say(game, "acrifice", now);
        ObjectId[] all = [Stone(game), Mine(game), Put(game, Golem(), P0)];
        for (var i = 0; i < before; i++) Use(game, Put(game, "Shock Troops"), "sacrifice");
        Use(game, Put(game, "Shock Troops", P1), "sacrifice", P1);
        var it = Held(game, "Dargo, the Shipwrecker");
        As(game, it, mana);
        Assert.Equal((Zone.Battlefield, "7/5", true), (In(game, it), PT(game, it), Has(game, it, "Trample")));
        Assert.Equal(now.Split('|', StringSplitOptions.RemoveEmptyEntries).Length, all.Count(x => In(game, x) == Zone.Graveyard));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("P1")]
    public void Bigger_on_the_Inside_gives_mana_and_cascade_to_the_next_spell_of_the_target(string who)
    {
        var game = Start(new Do("Swamp|" + who));
        var land = Tap(game, Put(game, "Swamp"));
        var it = Play(game, "Bigger on the Inside", "{3}{R}{G}");
        Assert.Equal(land, game.State.Object(it).AttachedTo);
        game.Emit(new Untapped(land));
        Say(game, "color", "Red");
        Say(game, "color", "Green", P1);
        var player = who == "P0" ? P0 : P1;
        Pay(game, land, "{T}", "cascade");
        Assert.Equal((who == "P0" ? "RR" : "GG", ""), (Pooled(game, player), Pooled(game, player == P0 ? P1 : P0)));
        Deck(game, "Forest Hog:2 Elk:2 Deep:1", player);
        Spell(game, "{3}", by: player == P0 ? P1 : P0);
        Assert.Equal("", string.Concat(Board(game, player).Split(',').Where(x => x == "Hog")));
        Spell(game, "{3}", by: player);
        Assert.Equal((1, "Elk", "Forest"), (On(game, "Hog", player), Topmost(game, player), Bottoms(game, 1, player)));
        Spell(game, "{3}", by: player);
        Assert.Equal((0, "Elk"), (On(game, "Elk", player), Topmost(game, player)));
    }

    [Fact]
    public void Bigger_on_the_Inside_promises_cascade_for_the_turn_only()
    {
        var game = Start(new Do("Swamp|P0"));
        var land = Put(game, "Swamp");
        Wear(game, "Bigger on the Inside", land);
        Pay(game, land, "{T}", "cascade");
        Turn(game, P1);
        Deck(game, "Hog:2");
        Spell(game, "{3}");
        Assert.Equal("Hog", Topmost(game));
    }

    [Fact]
    public void Way_of_the_Healer_brings_a_Jace_and_lets_your_planeswalkers_make_Cadets()
    {
        var game = Start();
        var theirs = Walker(game, "Garruk Wildspeaker", 3, P1);
        var it = Play(game, "Way of the Healer", "{3}{W}");
        var jace = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("Blue Planeswalker Jace", 5), (Looks(game, jace), Loyalty(game, jace)));
        Deck(game, "Ox:3 Deep:1");
        Pay(game, jace, "", "Cadet");
        Assert.Equal((3, "1", 1), (Loyalty(game, jace), Scried(game, surveil: true), On(game, "Cadet")));
        Assert.Equal("2/2 Colorless Creature Soldier Wizard", Looks(game, Tokens(game).Single(x => x.Id != jace).Id));
        Assert.Empty(Abilities(game, jace));
        var garruk = Walker(game, "Garruk Wildspeaker", 3);
        Assert.Equal((true, false), (Offered(game, garruk, "", "Cadet"), Offered(game, theirs, "", "Cadet", P1)));
        Turn(game, P0);
        var hand = Hand(game);
        Pay(game, jace, "", "Draw a card");
        Assert.Equal((hand + 1, Zone.Battlefield), (Hand(game), game.State.Object(jace)?.Zone ?? Zone.Battlefield));
        Assert.Equal(0, On(game, "Jace"));
        Dies(game, it);
        Assert.False(Offered(game, garruk, "", "Cadet"));
    }

    [Fact]
    public void Way_of_the_Healer_gives_its_Jace_surveil_for_one()
    {
        var game = Start();
        Enter(game, "Way of the Healer");
        var jace = Assert.Single(Tokens(game)).Id;
        Pay(game, jace, "", "[-1]");
        Assert.Equal((4, "1"), (Loyalty(game, jace), Scried(game, surveil: true)));
    }

    [Fact]
    public void Mirage_Phalanx_and_its_partner_copy_themselves_for_each_combat_of_yours()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 3, 3);
        var it = Play(game, "Mirage Phalanx", "{4}{R}{R}");
        Turn(game, P1, Step.BeginCombat);
        Assert.Empty(Tokens(game));
        Turn(game, P0, Step.BeginCombat);
        var tokens = Tokens(game).OrderBy(x => x.Card.Name).ToList();
        Assert.Equal("Mine,Mirage Phalanx", string.Join(",", tokens.Select(x => x.Card.Name)));
        Assert.Equal("3/3 Haste; 4/4 Haste", Is(game, [.. tokens.Select(x => x.Id)]));
        Assert.Equal((true, false), (Has(game, it, "Soulbond"), Has(game, tokens[1].Id, "Soulbond")));
        Go(game, Step.EndCombat);
        Assert.Empty(Tokens(game));
        Dies(game, mine);
        Go(game, Step.BeginCombat);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Elturel_Survivors_grows_by_the_lands_of_the_defending_player_while_it_attacks()
    {
        var game = Start();
        for (var i = 0; i < 4; i++) Put(game, "Island", P1);
        for (var i = 0; i < 7; i++) Tap(game, Put(game, "Mountain"));
        var it = Play(game, "Elturel Survivors", "{3}{R}");
        Assert.Equal(("0/4", true), (PT(game, it), Has(game, it, "Trample")));
        Assert.Equal("Elturel Survivors", Declare(game, it));
        Assert.Equal("4/4", PT(game, it));
        Put(game, "Island", P1);
        Assert.Equal("5/4", PT(game, it));
        Strike(game);
        Assert.Equal((15, "0/4", 0), (Life(game, P1), PT(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Kolvori_grows_with_three_legends_and_finds_another()
    {
        var game = Start(new Do("Lord"));
        var it = Play(game, "Kolvori, God of Kinship // The Ringhart Crest", "{2}{G}{G}");
        var one = Put(game, Legend("One", "{W}"), P0);
        Put(game, Legend("Foe", "{W}"), P1);
        Put(game, Legend("Relic", "{1}") with { Types = ["Artifact"] }, P0);
        Assert.Equal("2/4", Is(game, it));
        var two = Put(game, Legend("Two", "{W}"), P0);
        Assert.Equal("6/6 Vigilance", Is(game, it));
        Dies(game, two);
        Assert.Equal("2/4", Is(game, it));
        Deck(game, "Ox:3 Forest Forest Forest Forest Deep:1");
        game.MoveToZone(game.P0().Library[4], Zone.Exile);
        Top(game, Legend("Lady", "{W}"));
        Top(game, Legend("Lord", "{W}"));
        Pay(game, it, "{1}{G}{T}");
        Assert.Equal(("Lord", "Lady,Lord", "Deep", "Forest,Forest,Forest,Lady,Ox"), (HandOf(game), Offer(game), Topmost(game), Bottoms(game, 5)));
        Assert.Equal(Zone.Battlefield, In(game, one));
    }

    [Fact]
    public void The_Ringhart_Crest_pays_for_the_chosen_type_and_for_legendary_creatures()
    {
        var game = Start();
        Held(game, Body("Kid", type: "Goat"));
        Say(game, "creature type", "Goat");
        var it = Back(game, "Kolvori, God of Kinship // The Ringhart Crest", "{1}{G}");
        Assert.Equal("Green Artifact", Looks(game, it));
        ObjectId[] cards =
        [
            Held(game, Body("Goat", type: "Goat", cost: "{G}")), Held(game, Legend("Lord", "{G}")), Held(game, Body("Bear", cost: "{G}")),
            Held(game, Legend("Charm", "{G}") with { Types = ["Enchantment"] }), Held(game, Body("White", type: "Goat", cost: "{W}"))
        ];
        Assert.Equal("True,True,False,False,False", string.Join(",", cards.Select(x => For(game, x, ""))));
        As(game, cards[0], "");
        Assert.Equal((Zone.Battlefield, true), (In(game, cards[0]), Tapped(game, it)));
    }

    [Fact]
    public void Haldan_fetches_Pako_and_plays_what_you_exiled_with_fetch_counters()
    {
        var game = Start(new Do("P0|Pako, Arcane Retriever"));
        var pako = Top(game, "Pako, Arcane Retriever");
        var it = Play(game, "Haldan, Avid Arcanist", "{2}{U}");
        Assert.Equal((Zone.Hand, true, "P0,P1"), (In(game, pako), Shuffled(game), Offers(game)[0]));
        Say(game, "Search your library", "no");
        game.MoveToZone(pako, Zone.Battlefield, P0);
        Settle(game);
        var cards = new List<ObjectId>();
        foreach (var (mine, theirs) in new[] { (Thing("Rune", "{W}", "Instant"), Thing("Hex", "{1}{B}", "Sorcery")), (Body("Ox"), Cards.Basic("Forest")) })
        {
            cards.AddRange([Top(game, mine), Top(game, theirs, P1)]);
            Turn(game, P0, Step.Untap);
            Declare(game, pako);
            foreach (var card in cards.Where(x => Counters(game, x, "fetch") == 0)) Count(game, card, "fetch", 1);
        }
        Assert.Equal("Exile,Exile,Exile,Exile", Zones(game, [.. cards]));
        var bare = Put(game, Trick("{1}"), P0, Zone.Exile);
        Count(game, bare, "fetch", 1);
        Turn(game, P0);
        Assert.Equal((true, true, false, true), (For(game, cards[0], "{R}"), For(game, cards[1], "{G}{G}"), CanCast(game, cards[2]), CanCast(game, cards[3])));
        Assert.False(For(game, cards[1], "{1}{B}", by: P1));
        Dies(game, it);
        Assert.DoesNotContain(cards, x => CanCast(game, x));
    }

    [Fact]
    public void The_Reality_Chip_plays_from_the_top_of_your_library_while_it_is_attached()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "The Reality Chip", "{1}{U}");
        var mine = Mine(game);
        Deck(game, "Rune:1:Sorcery Forest Ox:3 Deep:1");
        Settle(game);
        var (rune, next) = (game.P0().Library[0], game.P0().Library[1]);
        Assert.Equal((true, false, false), (game.State.Object(rune).IsKnownTo(P0), game.State.Object(rune).IsKnownTo(P1), game.State.Object(next).IsKnownTo(P0)));
        Assert.Equal(("0/4 Blue Artifact Creature Equipment Jellyfish", false), (Looks(game, it), CanCast(game, rune)));
        OnlyAsASorcery(game, it, "{2}{U}", "reconfigure");
        Pay(game, it, "{2}{U}", "reconfigure");
        Assert.Equal((mine, "Blue Artifact Equipment"), (game.State.Object(it).AttachedTo, Looks(game, it)));
        Assert.False(CanCast(game, next));
        As(game, rune, "{1}");
        Assert.Equal((Zone.Graveyard, true), (In(game, rune), CanCast(game, next)));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == next), P0);
        Settle(game);
        var ox = game.P0().Library[0];
        Assert.Equal((Zone.Battlefield, true), (In(game, next), CanCast(game, ox)));
        Tire(game, next);
        Say(game, "Choose a mode", "Unattach");
        Pay(game, it, "{2}{U}", "reconfigure");
        Assert.Equal((null, "0/4 Blue Artifact Creature Equipment Jellyfish", false), (game.State.Object(it).AttachedTo, Looks(game, it), CanCast(game, ox)));
    }

    [Theory]
    [InlineData("Giant", true)]
    [InlineData("Bear", false)]
    public void Glimpse_the_Cosmos_is_cast_again_for_blue_beside_a_giant(string type, bool again)
    {
        var game = Start(new Do("Hog"));
        Mine(game, type: type);
        Put(game, Body("Foe", type: "Giant"), P1);
        Deck(game, "Ox:3 Hog:2 Elk:2 Deep:1");
        var it = Play(game, "Glimpse the Cosmos", "{1}{U}");
        Assert.Equal(("Hog", "Deep", "Elk,Ox", Zone.Graveyard), (HandOf(game), Topmost(game), Bottoms(game, 2), In(game, it)));
        Assert.Equal((again, false), (For(game, it, "{U}"), For(game, it, "{1}")));
        if (!again) return;
        As(game, it, "{U}");
        Assert.Equal((Zone.Exile, 2), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(true, "0,0,1")]
    [InlineData(false, "0,1,1")]
    public void Camel_shields_itself_and_its_band_from_deserts(bool banded, string damage)
    {
        var game = Start(new Do(yes: banded), new Do("Camel|Mine|Other"));
        var it = Play(game, "Camel", "{W}");
        ObjectId[] all = [it, Mine(game, 4, 4), Mine(game, 3, 4, "Other")];
        ObjectId[] deserts = [Put(game, "Desert", P1), Put(game, "Desert", P1), Put(game, "Desert", P1)];
        Say(game, "target", "Camel;Mine;Other", P1);
        Assert.Equal(("0/1", true, "Camel,Mine,Other"), (PT(game, it), Has(game, it, "Banding"), Declare(game, all)));
        Blocks(game);
        Go(game, Step.CombatDamage);
        Go(game, Step.EndCombat);
        foreach (var desert in deserts) Pay(game, desert, "{T}", "damage", P1);
        Assert.Equal((Zone.Battlefield, damage), (In(game, it), string.Join(",", all.Select(x => Damage(game, x)))));
    }

    [Fact]
    public void Camel_shields_from_nothing_but_deserts()
    {
        var game = Start(second: new Do("Camel"));
        var it = Put(game, "Camel");
        Declare(game, it);
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(0, "1/1")]
    [InlineData(1, "3/3 Flying")]
    [InlineData(2, "5/5 Flying,Vigilance")]
    [InlineData(3, "10/10 Flying,Trample,Vigilance")]
    [InlineData(4, "10/10 Flying,Trample,Vigilance")]
    public void Timber_Paladin_grows_with_each_aura_on_it(int auras, string now)
    {
        var game = Start();
        var it = Play(game, "Timber Paladin", "{1}{G}");
        ObjectId[] worn = [.. Enumerable.Range(0, auras).Select(x => Wear(game, "Flight", it, x == 1 ? P1 : P0))];
        Wear(game, "Flight", Mine(game));
        Assert.Equal(now, Is(game, it));
        if (auras != 3) return;
        Dies(game, worn[0]);
        Assert.Equal("5/5 Flying,Vigilance", Is(game, it));
        Put(game, "Bonesplitter");
        Dies(game, worn[1]);
        Dies(game, worn[2]);
        Assert.Equal("1/1", Is(game, it));
    }

    [Fact]
    public void Peter_Parker_brings_a_spider_and_becomes_Amazing_Spider_Man()
    {
        var game = Start();
        var it = Play(game, "Peter Parker // Amazing Spider-Man", "{1}{W}");
        Assert.Equal(("0/1 White Creature Hero Human Scientist", "2/1 Green Creature Spider", "2/1 Reach"), (Looks(game, it), Made(game), Is(game, Tokens(game)[0].Id)));
        OnlyAsASorcery(game, it, "{1}{G}{W}{U}", "ransform");
        Pay(game, it, "{1}{G}{W}{U}", "ransform");
        Assert.Equal("4/4 Reach,Vigilance", Is(game, it));
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData("Legendary", "{5}{R}", true, true)]
    [InlineData("Legendary", "{5}{R}", false, false)]
    [InlineData("Legendary", "{6}", true, false)]
    [InlineData("", "{5}{R}", true, false)]
    public void Amazing_Spider_Man_gives_web_slinging_to_colored_legendary_spells(string super, string cost, bool tapped, bool swings)
    {
        var game = Start(new Do("Mine"));
        var it = Back(game, "Peter Parker // Amazing Spider-Man", "{1}{G}{W}{U}");
        Assert.Equal("4/4 Blue Green White Creature Hero Human Spider", Looks(game, it).Replace("White Blue Green", "Blue Green White"));
        ObjectId[] mine = [Mine(game), Foe(game)];
        if (tapped) Tire(game, mine[0]);
        Tire(game, mine[1]);
        ObjectId[] cards = [.. new[] { Body("Hero", cost: cost), Thing("Deed", cost, "Enchantment") }.Select(x => Held(game, x with { Supertypes = [.. super.Split(' ', StringSplitOptions.RemoveEmptyEntries)] }))];
        Assert.All(cards, x => Assert.Equal(swings, For(game, x, "{G}{W}{U}", "with web-slinging")));
        Assert.All(cards, x => Assert.False(For(game, x, "{1}{W}{U}", "with web-slinging")));
        if (!swings) return;
        As(game, cards[1], "{G}{W}{U}", "with web-slinging");
        Assert.Equal("Battlefield,Hand,Battlefield", Zones(game, cards[1], mine[0], mine[1]));
    }

    [Theory]
    [InlineData("Enchantment", "{5}{W}", "{1}{W}", 0, "Battlefield", 0)]
    [InlineData("Enchantment", "{1}{W}", "{W}", 0, "Battlefield", 0)]
    [InlineData("Enchantment", "{5}{W}", "{W}", 0, "Hand", 1)]
    [InlineData("Enchantment", "{5}{W}", "{1}{W}", 1, "Hand", 2)]
    [InlineData("Artifact", "{5}{W}", "{1}{W}", 0, "Hand", 2)]
    public void Aminatou_gives_miracle_to_the_first_enchantment_drawn(string type, string cost, string pool, int before, string zone, int left)
    {
        var game = Start();
        Play(game, "Aminatou, Veil Piercer", "{1}{W}{U}{B}");
        Turn(game, P1);
        Draws(game, before);
        var card = Top(game, Thing("Shrine", cost, type));
        Pool(game, pool);
        Draws(game, 1);
        Assert.Equal((zone, left), (Zones(game, card), game.P0().Pool.Total));
    }

    [Fact]
    public void Aminatou_surveils_two_in_your_upkeep()
    {
        var game = Start(new Do("Ox"));
        Enter(game, "Aminatou, Veil Piercer");
        Deck(game, "Forest Ox:3 Deep:1");
        Go(game, Step.Upkeep);
        Assert.Equal(("2", "Ox"), (Scried(game, surveil: true), GraveOf(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("2", Scried(game, surveil: true));
    }

    [Theory]
    [InlineData("Shock Troops")]
    [InlineData("Jace Beleren")]
    public void In_Too_Deep_makes_a_creature_or_planeswalker_a_mere_clue(string name)
    {
        var game = Start(new Do(name));
        var foe = Put(game, name, P1);
        Stone(game, P1);
        var bolt = Held(game, "Lightning Bolt", P1);
        Assert.Equal(name == "Shock Troops", Abilities(game, foe, P1).Count > 0);
        Assert.True(For(game, bolt, "{R}", by: P1));

        var it = Play(game, "In Too Deep", "{U}{U}", settle: false);
        Assert.Equal((false, 0, name), (For(game, bolt, "{R}", by: P1), Abilities(game, foe, P1).Count, Offer(game)));
        Settle(game);
        Assert.Equal((foe, "Colorless Artifact Clue", Zone.Battlefield), (game.State.Object(it).AttachedTo, Looks(game, foe), In(game, foe)));
        Mana(game, who: P1);
        Assert.Single(Abilities(game, foe, P1));
        Pay(game, foe, "{2}", "draw a card", P1);
        Assert.Equal(("Graveyard,Graveyard", 2), (Zones(game, foe, it), Hand(game, P1)));
    }

    [Fact]
    public void In_Too_Deep_may_sink_a_Clue_itself()
    {
        var game = Start(new Do("Trail"));
        var clue = Put(game, Thing("Trail", "{2}", "Artifact") with { Subtypes = ["Clue"] }, P0);
        Stone(game);
        Play(game, "In Too Deep", "{U}{U}");
        Assert.Equal("Trail", Offer(game));
        Pay(game, clue, "{2}", "draw a card");
        Assert.Equal((Zone.Graveyard, 1), (In(game, clue), Hand(game)));
    }

    [Fact]
    public void Mari_marks_the_creatures_of_an_opponent_that_die_and_her_rogues_cash_them_in()
    {
        var game = Start();
        var it = Play(game, "Mari, the Killing Quill", "{1}{B}{B}");
        var (foe, mine, token) = (Foe(game), Mine(game), Token(game, P1));
        var (rogue, bear) = (Mine(game, name: "Rogue", type: "Rogue"), Mine(game, name: "Bear"));
        foreach (var id in new[] { foe, mine, token }) Dies(game, id);
        Assert.Equal(("Exile,Graveyard", 1), (Zones(game, foe, mine), Counters(game, foe, "hit")));
        Assert.Equal("3/2 Deathtouch; 2/2 Deathtouch; 2/2", Is(game, it, rogue, bear));
        Hit(game, bear, P1, 2);
        Hit(game, rogue, P1, 2, combat: false);
        Assert.Equal((0, 1), (Hand(game), Counters(game, foe, "hit")));
        Hit(game, rogue, P1, 2);
        Assert.Equal((1, 0, "Colorless Artifact Treasure, Colorless Artifact Treasure", Zone.Exile), (Hand(game), Counters(game, foe, "hit"), Made(game), In(game, foe)));
        Hit(game, it, P1, 2);
        Assert.Equal((1, 2), (Hand(game), Tokens(game).Count));
    }

    [Fact]
    public void Mari_leaves_the_hit_counter_when_you_decline()
    {
        var game = Start(new Do(yes: false));
        var it = Enter(game, "Mari, the Killing Quill");
        var foe = Foe(game);
        Dies(game, foe);
        Hit(game, it, P1, 3);
        Assert.Equal((0, 1, 0), (Hand(game), Counters(game, foe, "hit"), Tokens(game).Count));
    }

    [Fact]
    public void Rayami_bleeds_the_dead_and_takes_their_keywords()
    {
        var game = Start();
        var it = Play(game, "Rayami, First of the Fallen", "{1}{B}{G}{U}");
        Assert.Equal("5/4", Is(game, it));
        Put(game, Body("Gone", keywords: "Trample"), P0, Zone.Exile);
        var token = Put(game, Body("Tok", keywords: "Haste") with { IsToken = true }, P1);
        var (angel, other) = (Foe(game, name: "Angel", keywords: "Flying Vigilance Defender"), Mine(game, name: "Snake", keywords: "Deathtouch"));
        Dies(game, token);
        Assert.Equal("5/4", Is(game, it));
        Dies(game, angel);
        Assert.Equal((Zone.Exile, 1, "5/4 Flying,Vigilance"), (In(game, angel), Counters(game, angel, "blood"), Is(game, it)));
        Dies(game, other);
        Assert.Equal((Zone.Exile, "5/4 Deathtouch,Flying,Vigilance"), (In(game, other), Is(game, it)));
        var knight = Put(game, "White Knight", P1);
        Dies(game, knight);
        Assert.True(Has(game, it, "FirstStrike"));
        Turn(game, P1);
        var (black, white) = (Foe(game, name: "Black", cost: "{B}"), Foe(game, name: "White", cost: "{W}"));
        Turn(game, P0);
        Count(game, angel, "blood", -1);
        Declare(game, it);
        Assert.Equal("White", Blocks(game, (black, it), (white, it)));
    }

    [Theory]
    [InlineData("{B}{B}", "4/4 Deathtouch,Flying,Lifelink", "Exile,Exile,Exile,Exile,Graveyard")]
    [InlineData("{4}{B}{B}", "4/4", "Graveyard,Graveyard,Graveyard,Graveyard,Graveyard")]
    public void Soulflayer_takes_the_keywords_of_the_creatures_it_delved(string mana, string now, string zones)
    {
        var game = Start(new Do("Vampire Nighthawk|Ox|Yak", few: mana != "{B}{B}"));
        ObjectId[] dead = [Grave(game, "Vampire Nighthawk"), Grave(game, Body("Ox")), Grave(game, Body("Ox", keywords: "Defender")), Grave(game, Thing("Yak", "{1}", "Artifact") with { Keywords = ["Trample"] }), Grave(game, Body("Elk", keywords: "Trample"))];
        if (mana != "{B}{B}") Say(game, "elve", "");
        var it = As(game, "Soulflayer", mana);
        Assert.Equal((zones, now), (Zones(game, dead), Is(game, it)));
    }

    [Theory]
    [InlineData("{G}", true)]
    [InlineData("{R}", false)]
    public void Dazzling_Theater_gives_your_creature_spells_convoke(string color, bool helps)
    {
        var game = Start();
        var it = Play(game, "Dazzling Theater // Prop Room", "{3}{W}");
        ObjectId[] crew = [Mine(game, cost: color), Mine(game, cost: "{1}"), Mine(game, cost: "{1}")];
        var (beast, charm) = (Held(game, Body("Beast", cost: "{2}{G}")), Held(game, Thing("Charm", "{2}{G}", "Enchantment")));
        Assert.Equal((helps, false), (For(game, beast, ""), For(game, charm, "")));
        if (!helps) return;
        As(game, beast, "");
        Assert.Equal(("TTT", Zone.Battlefield), (Turned(game, crew), In(game, beast)));
        Turn(game, P1, Step.Untap);
        Assert.Equal("TTT", Turned(game, crew));
        Turn(game, P0);
        Unlock(game, it, "{2}{W}", true);
        Turn(game, P1, Step.Untap);
        Assert.Equal("UUU", Turned(game, crew));
    }

    [Fact]
    public void Prop_Room_untaps_your_creatures_in_the_untap_step_of_the_other_player()
    {
        var game = Start();
        Back(game, "Dazzling Theater // Prop Room", "{2}{W}");
        ObjectId[] mine = [Mine(game), Mine(game), Stone(game)];
        Tire(game, mine);
        Assert.False(For(game, Held(game, Body("Beast", cost: "{1}")), ""));
        Turn(game, P1, Step.Untap);
        Assert.Equal("UUT", Turned(game, mine));
    }

    [Theory]
    [InlineData("Foe", "Hand,Battlefield")]
    [InlineData("", "Battlefield,Battlefield")]
    public void Bottomless_Pool_returns_up_to_one_creature_and_Locker_Room_draws_once_a_fight(string target, string zones)
    {
        var game = Start(new Do("Foe"));
        Say(game, "target", target);
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Bottomless Pool // Locker Room", "{U}");
        Assert.Equal(zones, Zones(game, foe, other));
        ObjectId[] mine = [Mine(game), Mine(game, name: "Two")];
        Hit(game, mine[0], P1, 2);
        Assert.Equal(0, Hand(game));
        Unlock(game, it, "{4}{U}", true);
        Assert.Equal(zones, Zones(game, foe, other));
        Turn(game, P0);
        Fight(game, mine);
        Assert.Equal((14, 1), (Life(game, P1), Hand(game)));
        Hit(game, other, P1, 2);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Locker_Room_alone_returns_nothing()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Back(game, "Bottomless Pool // Locker Room", "{4}{U}");
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Hit(game, Mine(game), P1, 2);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Surgical_Suite_raises_a_small_creature_and_Hospital_Room_mends_an_attacker()
    {
        var game = Start(new Do("Three|Mine"));
        var three = Grave(game, Body("Three", cost: "{2}{G}"));
        Grave(game, Body("Four", cost: "{3}{G}"));
        Grave(game, Thing("Gem", "{1}", "Artifact"));
        var it = Play(game, "Surgical Suite // Hospital Room", "{1}{W}");
        Assert.Equal((Zone.Battlefield, "Three", "Four,Gem"), (In(game, three), Offer(game), GraveOf(game)));
        var (mine, home) = (Mine(game), Mine(game, name: "Home"));
        Declare(game, mine);
        Strike(game);
        Assert.Equal(0, Counters(game, mine));
        Turn(game, P0, Step.Untap, Step.Main1);
        Unlock(game, it, "{3}{W}", true);
        Declare(game, mine);
        Assert.Equal(("1,0", "Mine"), (Counted(game, "+1/+1", mine, home), Offer(game)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Otrimi_returns_a_mutate_creature_when_it_connects(bool mutates)
    {
        var game = Start(new Do("Mine|Gemrazer"));
        var card = Held(game, "Otrimi, the Ever-Playful");
        var mine = Mine(game, keywords: "Flying");
        if (mutates) As(game, card, "{1}{B}{G}{U}", "with mutate");
        else As(game, card, "{3}{B}{G}{U}");
        var it = game.State.Battlefield.Single(x => x.Card.Name.StartsWith("Otrimi")).Id;
        Assert.Equal((mutates ? "6/6 Flying,Trample" : "6/6 Trample", mutates ? 1 : 2), (Is(game, it), game.State.Battlefield.Count()));
        var (gem, ox) = (Grave(game, "Gemrazer"), Grave(game, Body("Ox")));
        game.Emit(new SummoningSicknessCleared(P0));
        var wall = Foe(game, 1, 2);
        Turn(game, P0);
        Fight(game, [it], (wall, it));
        Assert.Equal((mutates ? 14 : 16, "Hand,Graveyard", "Gemrazer"), (Life(game, P1), Zones(game, gem, ox), Offer(game)));
        _ = mine;
    }

    [Fact]
    public void Funeral_Room_drains_and_Awakening_Hall_brings_all_creatures_back()
    {
        var game = Start();
        var it = Play(game, "Funeral Room // Awakening Hall", "{2}{B}");
        var (mine, foe) = (Mine(game), Foe(game));
        Dies(game, mine);
        Dies(game, foe);
        Assert.Equal("21:19", Lives(game));
        var (ox, gem) = (Grave(game, Body("Ox")), Grave(game, Thing("Gem", "{1}", "Artifact")));
        Unlock(game, it, "{6}{B}{B}", true);
        Assert.Equal("Battlefield,Battlefield,Graveyard,Graveyard", Zones(game, mine, ox, gem, foe));
    }

    [Fact]
    public void Defiled_Crypt_makes_one_horror_a_turn_when_cards_leave_your_graveyard()
    {
        var game = Start(new Do("Ox"));
        ObjectId[] dead = [Grave(game, Body("Ox")), Grave(game, Body("Elk")), Grave(game, Body("Hog")), Grave(game, Body("Yak"), P1)];
        var it = Play(game, "Defiled Crypt // Cadaver Lab", "{3}{B}");
        game.MoveToZone(dead[3], Zone.Exile);
        Settle(game);
        Assert.Empty(Tokens(game));
        Unlock(game, it, "{B}", true);
        Assert.Equal((Zone.Hand, "Elk,Hog,Ox", "2/2 Black Creature Enchantment Horror"), (In(game, dead[0]), Offer(game), Made(game)));
        game.MoveToZone(dead[1], Zone.Exile);
        Settle(game);
        Assert.Single(Tokens(game));
        Turn(game, P1);
        game.MoveToZone(dead[2], Zone.Exile);
        Settle(game);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData(false, Zone.Library)]
    [InlineData(true, Zone.Graveyard)]
    public void Enigma_Sphinx_cascades_and_goes_third_from_the_top_when_it_dies_under_you(bool stolen, Zone zone)
    {
        var game = Start(second: new Do("Enigma Sphinx"));
        Deck(game, "Forest Hog:2 Deep:1 Elk:1 Yak:1");
        var it = Play(game, "Enigma Sphinx", "{4}{W}{U}{B}");
        Assert.Equal((1, "5/4 Flying", "Deep"), (On(game, "Hog"), Is(game, it), Topmost(game)));
        if (stolen)
        {
            Turn(game, P1);
            As(game, "Threaten", "{2}{R}", by: P1);
        }
        Assert.Equal(stolen ? P1 : P0, Whose(game, it));
        Dies(game, it);
        Assert.Equal((zone, stolen ? -1 : 2), (In(game, it), game.P0().Library.IndexOf(it)));
    }

    [Theory]
    [InlineData("sacrifices")]
    [InlineData("control")]
    public void Midnight_Crusader_Shuttle_makes_the_defender_give_up_a_creature_one_way_or_the_other(string choice)
    {
        var game = Start(new Do("Strong"), new Do("Weak"));
        var it = Play(game, "Midnight Crusader Shuttle", "{4}");
        var mine = Mine(game);
        var (weak, strong) = (Foe(game, 1, 1, "Weak"), Foe(game, 5, 5, "Strong"));
        Pay(game, it, "", "crew");
        Assert.Equal(("3/4 Colorless Artifact Creature Vehicle", true), (Looks(game, it), Tapped(game, mine)));
        Say(game, "Choose one", choice, P1);
        Declare(game, it);
        if (choice == "sacrifices")
        {
            Assert.Equal("Graveyard,Battlefield", Zones(game, weak, strong));
            Strike(game);
            Assert.Equal(17, Life(game, P1));
            return;
        }
        Assert.Equal(("Battlefield,Battlefield", P0, true, true), (Zones(game, weak, strong), Whose(game, strong), Tapped(game, strong), game.State.Object(strong).Attacking));
        Strike(game);
        Assert.Equal(12, Life(game, P1));
        Turn(game, P1);
        Assert.Equal(P1, Whose(game, strong));
    }

    [Theory]
    [InlineData("money", "Colorless Artifact Treasure", "0:0")]
    [InlineData("friends", "1/1 Green White Creature Citizen", "0:0")]
    [InlineData("secrets", "", "1:1")]
    public void Master_of_Ceremonies_shares_what_the_opponent_chooses(string choice, string made, string hands)
    {
        var game = Start(second: new Do(says: choice));
        Play(game, "Master of Ceremonies", "{3}{W}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Tokens(game).Count + Hand(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((made, made, hands), (Made(game).Replace("White Green", "Green White"), Made(game, P1).Replace("White Green", "Green White"), $"{Hand(game)}:{Hand(game, P1)}"));
    }

    [Theory]
    [InlineData("Mine", "lifelink", "1,1,0")]
    [InlineData("Mine", "deathtouch", "1,1,0")]
    [InlineData("Aragorn, Company Leader", "lifelink", "0,0,0")]
    public void Aragorn_takes_a_counter_when_another_bears_the_ring_and_shares_it(string bearer, string kind, string counters)
    {
        var game = Start(new Do(bearer, says: kind));
        var it = Play(game, "Aragorn, Company Leader", "{1}{G}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Say(game, "up to one", "Mine");
        As(game, "Birthday Escape", "{U}");
        Assert.Equal(bearer == "Mine" ? mine : it, game.P0().RingBearer);
        Assert.Equal(counters, Counted(game, kind, it, mine, foe));
        Assert.Equal(0, Counters(game, it, "first strike"));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void Aragorn_shares_one_of_each_kind_of_counter_you_put_on_him(int by, int shared)
    {
        var who = new PlayerId(by);
        var game = Start(new Do("Aragorn, Company Leader"), new Do("Aragorn, Company Leader"));
        var it = Enter(game, "Aragorn, Company Leader");
        var mine = Mine(game);
        Say(game, "target", "Aragorn, Company Leader;Mine");
        As(game, "Battlegrowth", "{G}", by: who);
        Assert.Equal($"1,{shared}", Counted(game, "+1/+1", it, mine));
    }

    [Theory]
    [InlineData("Mine", "Foe", "")]
    [InlineData("", "Foe", "Foe")]
    public void Martha_Jones_slips_by_with_a_friend_when_a_clue_is_sacrificed(string target, string before, string after)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Martha Jones", "{2}{U}");
        Assert.Equal(("3/2", "Colorless Artifact Clue"), (PT(game, it), Made(game)));
        var (mine, foe) = (Mine(game), Foe(game));
        Say(game, "target", target);
        Pay(game, Tokens(game)[0].Id, "{2}", "draw");
        Assert.Equal(1, Hand(game));
        Declare(game, it, mine);
        Assert.Equal("", Blocks(game, (foe, it)));
        Assert.Equal(after, Blocks(game, (foe, mine)));
        Turn(game, P0, Step.Untap);
        Declare(game, it);
        Assert.Equal(before, Blocks(game, (foe, it)));
    }

    [Fact]
    public void Ezio_gives_assassins_freerunning_after_an_assassin_connects()
    {
        var game = Start();
        var it = Play(game, "Ezio Auditore da Firenze", "{1}{B}");
        Assert.Equal("3/2 Menace", Is(game, it));
        var (killer, bear) = (Held(game, Body("Killer", type: "Assassin", cost: "{5}{R}")), Held(game, Body("Hog", cost: "{5}{R}")));
        Hit(game, Mine(game), P1, 1);
        Assert.False(For(game, killer, "{B}{B}", "with freerunning"));
        Hit(game, it, P1, 3);
        Assert.Equal((true, false, false), (For(game, killer, "{B}{B}", "with freerunning"), For(game, killer, "{1}{B}", "with freerunning"), For(game, bear, "{B}{B}")));
        As(game, killer, "{B}{B}", "with freerunning");
        Assert.Equal(Zone.Battlefield, In(game, killer));
        Turn(game, P0);
        Assert.False(For(game, Held(game, Body("Late", type: "Assassin", cost: "{5}{R}")), "{B}{B}", "with freerunning"));
    }

    [Theory]
    [InlineData(13, true, "{W}{U}{B}{R}{G}", true)]
    [InlineData(14, true, "{W}{U}{B}{R}{G}", false)]
    [InlineData(13, false, "{W}{U}{B}{R}{G}", false)]
    [InlineData(13, true, "{W}{U}{B}{R}{R}", false)]
    public void Ezio_ends_a_player_of_ten_life_for_five_colors(int life, bool pays, string pool, bool lost)
    {
        var game = Start(new Do(yes: pays));
        var it = Enter(game, "Ezio Auditore da Firenze");
        Gain(game, life - 20, P1);
        Pool(game, pool);
        Hit(game, it, P1, 3);
        Assert.Equal((lost, lost ? 0 : 5), (game.P1().Lost, game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(false, "3/3,3/3,2/2", "RR")]
    [InlineData(true, "1/1,1/1,2/2", "C")]
    public void Chaos_Moon_counts_the_permanents_each_upkeep(bool even, string sizes, string mana)
    {
        var game = Start();
        Play(game, "Chaos Moon", "{3}{R}");
        ObjectId[] all = [Mine(game, cost: "{R}"), Foe(game, cost: "{1}{R}"), Mine(game)];
        ObjectId[] lands = [Put(game, "Mountain"), Put(game, "Forest"), Put(game, "Mountain", P1)];
        if (even) Stone(game, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(sizes, string.Join(",", all.Select(x => PT(game, x))));
        Assert.Equal((mana, "G"), (Makes(game, lands[0]), Makes(game, lands[1])));
        Turn(game, P0);
        game.Emit(new Untapped(lands[0]));
        Assert.Equal(("2/2,2/2,2/2", "R"), (string.Join(",", all.Select(x => PT(game, x))), Makes(game, lands[0])));
        game.Emit(new Untapped(lands[0]));
        Go(game, Step.Upkeep);
        Assert.Equal((sizes, mana), (string.Join(",", all.Select(x => PT(game, x))), Makes(game, lands[0])));
    }

    [Theory]
    [InlineData("Wall", true)]
    [InlineData("Wall Bear", false)]
    [InlineData("Bear", false)]
    [InlineData("", false)]
    public void Wall_of_Caltrops_bands_with_walls_alone(string others, bool bands)
    {
        var game = Start();
        var it = Play(game, "Wall of Caltrops", "{1}{W}");
        Assert.True(Has(game, it, "Defender"));
        ObjectId[] blockers = [it, .. others.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => Mine(game, 1, 1, x, x))];
        Mine(game, 0, 4, "Idle", "Wall");
        var (foe, second) = (Foe(game, 5, 5), Foe(game, 1, 1, "Second"));
        Turn(game, P1);
        Declare(game, foe, second);
        Blocks(game, [.. blockers.Select(x => (x, foe))]);
        Assert.Equal(bands, Has(game, it, "Banding"));
        Turn(game, P0);
        Assert.False(Has(game, it, "Banding"));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("color", false)]
    [InlineData("type", false)]
    [InlineData("life", false)]
    public void Happily_Ever_After_ends_well_with_five_colors_six_types_and_your_life(string missing, bool won)
    {
        var game = Start();
        Play(game, "Happily Ever After", "{2}{W}");
        Assert.Equal(("25:25", 1, 1), (Lives(game), Hand(game), Hand(game, P1)));
        Mine(game, cost: "{U}{B}{R}");
        if (missing != "color") Mine(game, cost: "{G}");
        Put(game, Body("Green", cost: "{G}"), P1);
        Put(game, "Forest");
        Stone(game);
        Grave(game, Thing("Rune", "{1}", "Instant"));
        Grave(game, Thing("Hex", "{1}", "Sorcery"), missing == "type" ? P1 : P0);
        Gain(game, missing == "life" ? -6 : -5);
        Turn(game, P1, Step.Upkeep);
        Assert.False(game.State.Over);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((won, won ? P0 : null), (game.State.Over, game.State.Winner));
    }

    [Theory]
    [InlineData(1, true, "")]
    [InlineData(2, true, "2/2")]
    [InlineData(3, true, "3/3")]
    [InlineData(3, false, "")]
    [InlineData(4, true, "")]
    [InlineData(7, true, "7/7")]
    [InlineData(9, true, "")]
    public void Zimone_creates_Primo_with_a_prime_number_of_lands(int lands, bool played, string made)
    {
        var game = Start();
        Play(game, "Zimone, All-Questioning", "{1}{G}{U}");
        for (var i = 1; i < lands; i++) Put(game, "Forest");
        if (!played) Put(game, "Forest");
        Turn(game, P0);
        if (played) PlayLand(game, "Forest");
        Put(game, "Forest", P1);
        Go(game, Step.End);
        Assert.Equal(made == "" ? "" : made + " Green Blue Creature Fractal", Made(game).Replace("Blue Green", "Green Blue"));
        if (made == "") return;
        var primo = Tokens(game)[0];
        Assert.Equal(("Primo, the Indivisible", "Legendary", lands), (primo.Card.Name, Now(game, primo.Id).Supertypes.Single(), Counters(game, primo.Id)));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void Graf_Rats_meld_with_your_Midnight_Scavengers(int owner, bool melds)
    {
        var game = Start();
        var it = Play(game, "Graf Rats // Chittering Host", "{1}{B}");
        var scavengers = Put(game, "Midnight Scavengers // Chittering Host", new PlayerId(owner));
        if (owner == 1) As(game, "Threaten", "{2}{R}");
        Assert.Equal(P0, Whose(game, scavengers));
        var (mine, foe) = (Mine(game), Foe(game));
        Go(game, Step.BeginCombat);
        var host = game.State.Battlefield.SingleOrDefault(x => x.Card.Name == "Chittering Host");
        Assert.Equal(melds, host is not null);
        if (!melds) return;
        Assert.Equal(("5/6 Haste,Menace; 3/2 Menace; 2/2", "5/6 Colorless Creature Eldrazi Horror"), (Is(game, host.Id, mine, foe), Looks(game, host.Id)));
        Assert.Equal(3, game.State.Battlefield.Count());
        Turn(game, P1);
        Assert.Equal("5/6 Haste,Menace; 2/2", Is(game, host.Id, mine));
        _ = it;
    }

    [Theory]
    [InlineData("sacrificed")]
    [InlineData("discarded")]
    [InlineData("milled")]
    [InlineData("destroyed")]
    public void Desert_Warfare_returns_deserts_sacrificed_discarded_or_milled_at_your_next_end_step(string how)
    {
        var game = Start(new Do("P0|Desert|Mine"));
        Play(game, "Desert Warfare", "{3}{G}");
        Mine(game);
        ObjectId desert, other;
        if (how == "milled")
        {
            (desert, other) = (Top(game, "Desert"), Top(game, Cards.Basic("Forest")));
            As(game, "Tome Scour", "{U}");
        }
        else if (how == "discarded")
        {
            (desert, other) = (Held(game, "Desert"), Held(game, Cards.Basic("Forest")));
            As(game, "Mind Rot", "{2}{B}");
        }
        else
        {
            (desert, other) = (Put(game, "Desert"), Put(game, "Forest"));
            if (how == "destroyed") { Dies(game, desert); Dies(game, other); }
            else
            {
                Put(game, "Sylvan Safekeeper");
                for (var i = 0; i < 2; i++) Use(game, game.State.Battlefield.Single(x => x.Card.Name == "Sylvan Safekeeper").Id, "sacrifice");
            }
        }
        Assert.Equal("Graveyard,Graveyard", Zones(game, desert, other));
        Turn(game, P1, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, desert));
        Turn(game, P0, Step.End);
        Assert.Equal(how == "destroyed" ? "Graveyard,Graveyard" : "Battlefield,Graveyard", Zones(game, desert, other));
    }

    [Theory]
    [InlineData(4, 0)]
    [InlineData(5, 5)]
    [InlineData(6, 6)]
    public void Desert_Warfare_raises_a_warrior_for_each_of_five_deserts(int deserts, int made)
    {
        var game = Start();
        Enter(game, "Desert Warfare");
        for (var i = 0; i < deserts; i++) Put(game, "Desert");
        Put(game, "Desert", P1);
        Turn(game, P1, Step.BeginCombat);
        Assert.Empty(Tokens(game));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(made, Tokens(game).Count);
        Assert.All(Tokens(game), x => Assert.Equal(("1/1 Haste", "Green,Red,White", "Sand,Warrior"), (Is(game, x.Id), string.Join(",", Now(game, x.Id).Colors.Select(y => y.ToString()).Order()), Kinds(game, x.Id))));
        if (made == 0) return;
        Assert.NotEqual("", Declare(game, Tokens(game)[0].Id));
    }

    [Fact]
    public void Fractal_Tender_increments_wards_and_breeds_each_end_step_it_grew()
    {
        var game = Start(second: new Do("Fractal Tender"));
        var it = Play(game, "Fractal Tender", "{3}{G}{U}");
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal((0, "Shock"), (Damage(game, it), GraveOf(game, P1)));
        Spell(game, "{3}");
        Assert.Equal(0, Counters(game, it));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
        Turn(game, P1);
        Spell(game, "{4}");
        Assert.Equal(1, Counters(game, it));
        Go(game, Step.End);
        Assert.Equal(("3/3 Green Blue Creature Fractal", 3), (Made(game).Replace("Blue Green", "Green Blue"), Counters(game, Tokens(game)[0].Id)));
        Turn(game, P0, Step.End);
        Assert.Single(Tokens(game));
        Turn(game, P1);
        As(game, Held(game, "Battlegrowth", P1), "{G}{2}", by: P1, left: 2);
        Assert.Equal(2, Counters(game, it));
        Go(game, Step.End);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Ginger_crowns_you_and_bakes_in_each_upkeep_while_you_wear_the_crown()
    {
        var game = Start();
        var it = Play(game, "Ginger, Queen of Sweets", "{6}");
        Assert.Equal((P0, "6/4 Colorless Artifact Creature Food Noble"), (game.State.Monarch, Looks(game, it)));
        Turn(game, P1, Step.Upkeep);
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("Gingerbrute", "1/1 Colorless Artifact Creature Food Golem", "1/1 Haste"), (token.Card.Name, Looks(game, token.Id), Is(game, token.Id)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(2, On(game, "Gingerbrute"));
        Pay(game, it, "{2}{T}", "gain 6 life");
        Assert.Equal((Zone.Graveyard, 26), (In(game, it), Life(game)));
        Pay(game, token.Id, "{2}{T}", "gain 3 life");
        Assert.Equal((29, 1), (Life(game), On(game, "Gingerbrute")));
    }

    [Fact]
    public void Ginger_bakes_nothing_once_another_is_the_monarch()
    {
        var game = Start();
        Enter(game, "Ginger, Queen of Sweets");
        var foe = Foe(game);
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal(P1, game.State.Monarch);
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Deep_Sea_Kraken_wakes_as_an_opponent_casts_spells()
    {
        var game = Start();
        var it = Way(game, "Deep-Sea Kraken", "{2}{U}", "suspend");
        Assert.Equal((Zone.Exile, 9), (In(game, it), Counters(game, it, "time")));
        Spell(game, "{1}");
        Assert.Equal(9, Counters(game, it, "time"));
        Spell(game, "{1}", by: P1);
        Assert.Equal(8, Counters(game, it, "time"));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(8, Counters(game, it, "time"));
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal(7, Counters(game, it, "time"));
        Count(game, it, "time", -6);
        Assert.Equal(Zone.Exile, In(game, it));
        Spell(game, "{1}", by: P1);
        Assert.Equal((Zone.Battlefield, "6/6", true), (In(game, it), PT(game, it), Has(game, it, "Haste")));
        var foe = Foe(game);
        Assert.Equal("Deep-Sea Kraken", Declare(game, it));
        Assert.Equal("", Blocks(game, (foe, it)));
    }

    [Fact]
    public void Deep_Sea_Kraken_is_cast_for_ten_and_counts_nothing_unsuspended()
    {
        var game = Start();
        var it = Play(game, "Deep-Sea Kraken", "{7}{U}{U}{U}");
        var idle = Put(game, "Deep-Sea Kraken", P0, Zone.Exile);
        Spell(game, "{1}", by: P1);
        Assert.Equal(("Battlefield,Exile", "6/6", false), (Zones(game, it, idle), PT(game, it), Has(game, it, "Haste")));
    }

    [Fact]
    public void Thousand_Faced_Shadow_sneaks_in_and_copies_another_attacker()
    {
        var game = Start(new Do("Mine|Big"));
        var (mine, big) = (Mine(game), Mine(game, 4, 4, "Big"));
        Foe(game, name: "Idle");
        var it = Held(game, "Thousand-Faced Shadow");
        Declare(game, mine, big);
        Blocks(game);
        Say(game, "target", "Big");
        Pay(game, it, "{2}{U}{U}", "ninjutsu");
        var token = Assert.Single(Tokens(game));
        Assert.Equal((Zone.Hand, "1/1 Flying", "Big", "4/4", "TT"), (In(game, mine), Is(game, it), token.Card.Name, PT(game, token.Id), Turned(game, it, token.Id)));
        Assert.Equal("Big", Offer(game));
        Strike(game);
        Assert.Equal(11, Life(game, P1));
    }

    [Fact]
    public void Thousand_Faced_Shadow_cast_or_put_in_otherwise_copies_nothing()
    {
        var game = Start(new Do("Big"));
        var big = Mine(game, 4, 4, "Big");
        Play(game, "Thousand-Faced Shadow", "{U}");
        Declare(game, big);
        Enter(game, "Thousand-Faced Shadow");
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Glimpse_the_Impossible_spawns_for_the_cards_you_did_not_play()
    {
        var game = Start();
        var cards = Deck(game, "Ox:1 Forest Rune:2:Instant Deep:1");
        Play(game, "Glimpse the Impossible", "{2}{R}");
        Assert.Equal("Exile,Exile,Exile,Library", Zones(game, cards));
        Assert.Equal((true, true), (CanCast(game, cards[1]), CanCast(game, cards[2])));
        As(game, cards[0], "{1}");
        Assert.Empty(Tokens(game));
        Go(game, Step.End);
        Assert.Equal(("Battlefield,Graveyard,Graveyard,Library", "0/1 Colorless Creature Eldrazi Spawn, 0/1 Colorless Creature Eldrazi Spawn"), (Zones(game, cards), Made(game)));
        Assert.Equal(("C", 1), (Makes(game, Tokens(game)[0].Id), Tokens(game).Count));
    }

    [Theory]
    [InlineData(true, "Battlefield,Graveyard,Graveyard,Battlefield,Graveyard")]
    [InlineData(false, "Battlefield,Battlefield,Battlefield,Battlefield,Battlefield")]
    public void Unstable_Glyphbridge_cast_spares_one_small_creature_of_each_player(bool cast, string zones)
    {
        var game = Start(new Do("Small|Weak"), new Do("Meek"));
        ObjectId[] all = [Mine(game, 1, 1, "Small"), Mine(game, 2, 2, "Other"), Foe(game, 5, 5, "Strong"), Foe(game, 1, 1, "Weak"), Foe(game, 2, 2, "Meek")];
        var stone = Stone(game);
        if (cast) Play(game, "Unstable Glyphbridge // Sandswirl Wanderglyph", "{3}{W}{W}");
        else Enter(game, "Unstable Glyphbridge // Sandswirl Wanderglyph");
        Assert.Equal((zones, Zone.Battlefield), (Zones(game, all), In(game, stone)));
        if (cast) Assert.Equal("Other,Small;Meek,Weak", string.Join(";", Offers(game)));
    }

    [Fact]
    public void Unstable_Glyphbridge_is_crafted_into_Sandswirl_Wanderglyph()
    {
        var game = Start(new Do("Gem"));
        var it = Enter(game, "Unstable Glyphbridge // Sandswirl Wanderglyph");
        Assert.False(Offered(game, it, "{3}{W}{W}", "craft"));
        var gem = Grave(game, Thing("Gem", "{1}", "Artifact"));
        OnlyAsASorcery(game, it, "{3}{W}{W}", "craft");
        Pay(game, it, "{3}{W}{W}", "craft");
        var golem = game.State.Battlefield.Single();
        Assert.Equal(("5/3 White Artifact Creature Golem", "5/3 Flying", Zone.Exile), (Looks(game, golem.Id), Is(game, golem.Id), In(game, gem)));
    }

    static ObjectId Wanderglyph(Game game)
    {
        var it = Enter(game, "Unstable Glyphbridge // Sandswirl Wanderglyph");
        Grave(game, Thing("Gem", "{1}", "Artifact"));
        Pay(game, it, "{3}{W}{W}", "craft");
        return game.State.Battlefield.Single(x => x.Card.Name == "Sandswirl Wanderglyph").Id;
    }

    [Theory]
    [InlineData(true, false, "")]
    [InlineData(true, true, "")]
    [InlineData(false, false, "Foe")]
    public void Sandswirl_Wanderglyph_keeps_those_from_attacking_who_cast_in_their_turn(bool theirs, bool gone, string attacks)
    {
        var game = Start(new Do("Gem"));
        var it = Wanderglyph(game);
        var foe = Foe(game);
        if (!theirs) Spell(game, "{1}", by: P1);
        Turn(game, P1, Step.Untap);
        Begin(game, Step.Main1, P1);
        if (theirs) Spell(game, "{1}", by: P1);
        if (gone) Dies(game, it);
        Assert.Equal(attacks, Declare(game, foe));
        Turn(game, P0);
        Turn(game, P1, Step.Untap);
        Assert.Equal("Foe", Declare(game, foe));
    }

    [Fact]
    public void Sandswirl_Wanderglyph_keeps_those_from_casting_who_attacked_you()
    {
        var game = Start(new Do("Gem"));
        var it = Wanderglyph(game);
        var (foe, trick, mine) = (Foe(game), Held(game, Trick(type: "Instant"), P1), Held(game, Trick(type: "Instant")));
        Turn(game, P1, Step.Untap);
        Assert.True(For(game, trick, "{1}", by: P1));
        Declare(game, foe);
        Assert.Equal((false, true), (For(game, trick, "{1}", by: P1), For(game, mine, "{1}")));
        Dies(game, it);
        Assert.True(For(game, trick, "{1}", by: P1));
    }

    [Theory]
    [InlineData(true, "4/1", "4/2")]
    [InlineData(false, "2/1", "2/2")]
    public void Leonardo_sneaking_in_strengthens_your_creatures(bool sneaks, string now, string other)
    {
        var game = Start(new Do("Mine"));
        var (mine, two, foe) = (Mine(game), Mine(game, name: "Two"), Foe(game));
        ObjectId it;
        if (sneaks)
        {
            it = Held(game, "Leonardo, Leader in Blue");
            Assert.False(For(game, it, "{3}{W}{W}", "with sneak"));
            Declare(game, mine, two);
            Blocks(game);
            As(game, it, "{3}{W}{W}", "with sneak");
            Assert.Equal((Zone.Hand, true, true), (In(game, mine), Tapped(game, it), game.State.Object(it).Attacking));
        }
        else
            it = Play(game, "Leonardo, Leader in Blue", "{W}");
        Assert.Equal($"{now}; {other}; 2/2", Is(game, it, two, foe));
        if (sneaks)
        {
            Strike(game);
            Assert.Equal(12, Life(game, P1));
        }
        Pay(game, it, "{1}{W}", "first strike");
        Assert.Equal(now + " FirstStrike", Is(game, it));
        Turn(game, P1);
        Assert.Equal("2/1; 2/2", Is(game, it, two));
    }

    [Theory]
    [InlineData("{2}{G}", 4, 20, false)]
    [InlineData("{2}{G}{2}{U}", 1, 20, false)]
    [InlineData("{2}{G}{1}{B}", 4, 17, true)]
    [InlineData("{2}{G}{2}{U}{1}{B}", 1, 17, true)]
    public void Ana_Battlemage_does_what_its_kickers_pay_for(string mana, int hand, int life, bool tapped)
    {
        var game = Start(new Do("Foe|P1"));
        var foe = Foe(game, 3, 3);
        var spent = Foe(game, name: "Spent");
        Tire(game, spent);
        for (var i = 0; i < 4; i++) Junk(game, P1);
        var it = As(game, "Ana Battlemage", mana);
        Assert.Equal((hand, life, tapped, "2/2", 20), (Hand(game, P1), Life(game, P1), Tapped(game, foe), PT(game, it), Life(game)));
        if (tapped) Assert.Contains("Ana Battlemage,Foe", Offers(game));
    }

    [Theory]
    [InlineData("{G}{4}", "Mine|Other", "7/6; 5/5; 5/5; 2/2", 0)]
    [InlineData("{G}{4}", "Foe", "7/6; 2/2; 2/2; 5/5", 2)]
    [InlineData("{G}{2}", "Mine", "7/6; 5/5; 2/2; 2/2", 0)]
    [InlineData("{G}{4}", "", "7/6; 2/2; 2/2; 2/2", 4)]
    public void Feather_copies_a_spell_for_each_other_creature_paid_for(string mana, string others, string sizes, int left)
    {
        var game = Start(new Do("Feather, Radiant Arbiter"));
        var it = Play(game, "Feather, Radiant Arbiter", "{R}{W}{W}");
        Assert.Equal("4/3 Flying,Lifelink", Is(game, it));
        ObjectId[] all = [it, Mine(game), Mine(game, name: "Other"), Foe(game)];
        Foe(game, name: "Hidden", keywords: "Hexproof");
        Say(game, "Pay {2}", others);
        As(game, Held(game, "Giant Growth"), mana, settle: false, left: mana == "{G}{4}" ? 4 : 2);
        Settle(game);
        Assert.Equal((sizes, left), (string.Join("; ", all.Select(x => PT(game, x))), game.P0().Pool.Total));
        Assert.DoesNotContain("Hidden", Offer(game));
    }

    [Theory]
    [InlineData("Flight", "Feather, Radiant Arbiter", "{U}{2}", 2)]
    [InlineData("Giant Growth", "Mine", "{G}{2}", 0)]
    public void Feather_copies_auras_too_but_no_spell_for_another(string spell, string target, string mana, int flying)
    {
        var game = Start(new Do(target));
        Enter(game, "Feather, Radiant Arbiter");
        ObjectId[] all = [Mine(game), Mine(game, name: "Other")];
        Say(game, "Pay {2}", "Mine");
        As(game, Held(game, spell), mana, settle: false, left: 2);
        Settle(game);
        Assert.Equal((flying == 2, false), (Has(game, all[0], "Flying"), Has(game, all[1], "Flying")));
        Assert.Equal((flying, flying == 2 ? 1 : 0, flying == 2 ? 0 : 2), (game.State.Battlefield.Count(x => x.Card.Name == "Flight"), Tokens(game).Count, game.P0().Pool.Total));
    }

    [Fact]
    public void Luxurious_Locomotive_pays_a_treasure_for_each_of_its_crew()
    {
        var game = Start(new Do("Mine|Two"));
        var it = Play(game, "Luxurious Locomotive", "{5}");
        ObjectId[] crew = [Mine(game), Mine(game, name: "Two"), Mine(game, name: "Three")];
        Pay(game, it, "", "crew");
        Assert.Equal(("TTU", false), (Turned(game, crew), Offered(game, it, "", "crew")));
        Dies(game, crew[0]);
        Assert.Equal("Luxurious Locomotive", Declare(game, it));
        Assert.Equal("Colorless Artifact Treasure, Colorless Artifact Treasure", Made(game));
        Strike(game);
        Assert.Equal(14, Life(game, P1));
        Turn(game, P1);
        Assert.True(Offered(game, it, "", "crew"));
    }

    [Fact]
    public void Mirror_Room_reflects_a_creature_and_Fractured_Realm_doubles_triggers()
    {
        var game = Start(new Do("Mine"));
        var (mine, _) = (Mine(game, 3, 3, type: "Ox"), Foe(game));
        Count(game, mine, "+1/+1", 1);
        var it = Play(game, "Mirror Room // Fractured Realm", "{2}{U}");
        Assert.Equal(("3/3 Green Creature Ox Reflection", "Mine", "Mine"), (Made(game), Tokens(game)[0].Card.Name, Offer(game)));
        Enter(game, "Elvish Visionary");
        Assert.Equal(1, Hand(game));
        Unlock(game, it, "{5}{U}{U}", true);
        Assert.Single(Tokens(game));
        Enter(game, "Elvish Visionary");
        Assert.Equal(3, Hand(game));
        Enter(game, "Elvish Visionary", P1);
        Assert.Equal(1, Hand(game, P1));
    }

    [Fact]
    public void Fractured_Realm_doubles_the_unlocking_of_its_other_door()
    {
        var game = Start(new Do("Mine"));
        Mine(game);
        var it = Back(game, "Mirror Room // Fractured Realm", "{5}{U}{U}");
        Assert.Empty(Tokens(game));
        Unlock(game, it, "{2}{U}", false);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Scriv_binds_a_creature_that_costs_its_controller_two_life_when_it_attacks_you()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Mine(game);
        var it = Play(game, "Scriv, the Obligator", "{2}{W}{B}");
        Assert.Equal("2/3 Deathtouch,Flying", Is(game, it));
        var contract = Assert.Single(Tokens(game));
        Assert.Equal(("Contract", "White Enchantment Aura", foe, "Foe"), (contract.Card.Name, Looks(game, contract.Id), contract.AttachedTo, Offer(game)));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal(("20:18", "2/2"), (Lives(game), PT(game, foe)));
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal(2, On(game, "Contract"));
    }

    [Fact]
    public void Scriv_rewards_the_bound_creature_that_attacks_an_opponent_of_yours()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Enter(game, "Scriv, the Obligator");
        As(game, "Threaten", "{2}{R}");
        Declare(game, foe);
        Assert.Equal(("20:20", "4/2"), (Lives(game), PT(game, foe)));
        Strike(game);
        Assert.Equal("20:16", Lives(game));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Volo_draws_for_the_creature_types_noted_in_his_journal()
    {
        var game = Start();
        var it = Play(game, "Volo, Itinerant Scholar", "{2}{U}");
        var journal = Assert.Single(Tokens(game));
        Assert.Equal(("Volo's Journal", "Colorless Artifact Book", "Legendary", true), (journal.Card.Name, Looks(game, journal.Id), Now(game, journal.Id).Supertypes.Single(), Has(game, journal.Id, "Hexproof")));
        void Draws(int types)
        {
            var hand = Hand(game);
            game.Emit(new Untapped(it));
            Pay(game, it, "{2}{T}");
            Assert.Equal(types, Hand(game) - hand);
        }
        Draws(0);
        foreach (var (types, noted) in new[] { ("Human Wizard", 1), ("Human Wizard", 2), ("Human Wizard", 2), ("Bear", 3) })
        {
            As(game, Body("New", type: types), "{1}{G}");
            Draws(noted);
        }
        Spell(game, "{1}");
        Turn(game, P1);
        As(game, Body("Their", type: "Goblin"), "{1}{G}", by: P1);
        Draws(3);
    }

    [Fact]
    public void Riftmarked_Knight_arrives_with_its_black_shadow_after_three_upkeeps()
    {
        var game = Start();
        var it = Way(game, "Riftmarked Knight", "{1}{W}{W}", "suspend");
        Assert.Equal(3, Counters(game, it, "time"));
        for (var i = 0; i < 2; i++) Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Exile, 0), (In(game, it), Tokens(game).Count));
        Turn(game, P0, Step.Upkeep);
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal((Zone.Battlefield, "2/2 Black Creature Knight", true, true), (In(game, it), Looks(game, token), Has(game, token, "Haste"), Has(game, it, "Haste")));
        Turn(game, P1);
        var (white, black, red) = (Foe(game, 1, 4, "White", cost: "{W}"), Foe(game, 1, 4, "Black", cost: "{B}"), Foe(game, 1, 4, "Red", cost: "{R}"));
        Turn(game, P0, Step.Untap);
        Declare(game, it, token);
        Assert.Equal("Black,Red,White", Blocks(game, (white, it), (black, token), (red, it)) is var all ? string.Join(",", all.Split(',').Order()) : "");
        Assert.Equal("0/3; 0/3; 0/3", string.Join("; ", new[] { white, black, red }.Select(x => PT(game, x))));
    }

    [Fact]
    public void Riftmarked_Knight_and_its_shadow_are_protected_from_each_others_color()
    {
        var game = Start();
        var it = Play(game, "Riftmarked Knight", "{1}{W}{W}");
        Assert.Empty(Tokens(game));
        Way(game, "Riftmarked Knight", "{1}{W}{W}", "suspend");
        for (var i = 0; i < 3; i++) Turn(game, P0, Step.Upkeep);
        var token = Tokens(game)[0].Id;
        var (white, black) = (Foe(game, 1, 4, "White", cost: "{W}"), Foe(game, 1, 4, "Black", cost: "{B}"));
        Turn(game, P0, Step.Untap);
        Declare(game, it, token);
        Assert.Equal("", Blocks(game, (white, token), (black, it)));
    }

    [Theory]
    [InlineData("Rune:1:Instant", true, 0, true)]
    [InlineData("Rune:1:Sorcery", true, 0, true)]
    [InlineData("Rune:1:Instant", false, 0, false)]
    [InlineData("Rune:1:Instant", true, 1, false)]
    [InlineData("Ox:1", true, 0, false)]
    public void Inquisitor_Eisenhorn_summons_Cherubael_for_a_spell_drawn_first(string card, bool reveals, int before, bool comes)
    {
        var game = Start(new Do(yes: reveals));
        Play(game, "Inquisitor Eisenhorn", "{2}{U}{B}");
        Draws(game, before);
        Deck(game, card);
        Draws(game, 1);
        Assert.Equal(comes ? "4/4 Black Creature Demon" : "", Made(game));
        if (comes) Assert.Equal(("Cherubael", "4/4 Flying", "Legendary"), (Tokens(game)[0].Card.Name, Is(game, Tokens(game)[0].Id), Now(game, Tokens(game)[0].Id).Supertypes.Single()));
    }

    [Fact]
    public void Inquisitor_Eisenhorn_investigates_as_many_times_as_the_damage()
    {
        var game = Start();
        var it = Enter(game, "Inquisitor Eisenhorn");
        Hit(game, it, P1, 3);
        Assert.Equal("Colorless Artifact Clue, Colorless Artifact Clue, Colorless Artifact Clue", Made(game));
        Hit(game, it, P1, 3, combat: false);
        Assert.Equal(3, Tokens(game).Count);
    }

    [Theory]
    [InlineData(true, "1-1", 1)]
    [InlineData(false, "0-0", 0)]
    public void Veronica_discards_to_draw_as_she_attacks(bool yes, string flow, int junk)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Veronica, Dissident Scribe", "{2}{R}");
        Assert.Equal("3/3 Menace", Is(game, it));
        Junk(game);
        Declare(game, it);
        Assert.Equal((flow, junk), (Flow(game), On(game, "Junk")));
    }

    [Fact]
    public void Veronica_makes_junk_of_the_first_nonland_discard_each_turn()
    {
        var game = Start();
        Enter(game, "Veronica, Dissident Scribe");
        void Discards(params CardDefinition[] cards)
        {
            foreach (var card in cards) Held(game, card);
            As(game, "Mind Rot", "{2}{B}", by: P0);
        }
        Of(game).Picks["target"] = "P0";
        Discards(Cards.Basic("Forest"), Cards.Basic("Forest"));
        Assert.Empty(Tokens(game));
        Discards(Trick(), Cards.Basic("Forest"));
        Assert.Equal("Colorless Artifact Junk", Made(game));
        Discards(Trick(), Trick());
        Assert.Single(Tokens(game));
        Turn(game, P0);
        Discards(Trick(), Trick());
        Assert.Equal(2, Tokens(game).Count);
        var top = Top(game, Body("Ox", cost: "{1}"));
        Pay(game, Tokens(game)[0].Id, "{T}");
        Assert.Equal((Zone.Exile, true, 1), (In(game, top), For(game, top, "{1}"), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Bonesplitter")]
    [InlineData("Flight")]
    public void Dogmeat_digs_up_an_aura_or_equipment_and_fetches_junk_for_each_dressed_attacker(string found)
    {
        var game = Start(new Do(found));
        Grave(game, "Flight");
        Deck(game, "Ox:1 Forest Ox:1 Ox:1");
        Top(game, "Bonesplitter");
        var it = Play(game, "Dogmeat, Ever Loyal", "{R}{G}{W}");
        Assert.Equal((found, 5, "Bonesplitter,Flight"), (HandOf(game), game.P0().Graveyard.Count, Offer(game)));
        var (mine, other, bare) = (Mine(game), Mine(game, name: "Other"), Mine(game, name: "Bare"));
        Wear(game, "Flight", mine, P1);
        Wear(game, "Bonesplitter", other);
        Wear(game, "Flight", Mine(game, name: "Home"));
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, mine, other, bare, it);
        Assert.Equal("Colorless Artifact Junk, Colorless Artifact Junk", Made(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Overlord_of_the_Hauntwoods_leaves_lands_that_are_everywhere(bool impending)
    {
        var game = Start();
        var it = impending ? Way(game, "Overlord of the Hauntwoods", "{1}{G}{G}", "with impending") : Play(game, "Overlord of the Hauntwoods", "{3}{G}{G}");
        var land = Assert.Single(Tokens(game));
        Assert.Equal(("Everywhere", "Colorless Land Forest Island Mountain Plains Swamp", true), (land.Card.Name, Looks(game, land.Id), land.Tapped));
        Assert.Equal((5, 0), (TapsFor(game, land.Id).Length, Now(game, land.Id).Supertypes.Count()));
        Assert.Equal((impending ? 4 : 0, !impending), (Counters(game, it, "time"), Now(game, it).IsCreature));
        for (var i = 0; impending && i < 4; i++) Turn(game, P0, Step.End);
        Turn(game, P0);
        Assert.Equal("6/5 Green Creature Enchantment Avatar Horror", Looks(game, it));
        Declare(game, it);
        Assert.Equal(2, On(game, "Everywhere"));
    }

    [Fact]
    public void Twilight_Diviner_copies_the_first_creature_out_of_a_graveyard_each_turn()
    {
        var game = Start(new Do("Ann"));
        Deck(game, "Forest Ox:1 Deep:1");
        Play(game, "Twilight Diviner", "{2}{B}");
        Assert.Equal("2", Scried(game, surveil: true));
        Mine(game);
        Settle(game);
        As(game, Body("Cast"), "{1}{G}");
        Assert.Empty(Tokens(game));
        foreach (var name in new[] { "Ann", "Bob", "Cid" }) Grave(game, Body(name, 3, 3));
        As(game, "Zombify", "{3}{B}");
        Assert.Equal(("3/3 Green Creature Bear", "Ann"), (Made(game), Tokens(game)[0].Card.Name));
        Say(game, "", "Bob");
        As(game, "Zombify", "{3}{B}");
        Assert.Equal((1, 1), (Tokens(game).Count, On(game, "Bob")));
        Turn(game, P0);
        Of(game).Picks.Clear();
        Say(game, "target", "Cid");
        As(game, "Zombify", "{3}{B}");
        Assert.Equal((2, 2), (Tokens(game).Count, On(game, "Cid")));
    }

    [Fact]
    public void Twilight_Diviner_copies_a_creature_cast_from_a_graveyard()
    {
        var game = Start();
        Enter(game, "Twilight Diviner");
        Mine(game, type: "Zombie");
        Settle(game);
        As(game, Grave(game, "Gravecrawler"), "{B}");
        Assert.Equal(2, On(game, "Gravecrawler"));
        var theirs = Grave(game, Body("Foe"), P1);
        Turn(game, P1);
        Say(game, "target", "Foe", P1);
        As(game, "Zombify", "{3}{B}", by: P1);
        Assert.Equal((Zone.Battlefield, 1), (In(game, theirs), Tokens(game).Count));
    }

    [Fact]
    public void Ellivere_makes_another_creature_virtuous_and_draws_when_it_connects()
    {
        var game = Start(new Do("Mine"));
        var (mine, two) = (Mine(game), Mine(game, name: "Two"));
        Charm(game);
        Charm(game, P1);
        var it = Play(game, "Ellivere of the Wild Court", "{2}{G}{W}");
        var role = Assert.Single(Tokens(game));
        Assert.Equal((mine, "4/4; 4/4; 2/2", "Mine,Two"), (role.AttachedTo, Is(game, it, mine, two), Offer(game)));
        Assert.Equal("Colorless Enchantment Aura Role", Looks(game, role.Id));
        Hit(game, mine, P1, 1);
        Hit(game, two, P1, 1);
        Assert.Equal(1, Hand(game));
        Declare(game, it);
        Assert.Equal((1, "4/4; 4/4"), (Tokens(game).Count, Is(game, it, mine)));
        Assert.NotEqual(role.Id, Tokens(game)[0].Id);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 2)]
    [InlineData(3, 4)]
    public void Heart_of_Bogardan_burns_for_twice_its_age_less_two_when_unpaid(int age, int x)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Heart of Bogardan", "{2}{R}{R}");
        ObjectId[] all = [Foe(game, 9, 9), Foe(game, 9, 9), Mine(game, 9, 9)];
        Count(game, it, "age", age - 1);
        Go(game, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, 20 - x, 20, $"{x},{x},0"), (In(game, it), Life(game, P1), Life(game), string.Join(",", all.Select(y => Damage(game, y)))));
    }

    [Fact]
    public void Heart_of_Bogardan_paid_for_does_nothing()
    {
        var game = Start(new Do("P1"));
        var it = Enter(game, "Heart of Bogardan");
        var foe = Foe(game, 9, 9);
        Count(game, it, "age", 1);
        for (var i = 0; i < 4; i++) Put(game, "Mountain");
        Go(game, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 2, 0, 20), (In(game, it), Counters(game, it, "age"), Damage(game, foe), Life(game, P1)));
    }

    [Fact]
    public void Heart_of_Bogardan_burns_a_planeswalker_and_the_creatures_beside_it()
    {
        var game = Start(new Do("Jace Beleren"));
        var it = Enter(game, "Heart of Bogardan");
        var (foe, jace) = (Foe(game, 9, 9), Walker(game, "Jace Beleren", 5, P1));
        Count(game, it, "age", 1);
        Go(game, Step.Upkeep);
        Assert.Equal((3, 2, 20, "Jace Beleren,P0,P1"), (Loyalty(game, jace), Damage(game, foe), Life(game, P1), Offer(game)));
    }

    [Fact]
    public void Fathom_Fleet_Swordjack_fires_for_each_artifact_and_returns_by_encore()
    {
        var game = Start();
        var it = Play(game, "Fathom Fleet Swordjack", "{3}{R}");
        Stone(game);
        Stone(game);
        Stone(game, P1);
        Declare(game, it);
        Assert.Equal(18, Life(game, P1));
        Strike(game);
        Assert.Equal(14, Life(game, P1));
        Dies(game, it);
        Begin(game, Step.Main2);
        Pay(game, it, "{5}{R}", "encore");
        var token = Assert.Single(Tokens(game));
        Assert.Equal((Zone.Exile, "4/3", true), (In(game, it), PT(game, token.Id), Has(game, token.Id, "Haste")));
        Fight(game, []);
        Assert.Equal(8, Life(game, P1));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("P1", "20:18")]
    [InlineData("P0", "19:20")]
    public void Anathemancer_punishes_nonbasic_lands(string target, string lives)
    {
        var game = Start(new Do(target));
        foreach (var land in new[] { "Desert", "Ramunap Ruins", "Plains" }) Tap(game, Put(game, land, P1));
        foreach (var land in new[] { "Desert", "Forest" }) Tap(game, Put(game, land));
        var it = Play(game, "Anathemancer", "{1}{B}{R}");
        Assert.Equal((lives, "2/2"), (Lives(game), PT(game, it)));
        if (target == "P0") return;
        Dies(game, it);
        Pay(game, it, "{5}{B}{R}", "unearth");
        Assert.Equal(("20:16", Zone.Battlefield, true), (Lives(game), In(game, it), Has(game, it, "Haste")));
        Go(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Roaring_Furnace_burns_for_your_hand_and_Steaming_Sauna_fills_it()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 9, 9);
        Mine(game);
        for (var i = 0; i < 3; i++) Junk(game);
        Junk(game, P1);
        var it = Play(game, "Roaring Furnace // Steaming Sauna", "{1}{R}");
        Assert.Equal((3, "Foe"), (Damage(game, foe), Offer(game)));
        for (var i = 0; i < 6; i++) Junk(game);
        Go(game, Step.End);
        Assert.Equal(9, Hand(game));
        Turn(game, P1);
        Assert.Equal(7, Hand(game));
        Turn(game, P0);
        Unlock(game, it, "{3}{U}{U}", true);
        Go(game, Step.End);
        Assert.Equal(8, Hand(game));
        Turn(game, P1, Step.End);
        Assert.Equal((8, 9), (Hand(game), Hand(game) + Hand(game, P1)));
    }

    [Fact]
    public void Steaming_Sauna_alone_burns_nobody()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 9, 9);
        Junk(game);
        Back(game, "Roaring Furnace // Steaming Sauna", "{3}{U}{U}");
        Assert.Equal(0, Damage(game, foe));
    }

    [Fact]
    public void Glassworks_burns_a_creature_and_Shattered_Yard_each_opponent()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game, 5, 5), Foe(game, 5, 5, "Other"));
        Mine(game);
        var it = Play(game, "Glassworks // Shattered Yard", "{2}{R}");
        Assert.Equal((4, 0, "Foe,Other"), (Damage(game, foe), Damage(game, other), Offer(game)));
        Go(game, Step.End);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0);
        Unlock(game, it, "{4}{R}", true);
        Turn(game, P1, Step.End);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0, Step.End);
        Assert.Equal("20:19", Lives(game));
    }

    [Theory]
    [InlineData("Foe|P1|Jace Beleren", "1,1,1")]
    [InlineData("Foe|Jace Beleren", "1,0,1")]
    [InlineData("P1", "0,1,0")]
    [InlineData("", "0,0,0")]
    public void Volatile_Arsonist_singes_up_to_one_of_each(string targets, string damage)
    {
        var game = Start();
        var (foe, jace) = (Foe(game, 9, 9), Walker(game, "Jace Beleren", 5, P1));
        var it = Play(game, "Volatile Arsonist // Dire-Strain Anarchist", "{3}{R}{R}");
        Assert.Equal("4/4 Haste,Menace", Is(game, it));
        Say(game, "target", targets);
        Declare(game, it);
        Assert.Equal(damage, $"{Damage(game, foe)},{20 - Life(game, P1)},{5 - Loyalty(game, jace)}");
    }

    [Fact]
    public void Dire_Strain_Anarchist_scorches_by_night_and_turns_back_by_day()
    {
        var game = Start();
        var (foe, jace) = (Foe(game, 9, 9), Walker(game, "Jace Beleren", 5, P1));
        var it = Enter(game, "Volatile Arsonist // Dire-Strain Anarchist");
        Dawn(game, P1);
        Assert.Equal("5/5 Haste,Menace", Is(game, it));
        Spell(game, "{1}", by: P1);
        Dawn(game, P0);
        Say(game, "target", "Foe|P1|Jace Beleren");
        Declare(game, it);
        Assert.Equal("2,2,2", $"{Damage(game, foe)},{20 - Life(game, P1)},{5 - Loyalty(game, jace)}");
        game.Emit(new CombatEnded());
        Begin(game, Step.Main2);
        Spell(game, "{1}");
        Spell(game, "{1}");
        Dawn(game, P1);
        Assert.Equal("4/4 Haste,Menace", Is(game, it));
    }

    [Theory]
    [InlineData("", "Two,One")]
    [InlineData("Flying", "One,Two")]
    public void Sorrows_Path_makes_two_blockers_trade_places_if_each_could(string evasion, string blocked)
    {
        var game = Start(new Do("Left|Right"));
        var (one, two, home) = (Mine(game, 1, 5, "One", keywords: evasion), Mine(game, 1, 5, "Two"), Mine(game, 1, 5, "Home"));
        var (left, right) = (Foe(game, 1, 5, "Left", keywords: "Reach"), Foe(game, 1, 5, "Right"));
        var idle = Foe(game, name: "Idle");
        var it = PlayLand(game, "Sorrow's Path");
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, one, two);
        Assert.Equal("Left,Right", Blocks(game, (left, one), (right, two)));
        Use(game, it);
        Assert.Equal(("18:20", "2,2,2,0,0"), (Lives(game), string.Join(",", new[] { one, two, home, left, right }.Select(x => Damage(game, x)))));
        Assert.Equal(blocked, string.Join(",", new[] { left, right }.Select(x => game.State.Object(game.State.Object(x).Blocking.Value).Card.Name)));
        Assert.Equal("Left,Right", Offer(game));
        Strike(game);
        Assert.Equal((20, "3,3", "1,1"), (Life(game, P1), $"{Damage(game, one)},{Damage(game, two)}", $"{Damage(game, left)},{Damage(game, right)}"));
        game.Emit(new Untapped(it));
        Tire(game, it);
        Settle(game);
        Assert.Equal(16, Life(game));
        _ = idle;
    }

    [Theory]
    [InlineData("Unexpected Fangs", "{1}{B}", "1,1", "1,1")]
    [InlineData("Might Beyond Reason", "{3}{G}", "2,0", "1,0")]
    public void Aragorn_shares_every_kind_he_got_and_one_of_each(string spell, string mana, string his, string shared)
    {
        var game = Start();
        var it = Enter(game, "Aragorn, Company Leader");
        var mine = Mine(game);
        Say(game, "target", "Aragorn, Company Leader;Mine");
        As(game, spell, mana);
        string Both(ObjectId id) => $"{Counters(game, id)},{Counters(game, id, "lifelink")}";
        Assert.Equal((his, shared, 2), (Both(it), Both(mine), Offers(game).Count));
    }

    [Fact]
    public void Rayami_learns_nothing_from_a_dead_vehicle_and_the_very_kind_of_hexproof()
    {
        var game = Start(second: new Do("Rayami, First of the Fallen"));
        var it = Enter(game, "Rayami, First of the Fallen");
        var skiff = Put(game, "Sky Skiff");
        Mine(game);
        Use(game, skiff, "crew");
        Dies(game, skiff);
        Assert.Equal((Zone.Exile, 1, "5/4"), (In(game, skiff), Counters(game, skiff, "blood"), Is(game, it)));
        Dies(game, Put(game, "Knight of Malice", P1));
        Assert.True(Has(game, it, "FirstStrike"));
        As(game, "Swords to Plowshares", "{W}", by: P1);
        Assert.Equal((Zone.Battlefield, "Mine"), (In(game, it), Offer(game, who: P1)));
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal(2, Damage(game, it));
    }

    [Fact]
    public void Chaos_Moon_passes_over_red_creatures_that_come_later_and_floods_the_other_player_too()
    {
        var game = Start();
        Enter(game, "Chaos Moon");
        Put(game, "Mountain", P1);
        var red = Mine(game, cost: "{R}");
        Turn(game, P1, Step.Upkeep);
        var late = Mine(game, cost: "{R}");
        Assert.Equal("3/3; 2/2", Is(game, red, late));
        As(game, Held(game, "Lightning Bolt", P1), "", by: P1, settle: false, left: 1);
        Assert.Equal("R", Pooled(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Desert_Warfare_returns_only_what_is_still_in_the_graveyard(bool gone)
    {
        var game = Start(new Do("Desert|P0"));
        Enter(game, "Desert Warfare");
        var (one, two) = (Put(game, "Desert"), Put(game, "Desert"));
        ObjectId[] keepers = [Put(game, "Sylvan Safekeeper"), Put(game, "Sylvan Safekeeper")];
        foreach (var it in keepers) Use(game, it, "sacrifice");
        Assert.Equal("Graveyard,Graveyard", Zones(game, one, two));
        if (gone) game.MoveToZone(one, Zone.Exile);
        Go(game, Step.End);
        Assert.Equal(gone ? "Exile,Battlefield" : "Battlefield,Battlefield", Zones(game, one, two));
        Turn(game, P0, Step.End);
        Assert.Equal(gone ? "Exile,Battlefield" : "Battlefield,Battlefield", Zones(game, one, two));
    }

    [Fact]
    public void Sandswirl_Wanderglyph_guards_your_planeswalkers_as_well()
    {
        var game = Start(new Do("Gem"));
        Wanderglyph(game);
        var jace = Walker(game, "Jace Beleren", 9);
        var (foe, trick) = (Foe(game), Held(game, Trick(type: "Instant"), P1));
        Of(game, P1).Raids = jace;
        Turn(game, P1, Step.Untap);
        Assert.Equal("Foe", Declare(game, foe));
        Assert.False(For(game, trick, "{1}", by: P1));
        Strike(game);
        Assert.Equal((7, 20), (Loyalty(game, jace), Life(game)));
        Turn(game, P1, Step.Untap);
        Begin(game, Step.Main1, P1);
        As(game, trick, "{1}", by: P1);
        Assert.Equal("", Declare(game, foe));
    }

    [Fact]
    public void Unstable_Glyphbridge_destroys_all_of_a_player_without_a_small_creature()
    {
        var game = Start(new Do("Small"));
        ObjectId[] all = [Mine(game, 2, 2, "Small"), Foe(game, 3, 1), Foe(game, 4, 4)];
        Play(game, "Unstable Glyphbridge // Sandswirl Wanderglyph", "{3}{W}{W}");
        Assert.Equal("Battlefield,Graveyard,Graveyard", Zones(game, all));
    }

    [Theory]
    [InlineData("Ann")]
    [InlineData("Bob")]
    [InlineData("Cid")]
    public void Twilight_Diviner_copies_the_one_you_choose_of_several_raised_at_once(string wants)
    {
        var game = Start(new Do(wants));
        Enter(game, "Twilight Diviner");
        foreach (var name in new[] { "Ann", "Bob", "Cid" }) Grave(game, Body(name));
        As(game, "Raise the Past", "{2}{W}{W}");
        Assert.Equal(wants, Assert.Single(Tokens(game)).Card.Name);
    }

    [Theory]
    [InlineData("Ann")]
    [InlineData("Bob")]
    public void Orvar_copies_the_one_you_choose_of_those_the_spell_is_aimed_at(string wants)
    {
        var game = Start();
        Enter(game, "Orvar, the All-Form");
        foreach (var name in new[] { "Ann", "Bob" }) Mine(game, name: name);
        Say(game, "token", wants);
        Say(game, "target", "Ann|Bob");
        As(game, "Symbiosis", "{1}{G}");
        Assert.Equal(wants, Assert.Single(Tokens(game)).Card.Name);
    }

    [Theory]
    [InlineData("Bold Plagiarist", 1, 1, 0)]
    [InlineData("All Will Be One", 0, 0, 2)]
    public void Counters_of_two_kinds_put_at_once_are_told_of_once(string card, int plain, int lifelink, int lost)
    {
        var game = Start();
        var it = Enter(game, card);
        var theirs = card == "Bold Plagiarist";
        var on = theirs ? Foe(game) : Mine(game);
        Say(game, "target", $"{(theirs ? "Foe" : "Mine")};P1", theirs ? P1 : P0);
        As(game, "Unexpected Fangs", "{1}{B}", by: theirs ? P1 : P0);
        Assert.Equal((1, 1), (Counters(game, on), Counters(game, on, "lifelink")));
        Assert.Equal((plain, lifelink, 20 - lost), (Counters(game, it), Counters(game, it, "lifelink"), Life(game, P1)));
    }

    [Fact]
    public void Haldan_plays_only_what_you_exiled_yourself()
    {
        var game = Start();
        var theirs = Put(game, "Pako, Arcane Retriever", P1);
        Settle(game);
        var (rune, hex) = (Top(game, Trick()), Top(game, Trick(name: "Hex"), P1));
        Turn(game, P1, Step.Untap);
        Declare(game, theirs);
        foreach (var card in new[] { rune, hex })
            if (Counters(game, card, "fetch") == 0) Count(game, card, "fetch", 1);
        Enter(game, "Haldan, Avid Arcanist");
        Turn(game, P0);
        Assert.Equal(("Exile,Exile", false, false), (Zones(game, rune, hex), CanCast(game, rune), CanCast(game, hex)));
    }

    [Fact]
    public void Timber_Paladin_shrinks_by_what_comes_after_it()
    {
        var game = Start(new Do("Timber Paladin"));
        var it = Enter(game, "Timber Paladin");
        Wear(game, "Flight", it);
        As(game, "Diminish", "{U}");
        Assert.Equal("1/1 Flying", Is(game, it));
        Wear(game, "Flight", it);
        Assert.Equal("1/1 Flying,Vigilance", Is(game, it));
        Turn(game, P1);
        Assert.Equal("5/5 Flying,Vigilance", Is(game, it));
    }

    [Fact]
    public void Kili_pays_for_the_second_equip_even_when_the_first_was_paid()
    {
        var game = Start(new Do("Mine"));
        Enter(game, "Kíli the Resourceful");
        Mine(game);
        var (blade, scimitar) = (Put(game, "Bonesplitter"), Put(game, "Leonin Scimitar"));
        Settle(game);
        Dies(game, Enter(game, "Ornithopter"));
        Assert.True(Offered(game, scimitar, "", "equip"));
        Use(game, blade, "equip");
        Assert.False(Offered(game, blade, "", "equip"));
        Assert.False(Offered(game, scimitar, "", "equip"));
    }
}
