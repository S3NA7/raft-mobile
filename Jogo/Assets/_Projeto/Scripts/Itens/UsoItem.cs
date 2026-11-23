namespace Jogo.Itens
{
    /// <summary>Valida todos os efeitos antes de consumir; inventário ainda não possui exemplares/pilhas.</summary>
    public static class UsoItem
    {
        public static bool Usar(ItemDefinicao item, Inventario inventario, IUsuarioItem usuario)
        {
            if (item == null || usuario == null || !inventario.Tem(item.id) || item.efeitos == null || item.efeitos.Length == 0) return false;
            bool temEfeito = false;
            foreach (var efeito in item.efeitos)
            {
                if (efeito == null) continue;
                temEfeito = true;
                if (!efeito.PodeAplicar(usuario, item.id)) return false;
            }
            if (!temEfeito || (item.Consumivel && !inventario.Remover(item.id))) return false;
            foreach (var efeito in item.efeitos) if (efeito != null) efeito.Aplicar(usuario, item.id);
            return true;
        }
    }
}
