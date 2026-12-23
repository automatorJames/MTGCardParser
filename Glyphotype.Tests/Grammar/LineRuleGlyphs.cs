namespace Glyphotype.Tests.Grammar;

// How much of a line a glyph may (or must) cover, which glyph gets first try, and the {this} placeholder.

/// <summary>A bare <c>"."</c> nib: this glyph deliberately spans two clauses.</summary>
public class MorningRoutine : Glyph
{
    public override Nib[] Nibs => ["the", Prop(Animal), "wakes up", ".", "then it eats", Prop(Food)];

    public Animal Animal { get; set; }
    public Food Food { get; set; }
}

/// <summary>A literal nib with a period inside it: split around the period, so it spans two clauses just as <see cref="MorningRoutine"/> does.</summary>
public class EveningRoutine : Glyph
{
    public override Nib[] Nibs => ["the", Prop(Animal), "goes to bed. then it dreams of", Prop(Food)];

    public Animal Animal { get; set; }
    public Food Food { get; set; }
}

/// <summary>Short enough to fit inside many clauses, but held to the whole-clause rule like every top-level glyph.</summary>
public class Greeting : Glyph
{
    public override Nib[] Nibs => ["good", Prop(TimeOfDay)];

    public TimeOfDay TimeOfDay { get; set; }
}

/// <summary>General: any person opening any building. By name it would be tried after <see cref="BakerOpensTheShop"/>, and before <see cref="ThePorterOpensTheSchool"/>, but for its mark (<see cref="YieldsToAttribute"/>).</summary>
[YieldsTo(typeof(BakerOpensTheShop), typeof(ThePorterOpensTheSchool))]
public class OpensBuilding : Glyph
{
    public override Nib[] Nibs => ["the", Prop(Person), "opens the", Prop(Building)];

    public Person Person { get; set; }
    public Building Building { get; set; }
}

/// <summary>Tried ahead of <see cref="OpensBuilding"/>, which fits this sentence as well.</summary>
public class BakerOpensTheShop : Glyph
{
    public override Nib[] Nibs => ["the baker opens the shop"];
}

/// <summary>Likewise, though its name comes after.</summary>
public class ThePorterOpensTheSchool : Glyph
{
    public override Nib[] Nibs => ["the doctor opens the school"];
}

/// <summary><see cref="FallbackAttribute"/>: gives way to <see cref="OpensBuilding"/>, whatever their names.</summary>
[Fallback]
public class ABakerOpensAnything : Glyph
{
    public override Nib[] Nibs => ["the baker opens the", Alt("school", "umbrella")];
}

/// <summary><see cref="WholeLineAttribute"/>: a line of two sentences, each of which another glyph fits, and tried first all the same.</summary>
[WholeLine]
public class ZooDay : Glyph
{
    public override Nib[] Nibs => ["the doctor opens the clinic. the baker opens the shop"];
}

/// <summary>A line that closes with a bracket after its period.</summary>
[WholeLine]
public class ZooNote : Glyph
{
    public override Nib[] Nibs => ["we rest. (the doctor opens the clinic.)"];
}

/// <summary>An ellipsis, which ends no clause: neither in what is matched nor in the glyph.</summary>
public class DogWaits : Glyph
{
    public override Nib[] Nibs => ["the dog waits ... and waits"];
}

/// <summary>A line of one sentence, which is something else inside a longer line or in an open slot.</summary>
[WholeLine]
public class ZooSong : Glyph
{
    public override Nib[] Nibs => ["we water the plants"];
}

/// <summary>The <c>{this}</c> placeholder, which stands for the document's own name.</summary>
public class ThisBarksAt : Glyph
{
    public override Nib[] Nibs => [Nib.This, "barks at the", Prop(Person)];

    public Person Person { get; set; }
}
