using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 046: spells that count, tap and untap, "unless" payments, and rules about who may block, attack and cast.</summary>
public sealed class Parcel046Tests : CardPlay
{
    static CardDefinition Flier(string name) => Creature(name) with { Keywords = ["Flying"] };

    static bool Tapped(Game game, ObjectId id) => game.State.Object(id).Tapped;

    static PlayerId Of(Game game, ObjectId id) => game.State.Object(id).Controller;

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static ObjectId PutTapped(Game game, CardDefinition card, PlayerId owner)
    {
        var id = Put(game, card, owner);
        game.Tap(id);
        return id;
    }

    /// <summary>The untap step of a new turn of <paramref name="player"/>.</summary>
    static void Untaps(Game game, PlayerId player)
    {
        Next(game, player, Step.Untap);
        Combat(game, Step.Untap, []);
    }

    /// <summary>Casts one face of a card with two.</summary>
    static ObjectId CastFace(Game game, string card, bool back = true)
    {
        var id = Put(game, card, P0, Zone.Hand);
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == id && x.Alternative == Game.BackFaceCast == back), P0);
        Settle(game);
        return id;
    }

    /// <summary>Which of the blocks asked for the engine lets happen, by the names of the blockers.</summary>
    static string Blocks(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, attackers, blocks);
        return string.Join(",", blocks.Where(x => game.State.Object(x.Blocker).Blocks(x.Attacker)).Select(x => game.State.Object(x.Blocker).Card.Name));
    }

    static bool Blocks(Game game, ObjectId blocker, ObjectId attacker) => Blocks(game, [attacker], (blocker, attacker)) != "";

    static bool Attacks(Game game, ObjectId attacker)
    {
        Combat(game, Step.BeginCombat, [attacker]);
        Combat(game, Step.DeclareAttackers, [attacker]);
        return game.State.Object(attacker).Attacking;
    }

    static int Poison(Game game, PlayerId of) => game.State.Player(of).Poison;

    [Fact]
    public void Riding_the_Dilu_Horse_lasts_for_good()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0);
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Riding the Dilu Horse");
        Assert.Equal(("4/4", true), (PT(game, mine), Has(game, mine, "Horsemanship")));
        Next(game, P1);
        Next(game, P0);
        Fight(game, [mine], (foe, mine));
        Assert.Equal(("4/4", 16), (PT(game, mine), Life(game, P1)));
    }

    [Theory]
    [InlineData("Mine|Fish", 1, 1)]
    [InlineData("Fish", 0, 2)]
    [InlineData("Mine", 1, 0)]
    public void River_Heralds_Boon_may_count_twice_on_one_merfolk(string wants, int mine, int fish)
    {
        var game = Start(new Do(wants, few: true));
        var bear = Put(game, Creature("Mine"), P0);
        var merfolk = Put(game, Creature("Fish", type: "Merfolk"), wants == "Mine" ? P1 : P0);
        if (wants == "Mine") Dies(game, merfolk);
        Cast(game, "River Heralds' Boon");
        Assert.Equal((mine, fish), (Counters(game, bear), Counters(game, merfolk)));
    }

    [Fact]
    public void Seeds_of_Strength_may_all_fall_on_one_creature()
    {
        var game = Start(new Do("Mine"));
        var (one, two) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Other"), P0));
        Cast(game, "Seeds of Strength");
        Assert.Equal(("5/5", "2/2"), (PT(game, one), PT(game, two)));
    }

    [Fact]
    public void Lifecrafters_Gift_counts_the_target_twice_and_those_with_a_counter()
    {
        var game = Start(new Do("Target"));
        var target = Put(game, Creature("Target"), P0);
        var grown = Put(game, Creature("Grown"), P0);
        var plain = Put(game, Creature("Plain"), P0);
        var rock = Put(game, Thing("Rock", "{2}", "Artifact"), P0);
        var foe = Put(game, Creature("Foe"), P1);
        foreach (var id in new[] { grown, rock, foe }) Count(game, id, "+1/+1", 1);
        Cast(game, "Lifecrafter's Gift");
        Assert.Equal([2, 2, 0, 1, 1], new[] { target, grown, plain, rock, foe }.Select(x => Counters(game, x)));
    }

    [Theory]
    [InlineData("Incremental Growth", "+1/+1")]
    [InlineData("Incremental Blight", "-1/-1")]
    public void Incremental_Growth_and_Blight_count_one_two_three_on_three_targets(string card, string kind)
    {
        var game = Start(new Do("A|B|C"));
        var a = Put(game, Creature("A", 5, 5), P0);
        var b = Put(game, Creature("B", 5, 5), P1);
        var held = Put(game, card, P0, Zone.Hand);
        Assert.False(CanCast(game, held));
        var c = Put(game, Creature("C", 5, 5), P1);
        Cast(game, card);
        Assert.Equal([1, 2, 3], new[] { a, b, c }.Select(x => Counters(game, x, kind)));
        Assert.Equal(kind == "+1/+1" ? "8/8" : "2/2", PT(game, c));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Burst_of_Strength_counts_and_untaps(bool tapped)
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0);
        var other = PutTapped(game, Creature("Other"), P0);
        if (tapped) game.Tap(mine);
        Cast(game, "Burst of Strength", each: 1);
        Assert.Equal((1, false, true), (Counters(game, mine), Tapped(game, mine), Tapped(game, other)));
    }

    [Fact]
    public void Mark_of_Mutiny_borrows_and_leaves_its_counter()
    {
        var game = Start(new Do("Foe"));
        var foe = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(foe, Creature("Foe"), P1, P1, Zone.Hand)));
        game.MoveToZone(foe, Zone.Battlefield, P1);
        game.Tap(foe);
        Cast(game, "Mark of Mutiny");
        Assert.Equal((P0, false, true, "3/3"), (Of(game, foe), Tapped(game, foe), Has(game, foe, "Haste"), PT(game, foe)));
        Fight(game, [foe]);
        Assert.Equal(17, Life(game, P1));
        Next(game, P1);
        Assert.Equal((P1, 1, false), (Of(game, foe), Counters(game, foe), Has(game, foe, "Haste")));
    }

    [Theory]
    [InlineData("Chandra Nalaar", "Graveyard,Battlefield,Battlefield")]
    [InlineData("Foe", "Battlefield,Graveyard,Battlefield")]
    [InlineData("Rock", "Battlefield,Graveyard,Battlefield")]
    public void Vraskas_Fall_takes_what_the_opponent_chooses_and_poisons(string wants, string zones)
    {
        var game = Start(second: new Do(wants == "Rock" ? "Rock|Foe" : wants));
        var walker = Enter(game, "Chandra Nalaar", P1);
        var foe = Put(game, Creature("Foe"), P1);
        var rock = Put(game, Thing("Rock", "{2}", "Artifact"), P1);
        var mine = Put(game, Bear, P0);
        Cast(game, "Vraska's Fall");
        Assert.Equal((zones, 1, 0, Zone.Battlefield), (Zones(game, walker, foe, rock), Poison(game, P1), Poison(game, P0), In(game, mine)));
    }

    [Fact]
    public void Vraskas_Fall_poisons_who_has_nothing_to_sacrifice()
    {
        var game = Start();
        Cast(game, "Vraska's Fall");
        Assert.Equal(1, Poison(game, P1));
    }

    [Theory]
    [InlineData("A|B", true, true)]
    [InlineData("A", true, false)]
    [InlineData("", false, false)]
    public void Out_Cold_stuns_up_to_two_and_cant_be_countered(string wants, bool first, bool second)
    {
        var game = Start(new Do(wants, few: true));
        var a = Put(game, Creature("A"), P1);
        var b = Put(game, Creature("B"), P1);
        Cast(game, "Out Cold", settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal((first, second, first ? 1 : 0, second ? 1 : 0), (Tapped(game, a), Tapped(game, b), Counters(game, a, "stun"), Counters(game, b, "stun")));
        Assert.Equal("Clue", string.Join(",", Tokens(game).Select(x => x.Card.Name)));
        Untaps(game, P1);
        Assert.Equal((first, 0), (Tapped(game, a), Counters(game, a, "stun")));
    }

    [Fact]
    public void Freeze_in_Place_stuns_for_three_untap_steps_and_scries()
    {
        var game = Start(new Do("Mine|Foe"));
        var mine = Put(game, Creature("Mine"), P0);
        var foe = PutTapped(game, Creature("Foe"), P1);
        Cast(game, "Freeze in Place");
        Assert.Equal((false, 0, true, 3), (Tapped(game, mine), Counters(game, mine, "stun"), Tapped(game, foe), Counters(game, foe, "stun")));
        var scry = game.Log.OfType<Scryed>().Single();
        Assert.Equal((P0, 2), (scry.Player, scry.Top.Count + scry.Bottom.Count));
        for (var left = 2; left >= 0; left--)
        {
            Untaps(game, P1);
            Assert.Equal((true, left), (Tapped(game, foe), Counters(game, foe, "stun")));
        }
        Untaps(game, P1);
        Assert.False(Tapped(game, foe));
    }

    [Theory]
    [InlineData("Mine|Foe", 2, 1)]
    [InlineData("Mine", 2, 0)]
    [InlineData("Foe", 0, 1)]
    public void Stunning_Shot_needs_neither_of_its_targets(string wants, int counters, int stun)
    {
        var game = Start(new Do(wants, few: true));
        var mine = Put(game, Creature("Mine"), P0);
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Stunning Shot");
        Assert.Equal((counters, 0, stun, stun == 1, false), (Counters(game, mine), Counters(game, foe), Counters(game, foe, "stun"), Tapped(game, foe), Tapped(game, mine)));
    }

    [Fact]
    public void Cryogenic_Stasis_stuns_and_draws()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Cryogenic Stasis");
        Assert.Equal((true, 1, 1), (Tapped(game, foe), Counters(game, foe, "stun"), Hand(game)));
    }

    [Fact]
    public void Disharmony_takes_an_attacker_that_then_blocks_another()
    {
        var game = Start(new Do("A"));
        var a = Put(game, Creature("A", 2, 4), P1);
        var b = Put(game, Creature("B", 3, 3), P1);
        var held = Put(game, "Disharmony", P0, Zone.Hand);
        Next(game, P1);
        Assert.False(CanCast(game, held));
        Combat(game, Step.BeginCombat, [a, b]);
        Assert.False(CanCast(game, held));
        Combat(game, Step.DeclareAttackers, [a, b]);
        Assert.True(CanCast(game, held));
        Cast(game, "Disharmony");
        Assert.Equal((P0, false, false, true), (Of(game, a), Tapped(game, a), game.State.Object(a).Attacking, game.State.Object(b).Attacking));
        Combat(game, Step.DeclareBlockers, [a, b], (a, b));
        Assert.True(game.State.Object(a).Blocks(b));
        Assert.False(CanCast(game, held));
        Combat(game, Step.CombatDamage, []);
        Assert.Equal((20, 3, 2), (Life(game), Damage(game, a), Damage(game, b)));
        Next(game, P0);
        Assert.Equal(P1, Of(game, a));
    }

    [Theory]
    [InlineData(true, true, 2, 1)]
    [InlineData(false, true, 1, 0)]
    [InlineData(false, false, 0, 0)]
    public void Creative_Technique_casts_the_first_nonland_card_and_demonstrates(bool copies, bool casts, int mine, int theirs)
    {
        var game = Start(new Do(no: copies ? null : casts ? "cop" : "", yes: copies || casts));
        Top(game, Creature("One"), P0);
        Top(game, Creature("Two"), P0);
        Top(game, Creature("Theirs"), P1);
        Cast(game, "Creative Technique");
        Assert.Equal((mine, theirs), (On(game, "One") + On(game, "Two"), On(game, "Theirs", P1)));
        Assert.Equal((copies ? 40 : 41, 41 - theirs), (Library(game), Library(game, P1)));
        Assert.Equal(casts ? 0 : 1, game.State.Player(P0).Exile.Count);
        Assert.Contains(game.Log.OfType<MTGEngine.Core.ChoiceMade>(), x => x.Question == "You may copy this spell, and then your opponent copies it too?");
        Assert.Contains(game.Log.OfType<MTGEngine.Core.ChoiceMade>(), x => x.Question is "You may cast the exiled card without paying its mana cost? (One)" or "You may cast the exiled card without paying its mana cost? (Two)");
    }

    [Fact]
    public void Thoughtweft_Gambit_taps_theirs_and_untaps_yours()
    {
        var game = Start();
        var mine = PutTapped(game, Bear, P0);
        var land = PutTapped(game, Named("Forest"), P0);
        var foes = new[] { Put(game, Bear, P1), Put(game, Bear, P1) };
        var rock = Put(game, Thing("Rock", "{2}", "Artifact"), P1);
        Cast(game, "Thoughtweft Gambit");
        Assert.Equal([false, true, true, true, false], new[] { mine, land, foes[0], foes[1], rock }.Select(x => Tapped(game, x)));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(1, 0)]
    public void Biorhythm_sets_each_life_to_the_creatures_of_the_player(int mine, int theirs)
    {
        var game = Start();
        for (var i = 0; i < mine; i++) Put(game, Bear, P0);
        for (var i = 0; i < theirs; i++) Put(game, Bear, P1);
        Put(game, Thing("Rock", "{2}", "Artifact"), P1);
        Cast(game, "Biorhythm");
        Assert.Equal((mine, theirs, theirs == 0), (Life(game), Life(game, P1), game.State.Player(P1).Lost));
    }

    [Theory]
    [InlineData("P0", 5, 20, 33)]
    [InlineData("P1", 5, 5, 20)]
    public void Blessed_Wind_makes_it_twenty_up_or_down(string target, int life, int mine, int theirs)
    {
        var game = Start(new Do(target));
        game.ChangeLife(P0, life - 20, "lose");
        game.ChangeLife(P1, 13, "gain");
        Cast(game, "Blessed Wind");
        Assert.Equal((mine, theirs), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(-16)]
    [InlineData(5)]
    public void Oketras_Last_Mercy_restores_life_and_holds_the_lands_once(int change)
    {
        var game = Start();
        game.ChangeLife(P0, change, "test");
        var land = PutTapped(game, Named("Plains"), P0);
        var bear = PutTapped(game, Bear, P0);
        var theirs = PutTapped(game, Named("Plains"), P1);
        Cast(game, "Oketra's Last Mercy");
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        var later = PutTapped(game, Named("Forest"), P0);
        Untaps(game, P1);
        Untaps(game, P0);
        Assert.Equal([true, true, false, false], new[] { land, later, bear, theirs }.Select(x => Tapped(game, x)));
        Untaps(game, P1);
        Untaps(game, P0);
        Assert.Equal([false, false], new[] { land, later }.Select(x => Tapped(game, x)));
    }

    [Theory]
    [InlineData("Mana Vapors", true)]
    [InlineData("Misstep", false)]
    [InlineData("Exhaustion", true)]
    public void Mana_Vapors_Misstep_and_Exhaustion_hold_what_comes_before_the_next_untap_step(string card, bool lands)
    {
        var game = Start(new Do("P1"));
        Cast(game, card);
        var tapped = new[] { PutTapped(game, Named("Forest"), P1), PutTapped(game, Bear, P1), PutTapped(game, Named("Forest"), P0) };
        Untaps(game, P1);
        Assert.Equal([lands, card != "Mana Vapors", true], tapped.Select(x => Tapped(game, x)));
        Untaps(game, P0);
        Untaps(game, P1);
        Assert.Equal([false, false, false], tapped.Select(x => Tapped(game, x)));
    }

    [Fact]
    public void Repopulate_shuffles_in_the_creature_cards_of_one_graveyard()
    {
        var game = Start(new Do("P1"));
        var gone = new[] { Put(game, Bear, P1, Zone.Graveyard), Put(game, Bear, P1, Zone.Graveyard), Put(game, "Lightning Bolt", P1, Zone.Graveyard), Put(game, Bear, P0, Zone.Graveyard) };
        Cast(game, "Repopulate");
        Assert.Equal(("Library,Library,Graveyard,Graveyard", 42), (Zones(game, gone), Library(game, P1)));
        var held = Put(game, "Repopulate", P0, Zone.Hand);
        Use(game, held);
        Assert.Equal((Zone.Graveyard, 1), (In(game, held), Hand(game)));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void Psychic_Spiral_mills_as_many_as_it_shuffled(int graves)
    {
        var game = Start(new Do("P1"));
        for (var i = 0; i < graves; i++) Put(game, i == 0 ? Named("Forest") : Bear, P0, Zone.Graveyard);
        var spiral = Cast(game, "Psychic Spiral");
        Assert.Equal((40 + graves, Zone.Graveyard, 1, graves, 40 - graves), (Library(game), In(game, spiral), game.P0().Graveyard.Count, game.P1().Graveyard.Count, Library(game, P1)));
    }

    [Theory]
    [InlineData("A|B", "Library,Library,Graveyard,Graveyard")]
    [InlineData("none", "Graveyard,Graveyard,Graveyard,Graveyard")]
    public void Pipers_Melody_shuffles_in_the_creatures_chosen(string wants, string zones)
    {
        var game = Start(new Do(wants, few: true));
        var a = Put(game, Creature("A"), P0, Zone.Graveyard);
        var b = Put(game, Creature("B"), P0, Zone.Graveyard);
        var c = Put(game, Creature("C"), P0, Zone.Graveyard);
        var theirs = Put(game, Creature("A"), P1, Zone.Graveyard);
        Cast(game, "Piper's Melody");
        Assert.Equal(zones, Zones(game, a, b, c, theirs));
    }

    [Fact]
    public void Paradigm_Shift_trades_the_library_for_the_graveyard()
    {
        var game = Start();
        var graves = new[] { Put(game, Bear, P0, Zone.Graveyard), Put(game, "Lightning Bolt", P0, Zone.Graveyard) };
        var shift = Cast(game, "Paradigm Shift");
        Assert.Equal((2, 40, "Library,Library,Graveyard"), (Library(game), game.State.Player(P0).Exile.Count, Zones(game, graves[0], graves[1], shift)));
        Assert.Equal((40, 0), (Library(game, P1), game.State.Player(P1).Exile.Count));
    }

    [Fact]
    public void False_Peace_costs_the_opponent_one_turns_combats()
    {
        var game = Start(new Do("P1"));
        Put(game, Creature("Raider"), P1);
        Cast(game, "False Peace");
        game.PlayTurn(P1);
        Assert.Equal(20, Life(game));
        game.PlayTurn(P0);
        game.PlayTurn(P1);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void False_Peace_on_yourself_leaves_this_turns_combat()
    {
        var game = Start(new Do("P0"));
        var raider = Put(game, Creature("Raider"), P0);
        Cast(game, "False Peace");
        Fight(game, [raider]);
        Assert.Equal(18, Life(game, P1));
        game.PlayTurn(P1);
        game.PlayTurn(P0);
        Assert.Equal(18, Life(game, P1));
        game.PlayTurn(P1);
        game.PlayTurn(P0);
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void Moment_of_Silence_skips_one_combat_of_this_turn_only()
    {
        var game = Start(new Do("P1"));
        var raider = Put(game, Creature("Raider"), P1);
        Cast(game, "Moment of Silence");
        Next(game, P1);
        Fight(game, [raider]);
        Assert.Equal(18, Life(game));
        Next(game, P0);
        game.Untap(raider);
        Next(game, P1);
        Cast(game, "Moment of Silence");
        Fight(game, [raider]);
        Assert.Equal((18, false), (Life(game), Tapped(game, raider)));
        Fight(game, [raider]);
        Assert.Equal(16, Life(game));
    }

    [Theory]
    [InlineData("P1", 1, 0)]
    [InlineData("P0", 0, 1)]
    public void Fatigue_skips_the_next_draw_step(string target, int mine, int theirs)
    {
        var game = Start(new Do(target));
        Cast(game, "Fatigue");
        game.PlayTurn(P1);
        game.PlayTurn(P0);
        Assert.Equal((mine, theirs), (Hand(game), Hand(game, P1)));
        game.PlayTurn(P1);
        game.PlayTurn(P0);
        Assert.Equal((mine + 1, theirs + 1), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Meditate_draws_four_for_a_turn()
    {
        var game = Start();
        Cast(game, "Meditate");
        Assert.Equal((4, 0), (Hand(game), Hand(game, P1)));
        game.Run(4);
        Assert.Equal([P1, P1, P0], game.Log.OfType<TurnBegan>().Where(x => x.Turn > 1).Select(x => x.Player));
    }

    [Theory]
    [InlineData("Tidal Surge", 3)]
    [InlineData("Broken Dam", 2)]
    public void Tidal_Surge_and_Broken_Dam_tap_only_whom_they_can(string card, int most)
    {
        var game = Start(new Do("Flier|Rider|A|B|C|D"));
        var free = Put(game, card == "Tidal Surge" ? Flier("Flier") : Creature("Rider") with { Keywords = ["Horsemanship"] }, P1);
        var held = Put(game, card, P0, Zone.Hand);
        Assert.Equal(card == "Tidal Surge", CanCast(game, held));
        var others = new[] { "A", "B", "C", "D" }.Select(x => Put(game, Creature(x), P1)).ToList();
        Cast(game, card);
        Assert.Equal((false, most), (Tapped(game, free), others.Count(x => Tapped(game, x))));
    }

    [Theory]
    [InlineData("A|B|C|Mine", 2)]
    [InlineData("A|Mine", 1)]
    public void Succumb_to_the_Cold_stuns_one_or_two_of_theirs(string wants, int stunned)
    {
        var game = Start(new Do(wants));
        var held = Put(game, "Succumb to the Cold", P0, Zone.Hand);
        var mine = Put(game, Creature("Mine"), P0);
        Assert.False(CanCast(game, held));
        var foes = new[] { "A", "B", "C" }.Select(x => Put(game, Creature(x), P1)).ToList();
        Cast(game, "Succumb to the Cold");
        Assert.Equal((stunned, stunned, false), (foes.Count(x => Tapped(game, x)), foes.Sum(x => Counters(game, x, "stun")), Tapped(game, mine)));
        Untaps(game, P1);
        Assert.Equal((stunned, 0), (foes.Count(x => Tapped(game, x)), foes.Sum(x => Counters(game, x, "stun"))));
    }

    [Theory]
    [InlineData("A|B|C", 2)]
    [InlineData("B", 1)]
    public void Velvetwing_Butterflies_come_after_Gaze_in_Wonder(string wants, int tapped)
    {
        var game = Start(new Do(wants));
        var all = new[] { Put(game, Creature("A"), P0), Put(game, Creature("B"), P1), Put(game, Creature("C"), P1) };
        var card = CastFace(game, "Velvetwing Butterflies // Gaze in Wonder");
        Assert.Equal((tapped, Zone.Exile), (all.Count(x => Tapped(game, x)), In(game, card)));
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, "2/2", true), (In(game, card), PT(game, card), Has(game, card, "Flying")));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(0, 0)]
    public void Gridlock_taps_X_nonland_permanents(int x, int tapped)
    {
        var game = Start(new Do("Plains|Rock|Foe|Other", number: x));
        var land = Put(game, "Plains", P1);
        var others = new[] { Put(game, Thing("Rock", "{2}", "Artifact"), P1), Put(game, Creature("Foe"), P1), Put(game, Creature("Other"), P1) };
        Cast(game, "Gridlock");
        Assert.Equal((false, tapped), (Tapped(game, land), others.Count(o => Tapped(game, o))));
    }

    [Fact]
    public void Hands_of_Binding_holds_a_creature_and_is_cast_again_by_the_one_it_is_encoded_on()
    {
        var game = Start(new Do("Mine|Foe|Other"));
        var mine = Put(game, Creature("Mine"), P0);
        var foe = Put(game, Creature("Foe"), P1);
        var hands = Cast(game, "Hands of Binding");
        Assert.Equal((true, false, Zone.Exile), (Tapped(game, foe), Tapped(game, mine), In(game, hands)));
        Untaps(game, P1);
        Assert.True(Tapped(game, foe));
        Dies(game, foe);
        var other = Put(game, Creature("Other"), P1);
        Next(game, P0);
        Fight(game, [mine]);
        Assert.Equal((18, true), (Life(game, P1), Tapped(game, other)));
        Untaps(game, P1);
        Assert.True(Tapped(game, other));
        Untaps(game, P1);
        Assert.False(Tapped(game, other));
    }

    [Fact]
    public void Sleep_holds_all_creatures_of_the_player_for_one_untap_step()
    {
        var game = Start(new Do("P1"));
        var foes = new[] { Put(game, Creature("Up"), P1), PutTapped(game, Creature("Down"), P1) };
        var land = PutTapped(game, Named("Plains"), P1);
        var mine = Put(game, Bear, P0);
        Cast(game, "Sleep");
        var later = PutTapped(game, Creature("Later"), P1);
        Assert.Equal((2, false), (foes.Count(x => Tapped(game, x)), Tapped(game, mine)));
        Untaps(game, P1);
        Assert.Equal((2, false, false), (foes.Count(x => Tapped(game, x)), Tapped(game, land), Tapped(game, later)));
        Untaps(game, P1);
        Assert.Equal(0, foes.Count(x => Tapped(game, x)));
    }

    [Fact]
    public void Bond_of_Discipline_clears_the_way_and_gives_lifelink()
    {
        var game = Start();
        var mine = Put(game, Bear, P0);
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Bond of Discipline");
        Assert.Equal((true, false, false), (Tapped(game, foe), Tapped(game, mine), Has(game, foe, "Lifelink")));
        Fight(game, [mine], (foe, mine));
        Assert.Equal((22, 18), (Life(game), Life(game, P1)));
        Next(game, P1);
        Assert.False(Has(game, mine, "Lifelink"));
    }

    [Fact]
    public void Delirium_turns_an_attacker_on_its_controller()
    {
        var game = Start(new Do("Mine|Foe"));
        var mine = Put(game, Creature("Mine", 2, 5), P0);
        var held = Put(game, "Delirium", P0, Zone.Hand);
        var foe = Put(game, Creature("Foe", 3, 3), P1);
        Assert.False(CanCast(game, held));
        Next(game, P1);
        Assert.True(CanCast(game, held));
        Combat(game, Step.BeginCombat, [foe]);
        Combat(game, Step.DeclareAttackers, [foe]);
        Combat(game, Step.DeclareBlockers, [foe], (mine, foe));
        Cast(game, "Delirium");
        Assert.Equal((true, false, 17, 20), (Tapped(game, foe), Tapped(game, mine), Life(game, P1), Life(game)));
        Combat(game, Step.CombatDamage, []);
        Assert.Equal((0, 0), (Damage(game, mine), Damage(game, foe)));
    }

    [Fact]
    public void Delirium_needs_a_creature_of_the_player_whose_turn_it_is()
    {
        var game = Start();
        Put(game, Creature("Mine"), P0);
        var held = Put(game, "Delirium", P0, Zone.Hand);
        Next(game, P1);
        Assert.False(CanCast(game, held));
    }

    [Theory]
    [InlineData("Foe", true)]
    [InlineData("none", false)]
    public void Skimming_Strike_taps_draws_and_becomes_Dirgur_Island_Dragon_in_the_library(string wants, bool tapped)
    {
        var game = Start(new Do(wants, few: true));
        var foe = Put(game, Creature("Foe"), P1);
        var card = CastFace(game, "Dirgur Island Dragon // Skimming Strike");
        Assert.Equal((tapped, 1, 40), (Tapped(game, foe), Hand(game), Library(game)));
        Assert.True(In(game, card) is Zone.Library or Zone.Hand);
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Dirgur_Island_Dragon_is_warded(bool pays, int damage)
    {
        var game = Start(second: new Do("Dirgur Island Dragon // Skimming Strike", yes: pays));
        var dragon = CastFace(game, "Dirgur Island Dragon // Skimming Strike", back: false);
        Assert.Equal(("4/4", true), (PT(game, dragon), Has(game, dragon, "Flying")));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((damage, 20), (Damage(game, dragon), Life(game)));
    }

    [Fact]
    public void Blinding_Light_spares_who_is_white_too()
    {
        var game = Start();
        var all = new[] { Put(game, Bear, P0), Put(game, Bear, P1), Put(game, Creature("Both", cost: "{G}{W}"), P1), Put(game, Creature("Gray", cost: "{2}"), P1), Put(game, Thing("Rock", "{2}", "Artifact"), P1) };
        Cast(game, "Blinding Light");
        Assert.Equal([true, true, false, true, false], all.Select(x => Tapped(game, x)));
    }

    [Fact]
    public void Deluge_spares_the_fliers()
    {
        var game = Start();
        var all = new[] { Put(game, Bear, P0), Put(game, Bear, P1), Put(game, Flier("Flier"), P1), Put(game, "Giant Spider", P1), Put(game, Thing("Rock", "{2}", "Artifact"), P1) };
        Cast(game, "Deluge");
        Assert.Equal([true, true, false, true, false], all.Select(x => Tapped(game, x)));
    }

    [Fact]
    public void Niveous_Wisps_makes_white_and_nothing_else_until_the_turn_ends()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Niveous Wisps");
        Assert.Equal((true, 1), (Tapped(game, foe), Hand(game)));
        Assert.Equal([Color.White], Now(game, foe).Colors);
        Next(game, P1);
        Assert.Equal([Color.Green], Now(game, foe).Colors);
    }

    [Theory]
    [InlineData("Reckless Waif // Merciless Predator", "3/2")]
    [InlineData("none", "1/1")]
    public void Waxing_Moon_transforms_a_werewolf_or_none(string wants, string pt)
    {
        var game = Start(new Do(wants, few: true));
        var waif = Put(game, "Reckless Waif // Merciless Predator");
        var bear = Put(game, Bear, P0);
        var foe = Put(game, "Reckless Waif // Merciless Predator", P1);
        Cast(game, "Waxing Moon");
        Assert.Equal((pt, "1/1"), (PT(game, waif), PT(game, foe)));
        Assert.Equal([true, true, false], new[] { waif, bear, foe }.Select(x => Has(game, x, "Trample")));
        Next(game, P1);
        Assert.Equal((pt, false), (PT(game, waif), Has(game, bear, "Trample")));
    }

    [Fact]
    public void Break_Open_turns_up_only_an_opponents_creature()
    {
        var game = Start();
        var held = Put(game, "Break Open", P0, Zone.Hand);
        var mine = Put(game, "Exalted Angel", P0, Zone.Hand);
        game.EnterFaceDown(mine, P0);
        Put(game, Bear, P1);
        Assert.False(CanCast(game, held));
        var foe = Put(game, "Exalted Angel", P1, Zone.Hand);
        game.EnterFaceDown(foe, P1);
        Assert.Equal("2/2", PT(game, foe));
        Cast(game, "Break Open");
        Assert.Equal(("4/5", "2/2", false), (PT(game, foe), PT(game, mine), game.State.Object(foe).FaceDown));
    }

    /// <summary>Player 0 casts <paramref name="spell"/> with 5 mana, and player 1 answers with the card; what became of the spell.</summary>
    static ObjectId Answered(Game game, CardDefinition spell, string answer, int each = 1)
    {
        var id = Cast(game, spell, each: each, settle: false);
        Cast(game, answer, P1);
        return id;
    }

    [Theory]
    [InlineData(true, 2, 0, Zone.Battlefield)]
    [InlineData(false, 2, 3, Zone.Graveyard)]
    [InlineData(true, 0, 0, Zone.Battlefield)]
    public void Grip_of_Amnesia_asks_for_the_whole_graveyard(bool pays, int graves, int left, Zone zone)
    {
        var game = Start(new Do("Victim", yes: pays), new Do("Victim"));
        for (var i = 0; i < graves; i++) Put(game, Bear, P0, Zone.Graveyard);
        Put(game, Bear, P1, Zone.Graveyard);
        var victim = Answered(game, Creature("Victim"), "Grip of Amnesia");
        Assert.Equal((zone, left, 2, 1), (In(game, victim), game.P0().Graveyard.Count, game.P1().Graveyard.Count, Hand(game, P1)));
    }

    [Theory]
    [InlineData(true, 2, Zone.Battlefield)]
    [InlineData(true, 3, Zone.Graveyard)]
    [InlineData(false, 3, Zone.Battlefield)]
    [InlineData(false, 4, Zone.Graveyard)]
    public void Protect_the_Negotiators_counts_the_soldier_of_its_kicker(bool kicked, int creatures, Zone zone)
    {
        var game = Start(null, new Do("Victim", yes: kicked));
        Put(game, Bear, P0);
        for (var i = 0; i < creatures; i++) Put(game, Bear, P1);
        var victim = Answered(game, Creature("Victim"), "Protect the Negotiators");
        Assert.Equal((zone, kicked ? 1 : 0), (In(game, victim), Tokens(game, P1).Count));
        if (kicked) Assert.Equal(("1/1", true), (PT(game, Tokens(game, P1)[0].Id), Now(game, Tokens(game, P1)[0].Id).Subtypes.Contains("Soldier")));
    }

    [Theory]
    [InlineData(3, true, Zone.Battlefield)]
    [InlineData(3, false, Zone.Graveyard)]
    [InlineData(4, true, Zone.Graveyard)]
    public void Spell_Syphon_asks_for_each_blue_permanent(int blue, bool pays, Zone zone)
    {
        var game = Start(new Do(yes: pays), new Do("Victim"));
        for (var i = 0; i < blue; i++) Put(game, Thing("Blue", "{U}", i == 0 ? "Enchantment" : "Creature"), P1);
        Put(game, "Island", P1);
        Put(game, Bear, P1);
        Put(game, Thing("Mine", "{U}", "Creature"), P0);
        Assert.Equal(zone, In(game, Answered(game, Creature("Victim"), "Spell Syphon")));
    }

    [Theory]
    [InlineData(1, 0, Zone.Battlefield)]
    [InlineData(1, 1, Zone.Graveyard)]
    [InlineData(0, 0, Zone.Battlefield)]
    public void Ixidors_Will_asks_for_the_wizards_of_both(int mine, int theirs, Zone zone)
    {
        var game = Start(null, new Do("Victim"));
        for (var i = 0; i < mine; i++) Put(game, Creature("Mage", type: "Wizard"), P0);
        for (var i = 0; i < theirs; i++) Put(game, Creature("Mage", type: "Wizard"), P1);
        Assert.Equal(zone, In(game, Answered(game, Creature("Victim"), "Ixidor's Will")));
    }

    [Theory]
    [InlineData(true, 16, 2)]
    [InlineData(false, 20, 0)]
    public void Molten_Influence_lets_the_caster_take_four(bool takes, int life, int drawn)
    {
        var game = Start(new Do(yes: takes), new Do("Divination"));
        var held = Put(game, "Molten Influence", P1, Zone.Hand);
        Cast(game, Bear, settle: false);
        Assert.False(CanCast(game, held, P1));
        Settle(game);
        Answered(game, Named("Divination"), "Molten Influence");
        Assert.Equal((life, drawn, 20), (Life(game), Hand(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 14, Zone.Battlefield)]
    [InlineData(false, 20, Zone.Graveyard)]
    public void Lava_Blister_destroys_a_nonbasic_land_or_deals_six(bool takes, int life, Zone zone)
    {
        var game = Start(new Do("Plains|Taiga"), new Do(yes: takes));
        var held = Put(game, "Lava Blister", P0, Zone.Hand);
        Put(game, "Plains", P1);
        Assert.False(CanCast(game, held));
        var taiga = Put(game, "Taiga", P1);
        Cast(game, "Lava Blister");
        Assert.Equal((life, zone, 20), (Life(game, P1), In(game, taiga), Life(game)));
    }

    [Theory]
    [InlineData(true, 16, 3)]
    [InlineData(false, 20, 1)]
    public void Skullscorch_discards_two_or_deals_four(bool takes, int life, int hand)
    {
        var game = Start(new Do("P1"), new Do(yes: takes));
        for (var i = 0; i < 3; i++) Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Skullscorch");
        Assert.Equal((life, hand), (Life(game, P1), Hand(game, P1)));
    }

    [Theory]
    [InlineData(2, true, 2, 0)]
    [InlineData(2, false, 1, 2)]
    [InlineData(1, true, 1, 1)]
    public void Rush_of_Inspiration_discards_unless_two_energy_are_paid(int energy, bool pays, int hand, int left)
    {
        var game = Start(new Do(yes: pays));
        game.Emit(new EnergyChanged(P0, energy));
        CastFace(game, "Rush of Inspiration // Crackling Falls", back: false);
        Assert.Equal((hand, left), (Hand(game), game.P0().Energy));
    }

    [Theory]
    [InlineData(2, Zone.Battlefield, 0)]
    [InlineData(1, Zone.Graveyard, 1)]
    public void Liberty_Prime_Recharged_is_sacrificed_unless_two_energy_are_paid(int energy, Zone zone, int left)
    {
        var game = Start();
        game.Emit(new EnergyChanged(P0, energy));
        var prime = Put(game, "Liberty Prime, Recharged");
        Combat(game, Step.DeclareAttackers, [prime]);
        Settle(game);
        Assert.Equal((zone, left), (In(game, prime), game.P0().Energy));
    }

    [Theory]
    [InlineData("U", Color.Blue)]
    [InlineData("R", Color.Red)]
    public void Crackling_Falls_is_a_tapped_land_on_the_back_of_Rush_of_Inspiration(string says, Color color)
    {
        var game = Start();
        var card = Put(game, "Rush of Inspiration // Crackling Falls", P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == card), P0);
        Assert.Equal((Zone.Battlefield, true), (In(game, card), Tapped(game, card)));
        game.Untap(card);
        var held = Put(game, Creature("Held", cost: $"{{{says}}}"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == held), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, held), Tapped(game, card)));
        Assert.Contains(color, Now(game, held).Colors);
    }

    [Theory]
    [InlineData(true, true, 3, 0)]
    [InlineData(true, false, 1, 1)]
    [InlineData(false, true, 1, 0)]
    public void Tragic_Lesson_discards_unless_a_land_of_yours_returns(bool land, bool returns, int hand, int lands)
    {
        var game = Start(new Do(yes: returns));
        if (land) Put(game, "Swamp");
        Put(game, "Plains", P1);
        Cast(game, "Tragic Lesson");
        Assert.Equal((hand, lands, 1), (Hand(game), On(game, "Swamp"), On(game, "Plains", P1)));
    }

    [Theory]
    [InlineData("Mystic Meditation", "Test Bear", 3, true, 3)]
    [InlineData("Mystic Meditation", "Test Bear", 3, false, 2)]
    [InlineData("Mystic Meditation", "Lightning Bolt", 3, true, 2)]
    [InlineData("Practical Research", "Lightning Bolt", 4, true, 4)]
    [InlineData("Practical Research", "Divination", 4, true, 4)]
    [InlineData("Practical Research", "Lightning Bolt", 4, false, 3)]
    [InlineData("Practical Research", "Test Bear", 4, true, 3)]
    public void Mystic_Meditation_and_Practical_Research_discard_two_or_one_of_a_kind(string card, string held, int draws, bool one, int hand)
    {
        var game = Start(new Do(yes: one));
        var id = held == "Test Bear" ? Put(game, Bear, P0, Zone.Hand) : Put(game, held, P0, Zone.Hand);
        Cast(game, card);
        Assert.Equal((hand, 40 - draws), (Hand(game), Library(game)));
        if (hand == draws) Assert.Equal(Zone.Graveyard, In(game, id));
    }

    [Theory]
    [InlineData(false, true, 2)]
    [InlineData(false, false, 1)]
    [InlineData(true, true, 1)]
    public void Compulsive_Research_is_the_targets_to_draw_and_discard(bool noLands, bool one, int hand)
    {
        var game = Start(new Do("P1"), new Do(yes: one));
        if (noLands) for (var i = 0; i < 3; i++) Top(game, Bear, P1);
        Cast(game, "Compulsive Research");
        Assert.Equal((hand, noLands ? 40 : 37, 0, 40), (Hand(game, P1), Library(game, P1), Hand(game), Library(game)));
    }

    [Theory]
    [InlineData(20, true, 13, 3)]
    [InlineData(20, false, 20, 0)]
    [InlineData(6, true, 6, 0)]
    public void Tyrannize_takes_the_hand_or_seven_life(int life, bool pays, int left, int hand)
    {
        var game = Start(new Do("P1"), new Do(yes: pays));
        game.ChangeLife(P1, life - 20, "lose");
        for (var i = 0; i < 3; i++) Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Tyrannize");
        Assert.Equal((left, hand), (Life(game, P1), Hand(game, P1)));
    }

    [Theory]
    [InlineData(2, true, Zone.Battlefield, 0)]
    [InlineData(2, false, Zone.Exile, 2)]
    [InlineData(1, true, Zone.Exile, 1)]
    public void Excise_exiles_an_attacker_whose_controller_doesnt_pay_X(int mana, bool pays, Zone zone, int left)
    {
        var game = Start(new Do("Idle|Raider", number: 2), new Do(yes: pays));
        var raider = Put(game, Creature("Raider"), P1);
        Put(game, Creature("Idle"), P1);
        Next(game, P1);
        Combat(game, Step.BeginCombat, [raider]);
        Combat(game, Step.DeclareAttackers, [raider]);
        game.Emit(new ManaAdded(P1, Color.Red, mana));
        Cast(game, "Excise");
        Assert.Equal((zone, left), (In(game, raider), game.P1().Pool.Total));
    }

    [Fact]
    public void Hope_and_Glory_needs_two_creatures()
    {
        var game = Start(new Do("A|B"));
        var held = Put(game, "Hope and Glory", P0, Zone.Hand);
        var a = PutTapped(game, Creature("A"), P0);
        Assert.False(CanCast(game, held));
        var b = PutTapped(game, Creature("B"), P1);
        var c = PutTapped(game, Creature("C"), P0);
        Cast(game, "Hope and Glory");
        Assert.Equal((false, false, true, "3/3", "3/3", "2/2"), (Tapped(game, a), Tapped(game, b), Tapped(game, c), PT(game, a), PT(game, b), PT(game, c)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, a));
    }

    [Fact]
    public void Energy_Arc_takes_only_its_targets_out_of_the_damage()
    {
        var game = Start(new Do("A"));
        var a = Put(game, Creature("A", 3, 3), P0);
        var b = Put(game, Creature("B", 3, 3), P0);
        var foe = Put(game, Creature("Foe", 3, 3), P1);
        Combat(game, Step.BeginCombat, [a, b]);
        Combat(game, Step.DeclareAttackers, [a, b]);
        Combat(game, Step.DeclareBlockers, [a, b], (foe, a));
        Cast(game, "Energy Arc");
        Assert.Equal((false, true), (Tapped(game, a), Tapped(game, b)));
        Combat(game, Step.CombatDamage, []);
        Assert.Equal((0, 0, 17), (Damage(game, a), Damage(game, foe), Life(game, P1)));
    }

    [Fact]
    public void Energy_Arc_may_have_no_target()
    {
        var game = Start();
        Assert.Equal(Zone.Graveyard, In(game, Cast(game, "Energy Arc")));
    }

    [Theory]
    [InlineData("A|B|C", "4/4,4/4,2/2")]
    [InlineData("B", "2/2,4/4,2/2")]
    public void Fancy_Footwork_untaps_one_or_two(string wants, string sizes)
    {
        var game = Start(new Do(wants));
        var held = Put(game, "Fancy Footwork", P0, Zone.Hand);
        Assert.False(CanCast(game, held));
        var all = new[] { "A", "B", "C" }.Select(x => PutTapped(game, Creature(x), P0)).ToList();
        Cast(game, "Fancy Footwork");
        Assert.Equal(sizes, string.Join(",", all.Select(x => PT(game, x))));
        Assert.All(all, x => Assert.Equal(PT(game, x) == "2/2", Tapped(game, x)));
        Next(game, P1);
        Assert.All(all, x => Assert.Equal("2/2", PT(game, x)));
    }

    [Fact]
    public void Provoke_untaps_a_creature_that_then_must_block()
    {
        var game = Start(new Do("Mine|Foe"));
        var mine = Put(game, Creature("Mine", 1, 1), P0);
        var foe = PutTapped(game, Creature("Foe"), P1);
        var idle = Put(game, Creature("Idle"), P1);
        Cast(game, "Provoke");
        Assert.Equal((false, 1), (Tapped(game, foe), Hand(game)));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers }) Combat(game, step, [mine]);
        Assert.Equal((true, false), (game.State.Object(foe).Blocks(mine), game.State.Object(idle).Blocks(mine)));
    }

    [Fact]
    public void Dramatic_Reversal_untaps_your_nonland_permanents()
    {
        var game = Start();
        var all = new[] { PutTapped(game, Bear, P0), PutTapped(game, Thing("Rock", "{2}", "Artifact"), P0), PutTapped(game, Named("Forest"), P0), PutTapped(game, Bear, P1) };
        Cast(game, "Dramatic Reversal");
        Assert.Equal([false, false, true, true], all.Select(x => Tapped(game, x)));
    }

    [Fact]
    public void Unity_of_Purpose_supports_two_and_untaps_all_with_a_counter()
    {
        var game = Start(new Do("A|Foe"));
        var a = PutTapped(game, Creature("A"), P0);
        var foe = PutTapped(game, Creature("Foe"), P1);
        var old = PutTapped(game, Creature("Old"), P0);
        var bare = PutTapped(game, Creature("Bare"), P0);
        Count(game, old, "+1/+1", 1);
        Cast(game, "Unity of Purpose");
        Assert.Equal([1, 1, 1, 0], new[] { a, foe, old, bare }.Select(x => Counters(game, x)));
        Assert.Equal([false, true, false, true], new[] { a, foe, old, bare }.Select(x => Tapped(game, x)));
    }

    [Fact]
    public void Alarum_untaps_a_creature_that_isnt_attacking()
    {
        var game = Start(new Do("Raider|Guard"));
        var raider = Put(game, Creature("Raider"), P1);
        var held = Put(game, "Alarum", P0, Zone.Hand);
        Next(game, P1);
        Combat(game, Step.BeginCombat, [raider]);
        Combat(game, Step.DeclareAttackers, [raider]);
        Assert.False(CanCast(game, held));
        var guard = PutTapped(game, Creature("Guard"), P0);
        Cast(game, "Alarum");
        Assert.Equal((false, "3/5", true), (Tapped(game, guard), PT(game, guard), Tapped(game, raider)));
        Next(game, P0);
        Assert.Equal("2/2", PT(game, guard));
    }

    [Fact]
    public void Foxfire_calms_an_attacker_and_draws_in_the_next_upkeep()
    {
        var game = Start(new Do("Guard|Raider"));
        var raider = Put(game, Creature("Raider", 3, 3), P1);
        var second = Put(game, Creature("Second", 1, 1), P1);
        var guard = Put(game, Creature("Guard", 2, 3), P0);
        Next(game, P1);
        Combat(game, Step.BeginCombat, [raider, second]);
        Combat(game, Step.DeclareAttackers, [raider, second]);
        Combat(game, Step.DeclareBlockers, [raider, second], (guard, raider));
        Cast(game, "Foxfire");
        Combat(game, Step.CombatDamage, []);
        Assert.Equal((false, 0, 0, 19, 0), (Tapped(game, raider), Damage(game, raider), Damage(game, guard), Life(game), Hand(game)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((1, 0), (Hand(game), Hand(game, P1)));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Intellectual_Offering_is_for_both_players()
    {
        var game = Start();
        var all = new[] { PutTapped(game, Bear, P0), PutTapped(game, Bear, P1), PutTapped(game, Thing("Rock", "{2}", "Artifact"), P1), PutTapped(game, Named("Forest"), P0), PutTapped(game, Named("Plains"), P1) };
        Cast(game, "Intellectual Offering");
        Assert.Equal((3, 3), (Hand(game), Hand(game, P1)));
        Assert.Equal([false, false, false, true, true], all.Select(x => Tapped(game, x)));
    }

    [Theory]
    [InlineData("{U}", true, 2, true)]
    [InlineData("{U}", false, 1, false)]
    [InlineData("{G}", true, 1, false)]
    public void Ghastly_Discovery_is_copied_for_two_blue_creatures(string second, bool conspires, int hand, bool tapped)
    {
        var game = Start(new Do(yes: conspires));
        var a = Put(game, Creature("A", cost: "{U}"), P0);
        var b = Put(game, Creature("B", cost: second), P0);
        Cast(game, "Ghastly Discovery");
        Assert.Equal((hand, 40 - 2 * hand, tapped, tapped), (Hand(game), Library(game), Tapped(game, a), Tapped(game, b)));
    }

    [Theory]
    [InlineData(true, "Lander", 2)]
    [InlineData(true, "Rock", 2)]
    [InlineData(false, "none", 0)]
    public void Lithobraking_burns_all_creatures_for_an_artifact(bool sacrifices, string which, int damage)
    {
        var game = Start(new Do(which, yes: sacrifices));
        var mine = Put(game, Creature("Mine", 3, 3), P0);
        var foe = Put(game, Creature("Foe", 3, 3), P1);
        var rock = Put(game, Thing("Rock", "{2}", "Artifact"), P0);
        Cast(game, "Lithobraking");
        Assert.Equal((damage, damage, 20), (Damage(game, mine), Damage(game, foe), Life(game, P1)));
        Assert.Equal((which == "Rock" ? Zone.Graveyard : Zone.Battlefield, which == "Lander" ? 0 : 1), (In(game, rock), Tokens(game).Count));
        if (which == "Lander") return;
        Use(game, Tokens(game).Single(x => x.Card.Name == "Lander").Id);
        Assert.Equal((0, 39, true), (Tokens(game).Count, Library(game), game.Find("Forest", Zone.Battlefield).Tapped));
    }

    [Theory]
    [InlineData("Spare", true, 4, 2)]
    [InlineData("Spare", false, 0, 3)]
    [InlineData("Forest", true, 0, 3)]
    public void Hypothesizzle_burns_a_creature_for_a_nonland_card(string held, bool discards, int damage, int hand)
    {
        var game = Start(new Do("Foe", yes: discards));
        var foe = Put(game, Creature("Foe", 5, 5), P1);
        Put(game, held == "Forest" ? Named("Forest") : Creature("Spare"), P0, Zone.Hand);
        Cast(game, "Hypothesizzle");
        Assert.Equal((damage, hand), (Damage(game, foe), Hand(game)));
    }

    [Theory]
    [InlineData("Big|Foe", Zone.Graveyard, 3)]
    [InlineData("Foe", Zone.Battlefield, 0)]
    public void Earth_Rumble_wakes_a_land_and_then_two_creatures_fight(string wants, Zone zone, int damage)
    {
        var game = Start(new Do(wants, few: true));
        var land = Put(game, "Forest");
        var big = Put(game, Creature("Big", 4, 4), P0);
        var foe = Put(game, Creature("Foe", 3, 3), P1);
        Cast(game, "Earth Rumble");
        Assert.Equal(("2/2", 2, true, true), (PT(game, land), Counters(game, land), Has(game, land, "Haste"), Now(game, land).Types.Contains("Land")));
        Assert.Equal((zone, damage), (In(game, foe), Damage(game, big)));
        Dies(game, land);
        Assert.Equal((Zone.Battlefield, true, false), (In(game, land), Tapped(game, land), Now(game, land).IsCreature));
    }

    [Fact]
    public void Faebloom_Trick_makes_two_fliers_and_taps_a_foe()
    {
        var game = Start();
        var mine = Put(game, Bear, P0);
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Faebloom Trick");
        Assert.Equal((2, true, false), (Tokens(game).Count, Tapped(game, foe), Tapped(game, mine)));
        Assert.All(Tokens(game), x => Assert.Equal(("1/1", true, true, true), (PT(game, x.Id), Has(game, x.Id, "Flying"), Now(game, x.Id).Subtypes.Contains("Faerie"), Now(game, x.Id).Colors.Contains(Color.Blue))));
    }

    /// <summary>Whether <paramref name="source"/>, untapped, pays for a one-mana spell of the cost with no other mana about.</summary>
    static bool Pays(Game game, ObjectId source, string cost, PlayerId? by = null)
    {
        var player = by ?? P0;
        foreach (var land in game.State.Battlefield.Where(x => x.Controller == player && x.Id != source).ToList()) game.Tap(land.Id);
        game.Emit(new PoolEmptied(player));
        var held = Put(game, Thing("Asked", cost, "Instant"), player, Zone.Hand);
        game.Emit(new PriorityGiven(player));
        return game.LegalActions(player).OfType<CastSpell>().Any(x => x.Card == held);
    }

    static bool IsA(Game game, ObjectId id, string type) => Now(game, id).Subtypes.Contains(type) || Now(game, id).Types.Contains(type);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Isshin_Two_Heavens_as_One_doubles_what_an_attack_triggers(bool isshin)
    {
        var game = Start(new Do("P1"));
        if (isshin) Assert.Equal("3/4", PT(game, Cast(game, "Isshin, Two Heavens as One")));
        var marauder = Put(game, "Borderland Marauder");
        var magpie = Put(game, "Thieving Magpie");
        Combat(game, Step.BeginCombat, [marauder, magpie]);
        Combat(game, Step.DeclareAttackers, [marauder, magpie]);
        Assert.Equal(isshin ? "5/2" : "3/2", PT(game, marauder));
        Combat(game, Step.DeclareBlockers, [marauder, magpie]);
        Combat(game, Step.CombatDamage, [marauder, magpie]);
        Assert.Equal((1, isshin ? 14 : 16), (Hand(game), Life(game, P1)));
    }

    [Fact]
    public void Isshin_Two_Heavens_as_One_doubles_for_an_opponents_attack_what_is_yours_only()
    {
        var game = Start(second: new Do("P0"));
        Put(game, "Isshin, Two Heavens as One");
        Put(game, "Marchesa's Decree");
        var marauder = Put(game, "Borderland Marauder", P1);
        Next(game, P1);
        Combat(game, Step.BeginCombat, [marauder]);
        Combat(game, Step.DeclareAttackers, [marauder]);
        Assert.Equal((18, "3/2"), (Life(game, P1), PT(game, marauder)));
    }

    [Fact]
    public void Annie_Joins_Up_doubles_the_triggers_of_legendary_creatures()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 7, 7), P1);
        Put(game, "Sram, Senior Edificer");
        Cast(game, "Annie Joins Up");
        Assert.Equal((5, 0), (Damage(game, foe), Hand(game)));
        Cast(game, "Bonesplitter");
        Assert.Equal(2, Hand(game));
        Enter(game, "Elvish Visionary");
        Assert.Equal(3, Hand(game));
        Put(game, "Sram, Senior Edificer", P1);
        Next(game, P1);
        Cast(game, "Bonesplitter", P1);
        Assert.Equal((3, 1), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    public void Roaming_Throne_doubles_for_others_of_its_type(int thrones, int drawn)
    {
        var game = Start(new Do(says: "Elf"), new Do("Roaming Throne", yes: false));
        ObjectId throne = default;
        for (var i = 0; i < thrones; i++) throne = Cast(game, "Roaming Throne");
        Assert.Equal((true, true, "4/4"), (IsA(game, throne, "Elf"), IsA(game, throne, "Golem"), PT(game, throne)));
        Enter(game, "Elvish Visionary");
        Assert.Equal(drawn, Hand(game));
        Enter(game, "Wall of Omens");
        Assert.Equal(drawn + 1, Hand(game));
        Enter(game, "Elvish Visionary", P1);
        Assert.Equal(1, Hand(game, P1));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal(0, Damage(game, throne));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(0, 1)]
    public void Jabs_Mistress_of_Mockery_doubles_for_what_you_dont_own(int owner, int drawn)
    {
        var game = Start();
        Assert.Equal("2/3", PT(game, Cast(game, "Jabs, Mistress of Mockery")));
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Named("Elvish Visionary"), new PlayerId(owner), new PlayerId(owner), Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal((P0, drawn), (Of(game, id), Hand(game)));
    }

    [Fact]
    public void Ambush_Commander_wakes_your_forests_as_elves()
    {
        var game = Start(new Do("Forest|Ambush Commander"));
        var forest = Put(game, "Forest");
        var plains = Put(game, "Plains");
        var theirs = Put(game, "Forest", P1);
        var commander = Cast(game, "Ambush Commander");
        Assert.Equal(("1/1", true, true, true), (PT(game, forest), IsA(game, forest, "Elf"), IsA(game, forest, "Land"), IsA(game, forest, "Forest")));
        Assert.Equal([Color.Green], Now(game, forest).Colors);
        Assert.Equal((false, false), (Now(game, plains).IsCreature, Now(game, theirs).IsCreature));
        Fight(game, [forest]);
        Assert.Equal(19, Life(game, P1));
        Next(game, P0);
        game.Untap(forest);
        Assert.True(Pays(game, forest, "{G}"));
        Dies(game, commander);
        Assert.False(Now(game, forest).IsCreature);
    }

    [Fact]
    public void Ambush_Commander_sacrifices_a_forest_as_an_elf()
    {
        var game = Start(new Do("Test Bear|Forest"));
        var fuel = Put(game, "Forest");
        var bear = Put(game, Bear, P1);
        Use(game, Put(game, "Ambush Commander"), "sacrifice");
        Assert.Equal((Zone.Graveyard, "5/5"), (In(game, fuel), PT(game, bear)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, bear));
    }

    [Fact]
    public void Living_Terrain_makes_a_land_a_treefolk()
    {
        var game = Start(new Do("Rock|Plains"));
        Put(game, Thing("Rock", "{2}", "Artifact"), P0);
        var land = Put(game, "Plains");
        var aura = Cast(game, "Living Terrain");
        Assert.Equal(("5/6", true, true), (PT(game, land), IsA(game, land, "Treefolk"), IsA(game, land, "Plains")));
        Assert.Equal([Color.Green], Now(game, land).Colors);
        Fight(game, [land]);
        Assert.Equal(15, Life(game, P1));
        Dies(game, aura);
        Assert.False(Now(game, land).IsCreature);
    }

    [Theory]
    [InlineData("Mine", 17, "0/2")]
    [InlineData("Streetwise Negotiator", 17, "1/3")]
    public void Streetwise_Negotiator_lends_its_toughness_for_the_turn(string target, int life, string own)
    {
        var game = Start(new Do(target));
        var mine = Put(game, Creature("Mine", 1, 2), P0);
        var negotiator = Cast(game, "Streetwise Negotiator");
        game.Emit(new SummoningSicknessCleared(P0));
        var attacker = target == "Mine" ? mine : negotiator;
        Fight(game, [attacker]);
        Assert.Equal((life, own), (Life(game, P1), PT(game, negotiator)));
        Next(game, P1);
        Next(game, P0);
        game.Untap(attacker);
        Fight(game, [attacker]);
        Assert.Equal((target == "Mine" ? life - 2 : life - 3, 1), (Life(game, P1), Counters(game, attacker)));
    }

    [Fact]
    public void Xenograft_adds_a_type_to_your_creatures()
    {
        var game = Start(new Do(says: "Elf"));
        var mine = Put(game, Bear, P0);
        var foe = Put(game, Bear, P1);
        Cast(game, "Xenograft");
        var later = Put(game, Bear, P0);
        Assert.Equal((true, true, true, false), (IsA(game, mine, "Elf"), IsA(game, mine, "Bear"), IsA(game, later, "Elf"), IsA(game, foe, "Elf")));
    }

    [Fact]
    public void The_Flesh_Is_Weak_makes_artifacts_of_the_counted_and_shrinks_the_rest()
    {
        var game = Start();
        var mine = Put(game, Creature("Mine"), P0);
        var small = Put(game, Creature("Small", 1, 1), P0);
        var foe = Put(game, Creature("Foe", 3, 3), P1);
        var golem = Put(game, Thing("Golem", "{2}", "Artifact", "Creature"), P1);
        Count(game, foe, "+1/+1", 1);
        Cast(game, "The Flesh Is Weak");
        Assert.Equal(("3/3", true, true), (PT(game, mine), IsA(game, mine, "Artifact"), IsA(game, mine, "Creature")));
        Assert.Equal((Zone.Graveyard, "3/3", false, "2/2"), (In(game, small), PT(game, foe), IsA(game, foe, "Artifact"), PT(game, golem)));
        var later = Put(game, Creature("Later"), P0);
        Assert.Equal(("1/1", false), (PT(game, later), IsA(game, later, "Artifact")));
    }

    [Fact]
    public void Bad_Moon_shines_on_what_Darkest_Hour_made_black()
    {
        var game = Start();
        Put(game, "Bad Moon");
        var bear = Put(game, Bear, P1);
        Assert.Equal("2/2", PT(game, bear));
        Cast(game, "Darkest Hour");
        Assert.Equal("3/3", PT(game, bear));
    }

    [Theory]
    [InlineData("Renegade Freighter", "6/5", true)]
    [InlineData("Mine", "4/4", false)]
    public void Aerial_Modification_wakes_a_vehicle(string target, string pt, bool artifact)
    {
        var game = Start(new Do(target));
        var id = target == "Mine" ? Put(game, Creature("Mine"), P0) : Put(game, target);
        Assert.Equal(target == "Mine", Now(game, id).IsCreature);
        var aura = Cast(game, "Aerial Modification");
        Assert.Equal((pt, true, true, artifact), (PT(game, id), Now(game, id).IsCreature, Has(game, id, "Flying"), IsA(game, id, "Artifact")));
        Fight(game, [id]);
        Assert.True(Life(game, P1) <= 16);
        Dies(game, aura);
        Assert.Equal((target == "Mine", false), (Now(game, id).IsCreature, Has(game, id, "Flying")));
    }

    [Fact]
    public void Zhao_the_Moon_Slayer_taps_nonbasic_lands_and_then_makes_them_mountains()
    {
        var game = Start();
        var zhao = Cast(game, "Zhao, the Moon Slayer");
        Assert.True(Has(game, zhao, "Menace"));
        var lands = new[] { Put(game, "Tropical Island"), Put(game, "Tropical Island", P1), Put(game, "Forest"), Put(game, "Mutavault", P1) };
        Assert.Equal([true, true, false, true], lands.Select(x => Tapped(game, x)));
        Assert.Equal((true, false), (IsA(game, lands[0], "Island"), IsA(game, lands[0], "Mountain")));
        Use(game, zhao, "conqueror");
        Assert.Equal(1, Counters(game, zhao, "conqueror"));
        Assert.Equal((false, false, true), (IsA(game, lands[0], "Island"), IsA(game, lands[0], "Forest"), IsA(game, lands[0], "Mountain")));
        Assert.Equal((true, false), (IsA(game, lands[2], "Forest"), IsA(game, lands[2], "Mountain")));
        foreach (var land in lands) game.Untap(land);
        Assert.DoesNotContain(Abilities(game, lands[3], P1), x => x.Text.Contains("becomes"));
        Assert.False(Pays(game, lands[0], "{U}"));
        Assert.True(Pays(game, lands[0], "{R}"));
        Assert.True(Pays(game, lands[3], "{R}", P1));
        Dies(game, zhao);
        Assert.True(IsA(game, lands[0], "Island"));
    }

    [Theory]
    [InlineData("Backstreet Bruiser", "none", false)]
    [InlineData("Backstreet Bruiser", "one", false)]
    [InlineData("Backstreet Bruiser", "two kinds", true)]
    [InlineData("Backstreet Bruiser", "theirs", false)]
    [InlineData("Bristlepack Sentry", "none", false)]
    [InlineData("Bristlepack Sentry", "big", true)]
    [InlineData("Bristlepack Sentry", "itself", true)]
    [InlineData("Bristlepack Sentry", "their big", false)]
    [InlineData("Mechan Shieldmate", "none", false)]
    [InlineData("Mechan Shieldmate", "artifact", true)]
    [InlineData("Mechan Shieldmate", "artifact gone", true)]
    [InlineData("Mechan Shieldmate", "their artifact", false)]
    [InlineData("Mechan Shieldmate", "artifact before", false)]
    [InlineData("Piston-Fist Cyclops", "none", false)]
    [InlineData("Piston-Fist Cyclops", "spell", true)]
    [InlineData("Piston-Fist Cyclops", "bear", false)]
    [InlineData("Piston-Fist Cyclops", "their spell", false)]
    public void A_defender_attacks_while_its_condition_holds(string card, string with, bool attacks)
    {
        var game = Start(new Do("P1"));
        var id = Cast(game, card);
        Assert.True(Has(game, id, "Defender"));
        if (with == "artifact before") Put(game, "Mind Stone");
        Next(game, P1);
        Next(game, P0);
        var mine = Put(game, Creature("Mine"), P0);
        var foe = Put(game, Creature("Foe"), P1);
        switch (with)
        {
            case "one": Count(game, mine, "+1/+1", 1); break;
            case "two kinds": Count(game, mine, "charge", 1); Count(game, id, "+1/+1", 1); break;
            case "theirs": Count(game, mine, "+1/+1", 1); Count(game, foe, "+1/+1", 2); break;
            case "big": Put(game, Creature("Big", 4, 4), P0); break;
            case "itself": Count(game, id, "+1/+1", 1); break;
            case "their big": Put(game, Creature("Big", 4, 4), P1); break;
            case "artifact": Put(game, "Mind Stone"); break;
            case "artifact gone": Dies(game, Put(game, "Mind Stone")); break;
            case "their artifact": Put(game, "Mind Stone", P1); break;
            case "spell": Cast(game, "Divination"); break;
            case "bear": Cast(game, Bear); break;
            case "their spell": Cast(game, "Lightning Bolt", P1); break;
        }
        Settle(game);
        Assert.Equal(attacks, Attacks(game, id));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Thoughtbound_Phantasm_grows_with_each_surveil_and_attacks_at_three(int before, bool attacks)
    {
        var game = Start();
        var phantasm = Cast(game, "Thoughtbound Phantasm");
        Count(game, phantasm, "+1/+1", before);
        Enter(game, "Dimir Informant");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal((before + 1, attacks), (Counters(game, phantasm), Attacks(game, phantasm)));
    }

    [Fact]
    public void Scuttlegator_attacks_once_adapted()
    {
        var game = Start();
        var gator = Cast(game, "Scuttlegator");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.False(Attacks(game, gator));
        Next(game, P0);
        Use(game, gator, "adapt");
        Use(game, gator, "adapt");
        Assert.Equal(("9/9", true), (PT(game, gator), Attacks(game, gator)));
    }

    /// <summary>How many of four attackers of player 1 the creature may block together.</summary>
    static int MayBlock(Game game, ObjectId blocker)
    {
        Next(game, P1);
        var raiders = Enumerable.Range(0, 4).Select(x => Put(game, Creature("Raider" + x, 1, 1), P1)).ToArray();
        Blocks(game, raiders, [.. raiders.Select(x => (blocker, x))]);
        return raiders.Count(x => game.State.Object(blocker).Blocks(x));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    public void Brave_the_Sands_lets_yours_block_one_more_each(int copies, int blocked)
    {
        var game = Start();
        for (var i = 0; i < copies; i++) Cast(game, "Brave the Sands");
        var guard = Put(game, Creature("Guard", 1, 9), P0);
        var foe = Put(game, Bear, P1);
        Assert.Equal((true, false), (Has(game, guard, "Vigilance"), Has(game, foe, "Vigilance")));
        Assert.Equal(blocked, MayBlock(game, guard));
    }

    [Theory]
    [InlineData("Soldier", 2)]
    [InlineData("Bear", 1)]
    public void Cenns_Tactician_lets_those_with_a_counter_block_two(string type, int blocked)
    {
        var game = Start(new Do("Guard|Cenn's Tactician"));
        var guard = Put(game, Creature("Guard", 1, 9, type), P0);
        var tactician = Cast(game, "Cenn's Tactician");
        game.Emit(new SummoningSicknessCleared(P0));
        Use(game, tactician, "counter");
        Assert.Equal((type == "Soldier" ? 1 : 0, true), (Counters(game, guard), Tapped(game, tactician)));
        Assert.Equal(blocked, MayBlock(game, guard));
    }

    [Theory]
    [InlineData("Entangler", 4)]
    [InlineData("Echo Circlet", 2)]
    [InlineData("none", 1)]
    public void Entangler_and_Echo_Circlet_let_one_creature_block_more(string card, int blocked)
    {
        var game = Start(new Do("Guard"));
        var guard = Put(game, Creature("Guard", 1, 9), P0);
        if (card != "none")
        {
            var id = Cast(game, card);
            if (card == "Echo Circlet") Use(game, id, "equip");
            Assert.Equal(guard, game.State.Object(id).AttachedTo);
        }
        Assert.Equal(blocked, MayBlock(game, guard));
    }

    [Fact]
    public void Foriysian_Totem_wakes_and_blocks_two()
    {
        var game = Start();
        var totem = Cast(game, "Foriysian Totem");
        Assert.False(Now(game, totem).IsCreature);
        Next(game, P1);
        Use(game, totem, "4/4");
        Assert.Equal(("4/4", true, true, true), (PT(game, totem), IsA(game, totem, "Giant"), IsA(game, totem, "Artifact"), Has(game, totem, "Trample")));
        Assert.Equal([Color.Red], Now(game, totem).Colors);
        var raiders = Enumerable.Range(0, 3).Select(x => Put(game, Creature("Raider" + x, 1, 1), P1)).ToArray();
        Blocks(game, raiders, [.. raiders.Select(x => (totem, x))]);
        Assert.Equal(2, raiders.Count(x => game.State.Object(totem).Blocks(x)));
        Next(game, P0);
        Assert.False(Now(game, totem).IsCreature);
        Assert.True(Pays(game, totem, "{R}"));
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    public void Chaosphere_turns_who_may_block_whom(bool blockerFlies, bool attackerFlies, bool blocks)
    {
        var game = Start();
        Cast(game, "Chaosphere");
        var attacker = Put(game, attackerFlies ? Flier("Attacker") : Creature("Attacker"), P0);
        var blocker = Put(game, blockerFlies ? Flier("Blocker") : Creature("Blocker"), P1);
        Assert.Equal((!blockerFlies, !attackerFlies), (Has(game, blocker, "Reach"), Has(game, attacker, "Reach")));
        Assert.Equal(blocks, Blocks(game, blocker, attacker));
    }

    [Theory]
    [InlineData("Clarion Conqueror", false, false)]
    [InlineData("Damping Matrix", true, true)]
    public void Clarion_Conqueror_and_Damping_Matrix_stop_abilities(string card, bool mana, bool loyalty)
    {
        var game = Start(new Do("P1"));
        Cast(game, card);
        foreach (var player in new[] { P0, P1 })
        {
            var pyromancer = Put(game, "Prodigal Pyromancer", player);
            var elves = Put(game, "Llanowar Elves", player);
            var stone = Put(game, "Millstone", player);
            var chandra = Enter(game, "Chandra Nalaar", player);
            var seal = Put(game, "Seal of Fire", player);
            var tusker = Put(game, "Krosan Tusker", player, Zone.Hand);
            if (player == P1) Next(game, P1);
            Mana(game, 4, player);
            Assert.Equal([false, false, loyalty, true, true], new[] { pyromancer, stone, chandra, seal, tusker }.Select(x => Abilities(game, x, player).Count > 0));
            Assert.Equal(mana, Pays(game, elves, "{G}", player));
        }
    }

    [Fact]
    public void Clarion_Conqueror_is_a_flying_dragon()
    {
        var game = Start();
        var dragon = Cast(game, "Clarion Conqueror");
        Assert.Equal(("3/3", true), (PT(game, dragon), Has(game, dragon, "Flying")));
    }

    [Fact]
    public void Detainment_Spell_stops_mana_too_and_moves()
    {
        var game = Start(new Do("Llanowar Elves"));
        var elves = Put(game, "Llanowar Elves", P1);
        var pyromancer = Put(game, "Prodigal Pyromancer", P1);
        var aura = Cast(game, "Detainment Spell");
        Assert.Single(Abilities(game, pyromancer, P1));
        Assert.False(Pays(game, elves, "{G}", P1));
        Dies(game, elves);
        Assert.Equal(Zone.Graveyard, In(game, aura));
    }

    [Fact]
    public void Detainment_Spell_attaches_itself_to_another_creature()
    {
        var game = Start(new Do("Prodigal Pyromancer|First"));
        var first = Put(game, Creature("First"), P1);
        var aura = Cast(game, "Detainment Spell");
        Assert.Equal(first, game.State.Object(aura).AttachedTo);
        var pyromancer = Put(game, "Prodigal Pyromancer", P1);
        Assert.Single(Abilities(game, pyromancer, P1));
        Use(game, aura);
        Assert.Equal(pyromancer, game.State.Object(aura).AttachedTo);
        Assert.Empty(Abilities(game, pyromancer, P1));
    }

    [Fact]
    public void Intercessors_Arrest_stops_all_but_mana()
    {
        var game = Start(new Do("Llanowar Elves"));
        var elves = Put(game, "Llanowar Elves", P1);
        var freighter = Put(game, "Sky Skiff", P1);
        Assert.Single(Abilities(game, freighter, P1));
        Cast(game, "Intercessor's Arrest");
        Assert.Empty(Abilities(game, freighter, P1));
        var mine = Put(game, Bear, P0);
        Assert.False(Blocks(game, elves, mine));
        Next(game, P1);
        Assert.False(Attacks(game, elves));
        Assert.True(Pays(game, elves, "{G}", P1));
    }

    [Theory]
    [InlineData("Llanowar Elves", 1)]
    [InlineData("Prodigal Pyromancer", 0)]
    [InlineData("Chandra Nalaar", 0)]
    public void Intercessors_Arrest_goes_on_any_permanent(string target, int left)
    {
        var game = Start(new Do(target));
        var id = Enter(game, target);
        var aura = Cast(game, "Intercessor's Arrest");
        Assert.Equal(id, game.State.Object(aura).AttachedTo);
        Assert.Equal(left == 1, target == "Llanowar Elves" ? Pays(game, id, "{G}") : Abilities(game, id).Count > 0);
    }

    [Theory]
    [InlineData("Gaea's Herald", 2, 0, Zone.Battlefield)]
    [InlineData("Gaea's Herald", 2, 1, Zone.Battlefield)]
    [InlineData("Gaea's Herald", 0, 0, Zone.Graveyard)]
    [InlineData("Spellbreaker Behemoth", 5, 0, Zone.Battlefield)]
    [InlineData("Spellbreaker Behemoth", 4, 0, Zone.Graveyard)]
    [InlineData("Spellbreaker Behemoth", 5, 1, Zone.Graveyard)]
    public void Creature_spells_that_cant_be_countered(string card, int power, int caster, Zone zone)
    {
        var (by, other) = (new PlayerId(caster), new PlayerId(1 - caster));
        var game = Start(new Do("Victim"), new Do("Victim|" + card));
        var id = Cast(game, card, settle: false);
        if (card == "Spellbreaker Behemoth") Cast(game, "Counterspell", P1);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, id));
        if (caster == 1) Next(game, P1);
        var victim = Cast(game, power == 0 ? Thing("Victim", "{2}", "Artifact") : Creature("Victim", power, 5), by, settle: false);
        Cast(game, "Counterspell", other);
        Assert.Equal(zone, In(game, victim));
    }

    [Fact]
    public void Spellbane_Centaur_shields_your_creatures_from_blue()
    {
        var game = Start();
        var centaur = Cast(game, "Spellbane Centaur");
        Put(game, Bear, P0);
        var unsummon = Put(game, "Unsummon", P1, Zone.Hand);
        var own = Put(game, "Unsummon", P0, Zone.Hand);
        var shock = Put(game, "Shock", P1, Zone.Hand);
        Assert.Equal((false, false, true), (CanCast(game, unsummon, P1), CanCast(game, own), CanCast(game, shock, P1)));
        Put(game, Bear, P1);
        Assert.Equal((true, "3/2"), (CanCast(game, unsummon, P1), PT(game, centaur)));
    }

    [Theory]
    [InlineData("Prodigal Sorcerer", 0)]
    [InlineData("Prodigal Pyromancer", 1)]
    public void Spellbane_Centaur_shields_from_the_abilities_of_blue_creatures(string source, int damage)
    {
        var game = Start(second: new Do("Spellbane Centaur|P0"));
        var centaur = Put(game, "Spellbane Centaur");
        Use(game, Put(game, source, P1), by: P1);
        Assert.Equal((damage, 19 + damage), (Damage(game, centaur), Life(game)));
    }

    [Fact]
    public void Deafening_Silence_leaves_each_player_one_noncreature_spell_a_turn()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Cast(game, "Deafening Silence");
        var (bolt, bear) = (Put(game, "Lightning Bolt", P0, Zone.Hand), Put(game, Bear, P0, Zone.Hand));
        Assert.Equal((false, true), (CanCast(game, bolt), CanCast(game, bear)));
        var theirs = new[] { Put(game, "Lightning Bolt", P1, Zone.Hand), Put(game, "Shock", P1, Zone.Hand) };
        Assert.Equal((true, true), (CanCast(game, theirs[0], P1), CanCast(game, theirs[1], P1)));
        Cast(game, "Shock", P1);
        Assert.Equal((false, false), (CanCast(game, theirs[0], P1), CanCast(game, theirs[1], P1)));
        Next(game, P0);
        Cast(game, Bear);
        Assert.True(CanCast(game, bolt));
    }

    [Fact]
    public void Phyrexian_Censor_counts_only_the_spells_that_are_not_phyrexian()
    {
        var game = Start();
        Cast(game, "Phyrexian Censor");
        var bear = Put(game, Bear, P0, Zone.Hand);
        var phyrexian = Put(game, Creature("Oily", type: "Phyrexian"), P0, Zone.Hand);
        Assert.True(CanCast(game, bear));
        Cast(game, Bear);
        Assert.Equal((false, true), (CanCast(game, bear), CanCast(game, phyrexian)));
    }

    [Fact]
    public void Curse_of_Exhaustion_leaves_the_enchanted_player_one_spell_a_turn()
    {
        var game = Start(new Do("P1"));
        Cast(game, "Curse of Exhaustion");
        Next(game, P1);
        var held = Put(game, Bear, P1, Zone.Hand);
        Cast(game, Bear, P1);
        Assert.False(CanCast(game, held, P1));
        Cast(game, "Shock");
        Assert.True(CanCast(game, Put(game, "Shock", P0, Zone.Hand)));
        Next(game, P0);
        Next(game, P1);
        Assert.True(CanCast(game, held, P1));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Graveyard)]
    public void Brand_of_Ill_Omen_stops_creature_spells_while_its_upkeep_is_paid(bool pays, Zone zone)
    {
        var game = Start(new Do("Foe", yes: pays));
        Put(game, Creature("Foe"), P1);
        var brand = Cast(game, "Brand of Ill Omen");
        Next(game, P1);
        var held = new[] { Put(game, Bear, P1, Zone.Hand), Put(game, "Divination", P1, Zone.Hand) };
        Assert.Equal([false, true], held.Select(x => CanCast(game, x, P1)));
        Assert.True(CanCast(game, Put(game, Creature("Flash") with { Keywords = ["Flash"] }, P0, Zone.Hand)));
        for (var turn = 1; turn <= 2; turn++)
        {
            Next(game, P0, Step.Untap);
            game.Emit(new ManaAdded(P0, Color.Red, 2));
            Begin(game, Step.Upkeep);
            Assert.Equal((zone, pays ? turn : 0, pays ? 2 - turn : 2), (In(game, brand), pays ? Counters(game, brand, "age") : 0, game.P0().Pool.Total));
        }
        Next(game, P1);
        Assert.Equal(!pays, CanCast(game, held[0], P1));
    }

    [Theory]
    [InlineData("Sorcery", false, true, true)]
    [InlineData("Instant", true, false, true)]
    [InlineData("Artifact", true, true, false)]
    public void Archon_of_Valors_Reach_stops_a_type_for_both(string type, bool sorcery, bool instant, bool golem)
    {
        var game = Start(new Do(says: type));
        var archon = Cast(game, "Archon of Valor's Reach");
        Assert.Equal(("5/6", true, true, true), (PT(game, archon), Has(game, archon, "Flying"), Has(game, archon, "Vigilance"), Has(game, archon, "Trample")));
        foreach (var player in new[] { P0, P1 })
        {
            Next(game, player);
            var held = new[] { Put(game, "Divination", player, Zone.Hand), Put(game, "Lightning Bolt", player, Zone.Hand), Put(game, Thing("Golem", "{2}", "Artifact", "Creature"), player, Zone.Hand), Put(game, Bear, player, Zone.Hand) };
            Assert.Equal([sorcery, instant, golem, true], held.Select(x => CanCast(game, x, player)));
        }
    }

    [Fact]
    public void Archon_of_Valors_Reach_offers_no_creatures()
    {
        var game = Start(new Do(says: "Creature"));
        Cast(game, "Archon of Valor's Reach");
        Assert.True(CanCast(game, Put(game, Bear, P0, Zone.Hand)));
    }

    [Fact]
    public void Iona_Shield_of_Emeria_shuts_a_color_out_for_the_opponent()
    {
        var game = Start(new Do(says: "Green"));
        var iona = Cast(game, "Iona, Shield of Emeria");
        Assert.Equal(("7/7", true), (PT(game, iona), Has(game, iona, "Flying")));
        Assert.True(CanCast(game, Put(game, Bear, P0, Zone.Hand)));
        Next(game, P1);
        var held = new[] { Creature("Green"), Creature("Both", cost: "{G}{W}"), Creature("White", cost: "{W}"), Creature("Gray", cost: "{2}") }.Select(x => Put(game, x, P1, Zone.Hand)).ToList();
        Assert.Equal([false, false, true, true], held.Select(x => CanCast(game, x, P1)));
    }

    [Fact]
    public void Ashioks_Erasure_forbids_the_name_until_it_leaves()
    {
        var game = Start(new Do("Divination"));
        Next(game, P1);
        var spell = Cast(game, "Divination", P1, settle: false);
        var erasure = Cast(game, "Ashiok's Erasure");
        Assert.Equal((Zone.Exile, 0, true), (In(game, spell), Hand(game, P1), Has(game, erasure, "Flash")));
        var held = new[] { Put(game, "Divination", P1, Zone.Hand), Put(game, Bear, P1, Zone.Hand) };
        Assert.Equal([false, true], held.Select(x => CanCast(game, x, P1)));
        Next(game, P0);
        Assert.True(CanCast(game, Put(game, "Divination", P0, Zone.Hand)));
        Dies(game, erasure);
        Assert.Equal(Zone.Hand, In(game, spell));
        Next(game, P1);
        Assert.True(CanCast(game, held[0], P1));
    }

    [Theory]
    [InlineData("Rocksteady, Crash Courser", "itself", 1)]
    [InlineData("Rocksteady, Crash Courser", "Boar", 1)]
    [InlineData("Rocksteady, Crash Courser", "Bear", 2)]
    [InlineData("Familiar Ground", "Bear", 1)]
    [InlineData("Familiar Ground", "theirs", 2)]
    [InlineData("Challenger Troll", "itself", 1)]
    [InlineData("Challenger Troll", "power 4", 1)]
    [InlineData("Challenger Troll", "Bear", 2)]
    [InlineData("Michelangelo, Mutant BFF", "itself", 2)]
    [InlineData("Michelangelo, Mutant BFF", "charge", 1)]
    [InlineData("Battlefront Krushok", "itself", 1)]
    [InlineData("Battlefront Krushok", "+1/+1", 1)]
    [InlineData("Battlefront Krushok", "charge", 2)]
    public void One_blocker_at_most(string card, string attacker, int blockers)
    {
        var game = Start();
        var id = Cast(game, card);
        game.Emit(new SummoningSicknessCleared(P0));
        var mine = attacker == "theirs" ? P1 : P0;
        var raider = attacker == "itself" ? id : Put(game, Creature("Raider", attacker == "power 4" ? 4 : 3, 3, attacker == "Boar" ? "Boar" : "Bear"), mine);
        if (attacker is "charge" or "+1/+1") Count(game, raider, attacker, 1);
        if (mine == P1) Next(game, P1);
        var (one, two) = (Put(game, Creature("One"), mine == P0 ? P1 : P0), Put(game, Creature("Two"), mine == P0 ? P1 : P0));
        Blocks(game, [raider], (one, raider), (two, raider));
        Assert.Equal(blockers, new[] { one, two }.Count(x => game.State.Object(x).Blocks(raider)));
    }

    [Fact]
    public void Rocksteady_Crash_Courser_cycles_for_a_forest()
    {
        var game = Start();
        var held = Put(game, "Rocksteady, Crash Courser", P0, Zone.Hand);
        Use(game, held, "forest");
        Assert.Equal((Zone.Graveyard, 1, 39), (In(game, held), Hand(game), Library(game)));
        Assert.Equal("Forest", game.State.Object(game.P0().Hand[0]).Card.Name);
    }

    [Fact]
    public void Michelangelo_Mutant_BFF_brings_a_mutagen_as_he_enters_and_attacks()
    {
        var game = Start(new Do("Michelangelo, Mutant BFF"));
        var turtle = Cast(game, "Michelangelo, Mutant BFF");
        Assert.Equal(("Mutagen", "4/4"), (Tokens(game).Single().Card.Name, PT(game, turtle)));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [turtle]);
        Assert.Equal(2, Tokens(game).Count);
        Begin(game, Step.Main2);
        Use(game, Tokens(game)[0].Id);
        Assert.Equal((1, 1), (Tokens(game).Count, Counters(game, turtle)));
        Next(game, P1);
        Mana(game);
        Assert.Empty(Abilities(game, Tokens(game)[0].Id));
    }

    [Theory]
    [InlineData("Menace", 2, 0)]
    [InlineData("Menace", 3, 3)]
    [InlineData("Trample", 1, 1)]
    public void Sonorous_Howlbonder_asks_for_three_blockers(string keyword, int tried, int blocked)
    {
        var game = Start();
        Assert.True(Has(game, Cast(game, "Sonorous Howlbonder"), "Menace"));
        var raider = Put(game, Creature("Raider") with { Keywords = [keyword] }, P0);
        var foes = Enumerable.Range(0, tried).Select(x => Put(game, Creature("Foe" + x), P1)).ToList();
        Blocks(game, [raider], [.. foes.Select(x => (x, raider))]);
        Assert.Equal(blocked, foes.Count(x => game.State.Object(x).Blocks(raider)));
    }

    [Fact]
    public void Spectral_Grasp_holds_a_creature_off_you()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        var other = Put(game, Creature("Other"), P1);
        var mine = Put(game, Bear, P0);
        Enter(game, "Chandra Nalaar");
        Cast(game, "Spectral Grasp");
        Assert.Equal("Other", Blocks(game, [mine], (foe, mine), (other, mine)));
        Next(game, P1);
        Assert.False(Attacks(game, foe));
        Next(game, P1);
        Assert.True(Attacks(game, other));
    }

    [Theory]
    [InlineData(0, 1, true)]
    [InlineData(1, 1, false)]
    [InlineData(1, 2, true)]
    [InlineData(2, 2, false)]
    public void Champion_of_Lambholt_clears_the_smaller_out_of_the_way(int friends, int power, bool blocks)
    {
        var game = Start();
        var champion = Cast(game, "Champion of Lambholt");
        for (var i = 0; i < friends; i++) Cast(game, Creature("Friend"));
        Assert.Equal(friends, Counters(game, champion));
        var attacker = friends == 0 ? champion : game.Find("Friend").Id;
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(blocks, Blocks(game, Put(game, Creature("Foe", power, 5), P1), attacker));
    }

    [Theory]
    [InlineData("Bower Passage", "Raider", "", "Flying", false)]
    [InlineData("Bower Passage", "Raider", "", "Reach", true)]
    [InlineData("Bower Passage", "Raider", "Flying", "Flying", false)]
    [InlineData("Shifting Sliver", "Shifting Sliver", "", "", false)]
    [InlineData("Shifting Sliver", "Sliver", "", "", false)]
    [InlineData("Shifting Sliver", "Sliver", "", "Sliver", true)]
    [InlineData("Shifting Sliver", "Raider", "", "", true)]
    [InlineData("Invisibility", "Raider", "", "", false)]
    [InlineData("Invisibility", "Raider", "", "Wall", true)]
    [InlineData("Field of Reality", "Raider", "", "Spirit", false)]
    [InlineData("Field of Reality", "Raider", "", "", true)]
    [InlineData("Canopy Cover", "Raider", "", "", false)]
    [InlineData("Canopy Cover", "Raider", "", "Flying", true)]
    [InlineData("Canopy Cover", "Raider", "", "Reach", true)]
    [InlineData("Silhana Ledgewalker", "Silhana Ledgewalker", "", "", false)]
    [InlineData("Silhana Ledgewalker", "Silhana Ledgewalker", "", "Reach", false)]
    [InlineData("Silhana Ledgewalker", "Silhana Ledgewalker", "", "Flying", true)]
    [InlineData("Noggle Bandit", "Noggle Bandit", "", "", false)]
    [InlineData("Noggle Bandit", "Noggle Bandit", "", "Defender", true)]
    [InlineData("Flow of Maggots", "Flow of Maggots", "", "", false)]
    [InlineData("Flow of Maggots", "Flow of Maggots", "", "Wall", true)]
    [InlineData("Sacred Knight", "Sacred Knight", "", "{B}", false)]
    [InlineData("Sacred Knight", "Sacred Knight", "", "{R}", false)]
    [InlineData("Sacred Knight", "Sacred Knight", "", "{R}{G}", false)]
    [InlineData("Sacred Knight", "Sacred Knight", "", "{W}", true)]
    [InlineData("Sneaky Homunculus", "Sneaky Homunculus", "", "2", false)]
    [InlineData("Sneaky Homunculus", "Sneaky Homunculus", "", "1", true)]
    [InlineData("Arctic Foxes", "Arctic Foxes", "snow", "2", false)]
    [InlineData("Arctic Foxes", "Arctic Foxes", "snow", "1", true)]
    [InlineData("Arctic Foxes", "Arctic Foxes", "own snow", "2", true)]
    [InlineData("Delney, Streetwise Lookout", "Raider", "", "3", false)]
    [InlineData("Delney, Streetwise Lookout", "Raider", "", "2", true)]
    [InlineData("Delney, Streetwise Lookout", "Big", "", "3", true)]
    [InlineData("Delney, Streetwise Lookout", "Delney, Streetwise Lookout", "", "3", false)]
    [InlineData("Sidar Kondo of Jamuraa", "Raider", "", "2", false)]
    [InlineData("Sidar Kondo of Jamuraa", "Raider", "", "Reach", true)]
    [InlineData("Sidar Kondo of Jamuraa", "Raider", "", "Flying", true)]
    [InlineData("Sidar Kondo of Jamuraa", "Big", "", "2", true)]
    [InlineData("Midnight Pathlighter", "Raider", "", "", false)]
    [InlineData("Midnight Pathlighter", "Raider", "", "Legendary", true)]
    [InlineData("Midnight Pathlighter", "Midnight Pathlighter", "", "", false)]
    [InlineData("Jasmine Boreal of the Seven", "Raider", "", "Defender", false)]
    [InlineData("Jasmine Boreal of the Seven", "Raider", "", "", true)]
    [InlineData("Jasmine Boreal of the Seven", "Raider", "Trample", "Defender", true)]
    [InlineData("Jasmine Boreal of the Seven", "Raider", "", "Elvish Visionary", false)]
    [InlineData("Cyclops Tyrant", "Cyclops Tyrant", "", "", false)]
    [InlineData("Cyclops Tyrant", "Cyclops Tyrant", "", "{R}", true)]
    [InlineData("Cyclops Tyrant", "Cyclops Tyrant", "", "Artifact", true)]
    public void Who_may_block_your_creatures(string card, string attacker, string with, string blocker, bool blocks)
    {
        var game = Start(new Do("Raider"));
        var raider = attacker switch
        {
            "Raider" => Put(game, Creature("Raider") with { Keywords = with is "Flying" or "Trample" ? [with] : [] }, P0),
            "Sliver" => Put(game, Creature("Slimy", type: "Sliver"), P0),
            "Big" => Put(game, Creature("Big", 3, 3), P0),
            _ => default,
        };
        var id = Cast(game, card);
        if (raider == default) raider = id;
        game.Emit(new SummoningSicknessCleared(P0));
        if (with == "snow") Put(game, "Snow-Covered Forest", P1);
        if (with == "own snow") Put(game, "Snow-Covered Forest");
        var definition = blocker switch
        {
            "Flying" or "Reach" or "Defender" => Creature("Foe") with { Keywords = [blocker] },
            "Legendary" => Creature("Foe") with { Supertypes = ["Legendary"] },
            "Artifact" => Thing("Foe", "{2}", "Artifact", "Creature"),
            "Elvish Visionary" => Named(blocker),
            "1" or "2" or "3" => Creature("Foe", int.Parse(blocker), 5),
            ['{', ..] => Creature("Foe", cost: blocker),
            "" => Creature("Foe"),
            _ => Creature("Foe", type: blocker),
        };
        Assert.Equal(blocks, Blocks(game, Put(game, definition, P1), raider));
    }

    [Theory]
    [InlineData("Hunted Ghoul", "Human", 2, "{G}", false)]
    [InlineData("Hunted Ghoul", "Bear", 2, "{G}", true)]
    [InlineData("Gibbering Hyenas", "Bear", 2, "{B}", false)]
    [InlineData("Gibbering Hyenas", "Bear", 2, "{B}{R}", false)]
    [InlineData("Gibbering Hyenas", "Bear", 2, "{R}", true)]
    [InlineData("Orcish Veteran", "Bear", 2, "{W}", false)]
    [InlineData("Orcish Veteran", "Bear", 1, "{W}", true)]
    [InlineData("Orcish Veteran", "Bear", 2, "{G}", true)]
    [InlineData("Sneaky Homunculus", "Bear", 2, "{G}", false)]
    [InlineData("Sneaky Homunculus", "Bear", 1, "{G}", true)]
    [InlineData("Cyclops Tyrant", "Bear", 2, "{G}", false)]
    [InlineData("Cyclops Tyrant", "Bear", 3, "{G}", true)]
    [InlineData("Spitfire Handler", "Bear", 2, "{G}", false)]
    [InlineData("Spitfire Handler", "Bear", 1, "{G}", true)]
    public void Whom_a_creature_cant_block(string card, string type, int power, string cost, bool blocks)
    {
        var game = Start();
        var guard = Cast(game, card);
        var raider = Put(game, Creature("Raider", power, 2, type, cost), P1);
        Next(game, P1);
        Assert.Equal(blocks, Blocks(game, guard, raider));
    }

    [Fact]
    public void Spitfire_Handler_blocks_more_once_pumped()
    {
        var game = Start();
        var handler = Cast(game, "Spitfire Handler");
        var raider = Put(game, Creature("Raider"), P1);
        Next(game, P1);
        Use(game, handler);
        Assert.Equal(("2/1", true), (PT(game, handler), Blocks(game, handler, raider)));
    }

    [Fact]
    public void Orcish_Veteran_gains_first_strike_for_the_turn()
    {
        var game = Start();
        var orc = Put(game, "Orcish Veteran");
        Use(game, orc);
        Assert.True(Has(game, orc, "FirstStrike"));
        Next(game, P1);
        Assert.False(Has(game, orc, "FirstStrike"));
    }

    [Fact]
    public void Field_of_Reality_returns_to_the_hand()
    {
        var game = Start();
        Put(game, Bear, P0);
        var aura = Cast(game, "Field of Reality");
        Use(game, aura);
        Assert.Equal(Zone.Hand, In(game, aura));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Flow_of_Maggots_costs_more_each_upkeep(bool pays, int ages)
    {
        var game = Start(new Do(yes: pays));
        var maggots = Cast(game, "Flow of Maggots");
        for (var turn = 1; turn <= 2; turn++)
        {
            Next(game, P0, Step.Untap);
            game.Emit(new ManaAdded(P0, Color.Black, 2));
            Begin(game, Step.Upkeep);
            if (pays) Assert.Equal(2 - turn, game.P0().Pool.Total);
        }
        Assert.Equal(pays ? Zone.Battlefield : Zone.Graveyard, In(game, maggots));
        if (pays) Assert.Equal(ages, Counters(game, maggots, "age"));
    }

    [Theory]
    [InlineData("vanilla", true)]
    [InlineData("Elvish Visionary", false)]
    [InlineData("Shock", false)]
    [InlineData("Flying", false)]
    public void Jasmine_Boreal_of_the_Seven_pays_only_for_creatures_without_abilities(string spell, bool castable)
    {
        var game = Start();
        var jasmine = Put(game, "Jasmine Boreal of the Seven");
        var card = spell switch { "vanilla" => Creature("Plain", cost: "{G}{W}"), "Flying" => Flier("Bird"), "Shock" => Thing("Trick", "{G}", "Instant"), _ => Named(spell) };
        var held = Put(game, card, P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal((castable, false), (game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == held), Tapped(game, jasmine)));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    public void Midnight_Pathlighter_ventures_once_for_all_who_hit(int raiders, int rooms)
    {
        var game = Start();
        Cast(game, "Midnight Pathlighter");
        var all = Enumerable.Range(0, raiders).Select(x => Put(game, Creature("Raider" + x), P0)).ToArray();
        Fight(game, all);
        Assert.Equal((20 - 2 * raiders, rooms), (Life(game, P1), game.Log.OfType<Ventured>().Count(x => x.Player == P0)));
    }

    [Theory]
    [InlineData("Elvish Visionary", 2)]
    [InlineData("Wall of Omens", 2)]
    [InlineData("Gryff Vanguard", 1)]
    public void Delney_Streetwise_Lookout_doubles_the_triggers_of_the_weak(string card, int drawn)
    {
        var game = Start();
        Cast(game, "Delney, Streetwise Lookout");
        Enter(game, card);
        Enter(game, card, P1);
        Assert.Equal((drawn, 1), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("", "1/4")]
    [InlineData("Flanking", "2/5")]
    public void Sidar_Kondo_of_Jamuraa_has_flanking(string keyword, string pt)
    {
        var game = Start();
        var kondo = Cast(game, "Sidar Kondo of Jamuraa");
        game.Emit(new SummoningSicknessCleared(P0));
        var foe = Put(game, Creature("Foe", 2, 5) with { Keywords = keyword == "" ? ["Reach"] : ["Reach", keyword] }, P1);
        Assert.True(Blocks(game, foe, kondo));
        Assert.Equal(pt, PT(game, foe));
    }

    [Theory]
    [InlineData("Canopy Cover")]
    [InlineData("Silhana Ledgewalker")]
    public void Canopy_Cover_and_Silhana_Ledgewalker_keep_opponents_spells_off(string card)
    {
        var game = Start(new Do("Raider"));
        if (card == "Canopy Cover") Put(game, Creature("Raider"), P0);
        Cast(game, card);
        Assert.False(CanCast(game, Put(game, "Unsummon", P1, Zone.Hand), P1));
        Assert.True(CanCast(game, Put(game, "Unsummon", P0, Zone.Hand)));
    }
}
