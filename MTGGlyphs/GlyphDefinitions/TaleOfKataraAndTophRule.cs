namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Tale of Katara and Toph, held whole with what it means.</summary>
/// <exampledoc>Tale of Katara and Toph</exampledoc>
[Fallback]
public class TaleOfKataraAndTophRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["creatures you control have \"whenever this creature becomes tapped for the first time during each of your turns, put a +1/+1 counter on it"];

    // The first time in a turn that is yours.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GrantAbility(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(ThisCard, ["BecomesTapped"], Only: "FirstTimeEachTurn"),
                new Ir.PutCounters(ThisCard, new("+1/+1", 1)),
                new Ir.ItsPhase(new("Turn", Whose: You)))));
}
