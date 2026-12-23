namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Last Agni Kai, held whole with what it means.</summary>
/// <exampledoc>The Last Agni Kai</exampledoc>
[WholeLine]
public class TheLastAgniKaiLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target creature you control fights target creature an opponent controls. if the creature the opponent controls is dealt excess damage this way, add that much {r}"];

    // 'dealt excess damage' as excess-damage-this-way greater than zero.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Fight(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                    Binding: "#2")),
            new Ir.Conditional(
                new Ir.CompareCount(new Ir.AmountThisWay("ExcessDamage"), Ir.Comparison.Greater, 0),
                new Ir.AddMana([new Ir.ManaAmount(["{r}"])], "ThatMuch"))));
}
