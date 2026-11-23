using UnityEngine;
namespace Jogo.Itens
{
    /// <summary>Compatibilidade concentrada dos assets v1. Executada ao carregar, nunca por quadro.</summary>
    public static class MigracaoItemV2
    {
        public static void Aplicar(ItemDefinicao item)
        {
            if (item.versaoDados >= 2) return;
            item.pilhaMaxima = Mathf.Max(1, item.pilhaMaxima);
            item.categoria = item.forma == FormaItem.Estacao ? CategoriaItem.Estacao : CategoriaItem.Material;
            if (item.fome > 0f || item.sede > 0f)
            {
                item.categoria = item.sede > item.fome ? CategoriaItem.Bebida : CategoriaItem.Alimento;
                var efeito = ScriptableObject.CreateInstance<EfeitoComerBeber>();
                efeito.fome = item.fome; efeito.sede = item.sede;
                item.efeitos = new EfeitoItem[] { efeito };
            }
            // Único mapa legado. Novos itens definem ação e ordem diretamente no asset v2.
            switch (item.id)
            {
                case "gancho": item.acaoPrincipal = AcaoPrincipal.Gancho; item.sempreDisponivel = true; item.ordemBarra = 0; break;
                case "vara": item.acaoPrincipal = AcaoPrincipal.Vara; item.ordemBarra = 10; break;
                case "lanca": item.acaoPrincipal = AcaoPrincipal.CorpoACorpo; item.ordemBarra = 20; break;
            }
            if (item.acaoPrincipal != AcaoPrincipal.Nenhuma)
            {
                item.equipavel = true; item.categoria = CategoriaItem.Ferramenta; item.pilhaMaxima = 1;
                item.efeitos = new EfeitoItem[] { ScriptableObject.CreateInstance<EfeitoEquipar>() };
            }
            item.versaoDados = 2;
        }
    }
}
