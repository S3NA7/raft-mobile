using System;
using Jogo.Core;

namespace Jogo.Itens
{
    /// <summary>
    /// Regras da mochila para cada item, a partir do <see cref="BancoItens"/> (V1-03). O limite da pilha é o menor
    /// entre o do asset e o da categoria: recursos 30, comida e bebida 20, estações 5 e ferramentas 1.
    /// </summary>
    public static class RegrasItens
    {
        public const int PilhaRecurso = 30;
        public const int PilhaComida = 20;
        public const int PilhaEstacao = 5;

        /// <summary>Abaixo disto, a HUD avisa que a ferramenta vai quebrar.</summary>
        public const float AvisoDurabilidade = 0.15f;

        public static RegraItem DoBanco(string id)
        {
            ItemDefinicao item = string.IsNullOrEmpty(id) ? null : BancoItens.Item(id);
            return item == null ? new RegraItem(PilhaRecurso) : De(item);
        }

        public static RegraItem De(ItemDefinicao item)
        {
            // Projetos (Receita) e o que o item marcar como chave nunca disputam espaço.
            bool chave = item.itemChave || item.categoria == CategoriaItem.Receita;
            int limite;
            switch (item.categoria)
            {
                case CategoriaItem.Ferramenta: limite = 1; break;
                case CategoriaItem.Alimento:
                case CategoriaItem.Bebida: limite = PilhaComida; break;
                case CategoriaItem.Estacao: limite = PilhaEstacao; break;
                default: limite = PilhaRecurso; break;
            }
            return new RegraItem(Math.Min(Math.Max(1, item.pilhaMaxima), limite), chave, item.usosAteQuebrar,
                item.equipavel, item.sempreDisponivel);
        }
    }
}
