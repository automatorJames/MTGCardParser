namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A count as card text writes it: digits or words from "0" to "20" ("one", "two", "13"), "x" and sums with it ("x plus 1", "twice x"), "a" or "an", "all", "any number of", "one or more", "an additional", "that many", "twice that many", and "a number of" before "equal to".</summary>
public enum Quantity
{
    /// <summary>The second of two unknowns: "gets +x/+y, where x is … and y is …".</summary>
    [RegexPattern("y")]
    Y = -2,

    [RegexPattern("x")]
    X = -1,

    [RegexPattern("0", "zero", "none", "no")]
    Zero,

    [RegexPattern("1", "one", "an?")]
    One,

    [RegexPattern("2", "two")]
    Two,

    [RegexPattern("3", "three")]
    Three,

    [RegexPattern("4", "four")]
    Four,

    [RegexPattern("5", "five")]
    Five,

    [RegexPattern("6", "six")]
    Six,

    [RegexPattern("7", "seven")]
    Seven,

    [RegexPattern("8", "eight")]
    Eight,

    [RegexPattern("9", "nine")]
    Nine,

    [RegexPattern("10", "ten")]
    Ten,

    [RegexPattern("11", "eleven")]
    Eleven,

    [RegexPattern("12", "twelve")]
    Twelve,

    [RegexPattern("all", "all the")]
    All,

    [RegexPattern("an additional", "one additional")]
    OneAdditional,

    [RegexPattern("any number of", "any number")]
    AnyNumber,

    [RegexPattern("one or more")]
    OneOrMore,

    [RegexPattern("one or two")]
    OneOrTwo,

    [RegexPattern("that many plus one")]
    ThatManyPlusOne,

    [RegexPattern("twice that many")]
    TwiceThatMany,

    [RegexPattern("that many")]
    ThatMany,

    [RegexPattern("a number of")]
    ANumberOf,

    [RegexPattern("13", "thirteen")]
    Thirteen,

    [RegexPattern("14", "fourteen")]
    Fourteen,

    [RegexPattern("15", "fifteen")]
    Fifteen,

    [RegexPattern("20", "twenty")]
    Twenty,

    // "if there are thirty or more counters among artifacts and creatures you control".
    [RegexPattern("thirty")]
    Thirty,

    [RegexPattern("[1-9][0-9]+")]
    LargerNumber,

    [RegexPattern("x plus 1", "x plus one")]
    XPlusOne,

    [RegexPattern("x plus 2", "x plus two")]
    XPlusTwo,

    [RegexPattern("x plus 3", "x plus three")]
    XPlusThree,

    [RegexPattern("x minus 1", "x minus one")]
    XMinusOne,

    [RegexPattern("twice x", "two times x")]
    TwiceX,

    [RegexPattern("three times x")]
    ThreeTimesX,

    [RegexPattern("five times x")]
    FiveTimesX,

    // "Half x food tokens, rounded up", said with its rounding first (SaidOtherwise).
    [RegexPattern("half x rounded up")]
    HalfXRoundedUp,

    [RegexPattern("half x rounded down")]
    HalfXRoundedDown,

    // "You gain half x life and draw half x cards. Round down each time."
    [RegexPattern("half x")]
    HalfX
}
