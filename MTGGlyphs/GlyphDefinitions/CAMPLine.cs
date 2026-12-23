namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of C.A.M.P., held whole with what it means.</summary>
/// <exampledoc>C.A.M.P.</exampledoc>
[WholeLine]
public class CAMPLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever fortified land is tapped for mana, put a +1/+1 counter on target creature you control. if that creature shares a color with the mana that land produced, create a junk token. (it's an artifact with \"{t}, sacrifice this token: exile the top card of your library. you may play that card this turn. activate only as a sorcery"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Land], [AttachedBy.Fortified]), Binding: "#1"),
            ["IsTappedForMana"]),
        Steps(
            new Ir.PutCounters(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl), Binding: "#2"),
                new("+1/+1", 1)),
            new Ir.Conditional(
                new Ir.SharesColorWithManaMade(new Ir.Reference("#2", "that creature"), new Ir.Reference("#1", "that land")),
                new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Junk"), 1))));
}
