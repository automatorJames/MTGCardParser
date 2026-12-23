namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tyvar the Bellicose, held whole with what it means.</summary>
/// <exampledoc>Tyvar the Bellicose</exampledoc>
[WholeLine]
public class TyvarTheBellicoseLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each creature you control has \"whenever a mana ability of this creature resolves, put a number of +1/+1 counters on it equal to the amount of mana this creature produced. this ability triggers only once each turn"];

    // Your creatures grow by the mana their mana abilities make, once each turn.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GrantAbility(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(ThisCard, ["ManaAbilityResolves"]),
                new Ir.PutCounters(ThisCard, new("+1/+1", new Ir.Special("ThatMuch")))),
            Limits: new([new("OnceEachTurn")])));
}
