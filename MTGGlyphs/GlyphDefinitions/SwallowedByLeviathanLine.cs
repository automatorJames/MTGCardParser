namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Swallowed by Leviathan, held whole with what it means.</summary>
/// <exampledoc>Swallowed by Leviathan</exampledoc>
[WholeLine]
public class SwallowedByLeviathanLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target spell. surveil 2, then counter the chosen spell unless its controller pays {1} for each card in your graveyard. (to surveil 2, look at the top two cards of your library, then put any number of them into your graveyard and the rest on top of your library in any order"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.KeywordAction([new("Surveil", 2)]),
            new Ir.LetVariable(
                new Ir.UnlessPaid(
                    new Ir.CounterSpell(new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Spell]), Binding: "#1")),
                    new(new Ir.PayMana(["{x}"]))),
                "X",
                new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You)))))));
}
