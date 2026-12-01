namespace Metaphor.Core.Menus;

/// <summary>Hears the shop's quantity step after each up or down press (#197), from the hook layer.</summary>
public interface IShopQuantityObserver
{
    /// <summary>The step now shows <paramref name="count"/> at <paramref name="unitPrice"/> each, either -1 when
    /// unreadable; heard on a game thread.</summary>
    void Stepped(int count, int unitPrice);
}
