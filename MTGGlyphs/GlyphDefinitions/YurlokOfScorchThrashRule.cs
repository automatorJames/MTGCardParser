namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Yurlok of Scorch Thrash, held whole with what it means.</summary>
/// <exampledoc>Yurlok of Scorch Thrash</exampledoc>
[Fallback]
public class YurlokOfScorchThrashRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["a player losing unspent mana causes that player to lose that much life"];

    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.PlayerCant(Player(Ir.PlayerKind.EachPlayer), "LoseUnspentManaWithoutLosingLife"));
}
