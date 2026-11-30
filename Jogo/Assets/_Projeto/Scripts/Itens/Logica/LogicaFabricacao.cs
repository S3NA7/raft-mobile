using System;
using System.Collections.Generic;

namespace Jogo.Itens
{
    /// <summary>Abas de categoria da tela de fabricação (FIX-04 / P6-05).</summary>
    public enum CategoriaFabricacao
    {
        Ferramentas = 0,
        Sobrevivencia = 1,
        Jangada = 2,
        Materiais = 3,
    }

    /// <summary>
    /// Regras puras da tela de fabricação (FIX-04): classificação por categoria onde o jogador procura
    /// cada item e ordenação estável por disponibilidade, ordem e id, sem alocação na heap.
    /// </summary>
    public static class LogicaFabricacao
    {
        public const int EstadoPodeFabricar = 0;
        public const int EstadoFaltaMaterial = 1;
        public const int EstadoBloqueado = 2;
        public const int QuantidadeCategorias = 4;

        /// <summary>
        /// Categoria de fabricação para o resultado de uma receita.
        /// Casos especiais têm prioridade sobre <see cref="CategoriaItem"/> para colocar cada item
        /// onde o jogador naturalmente o procura.
        /// </summary>
        public static CategoriaFabricacao CategoriaDe(string idResultado, CategoriaItem categoria)
        {
            if (!string.IsNullOrEmpty(idResultado))
            {
                switch (idResultado)
                {
                    // Ferramentas, armas e munições (munição fica junto das armas).
                    case "gancho":
                    case "vara":
                    case "lanca":
                    case "espada_sucata":
                    case "arco":
                    case "besta":
                    case "pa":
                    case "flecha":
                    case "virote":
                    case "bala_canhao":
                        return CategoriaFabricacao.Ferramentas;

                    // Sobrevivência: tocha, água, comida, proteção térmica, mergulho, sinalizador e segunda chance.
                    case "tocha":
                    case "pistola_sinalizadora":
                    case "cartucho":
                    case "roupa_termica":
                    case "tanque_oxigenio":
                    case "nadadeiras":
                    case "kit_reviver":
                    case "purificador":
                    case "grelha":
                    case "copo":
                        return CategoriaFabricacao.Sobrevivencia;

                    // Jangada e estações de navegação, armazenamento, coleta e defesa.
                    case "bau_pequeno":
                    case "bau_grande":
                    case "cama":
                    case "vela":
                    case "ancora":
                    case "canhao":
                    case "farol":
                    case "rede":
                    case "horta":
                        return CategoriaFabricacao.Jangada;

                    // Materiais processados.
                    case "corda":
                    case "carvao":
                    case "polvora":
                    case "tinta":
                        return CategoriaFabricacao.Materiais;
                }
            }

            switch (categoria)
            {
                case CategoriaItem.Ferramenta:
                    return CategoriaFabricacao.Ferramentas;
                case CategoriaItem.Alimento:
                case CategoriaItem.Bebida:
                case CategoriaItem.Equipamento:
                    return CategoriaFabricacao.Sobrevivencia;
                case CategoriaItem.Estacao:
                    return CategoriaFabricacao.Jangada;
                default:
                    return CategoriaFabricacao.Materiais;
            }
        }

        /// <summary>
        /// Ordena <paramref name="lista"/> no lugar de forma estável:
        /// primeiro pelo <paramref name="estado"/> (0 = dá para fabricar, 1 = falta material, 2 = projeto bloqueado),
        /// depois por <see cref="ReceitaDefinicao.ordem"/> e por fim por <see cref="ReceitaDefinicao.resultado"/>.
        /// Usa Insertion Sort com buffer na pilha (0 B na heap até 128 receitas).
        /// </summary>
        public static void Ordenar(List<ReceitaDefinicao> lista, Func<ReceitaDefinicao, int> estado)
        {
            if (lista == null || lista.Count <= 1) return;

            int n = lista.Count;
            Span<int> estados = n <= 128 ? stackalloc int[n] : new int[n];
            for (int i = 0; i < n; i++)
            {
                ReceitaDefinicao receita = lista[i];
                estados[i] = receita != null && estado != null ? estado(receita) : EstadoBloqueado;
            }

            for (int i = 1; i < n; i++)
            {
                ReceitaDefinicao atual = lista[i];
                int estadoAtual = estados[i];
                int j = i - 1;
                while (j >= 0 && Comparar(lista[j], estados[j], atual, estadoAtual) > 0)
                {
                    lista[j + 1] = lista[j];
                    estados[j + 1] = estados[j];
                    j--;
                }
                lista[j + 1] = atual;
                estados[j + 1] = estadoAtual;
            }
        }

        private static int Comparar(ReceitaDefinicao a, int estadoA, ReceitaDefinicao b, int estadoB)
        {
            if (ReferenceEquals(a, b)) return 0;
            if (a == null) return 1;
            if (b == null) return -1;

            if (estadoA != estadoB) return estadoA.CompareTo(estadoB);
            if (a.ordem != b.ordem) return a.ordem.CompareTo(b.ordem);

            string resA = a.resultado ?? string.Empty;
            string resB = b.resultado ?? string.Empty;
            return string.CompareOrdinal(resA, resB);
        }
    }
}
