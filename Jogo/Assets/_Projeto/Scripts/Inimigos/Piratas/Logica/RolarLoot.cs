using System;
using System.Collections.Generic;

namespace Jogo.Core
{
    /// <summary>Uma linha da tabela de loot (GDD 20: item, mín., máx., chance, nível mínimo).</summary>
    [Serializable]
    public struct EntradaLoot
    {
        public string item;
        public int minimo;
        public int maximo;
        [UnityEngine.Range(0f, 1f)] public float chance;
        public int nivelMinimo;

        public EntradaLoot(string item, int minimo, int maximo, float chance, int nivelMinimo = 1)
        {
            this.item = item; this.minimo = minimo; this.maximo = maximo; this.chance = chance; this.nivelMinimo = nivelMinimo;
        }
    }

    /// <summary>
    /// Sorteio de loot com SEMENTE (GDD 18, Core/Loot): a mesma semente dá sempre o mesmo resultado
    /// (baú salvo e recarregado não muda; testes repetíveis). Gerador próprio (xorshift), sem alocar
    /// além da lista de destino que o chamador reaproveita.
    /// </summary>
    public static class RolarLoot
    {
        /// <summary>Gerador pequeno e determinístico (não depende do UnityEngine.Random global).</summary>
        public struct Gerador
        {
            private uint estado;
            public Gerador(int semente) { estado = (uint)semente * 2654435761u + 0x9E3779B9u; if (estado == 0) estado = 1; }
            public uint Proximo()
            {
                estado ^= estado << 13;
                estado ^= estado >> 17;
                estado ^= estado << 5;
                return estado;
            }
            /// <summary>0 (inclusive) a 1 (exclusive).</summary>
            public float Valor() => (Proximo() & 0xFFFFFF) / 16777216f;
            public int Entre(int minimo, int maximoInclusive) =>
                maximoInclusive <= minimo ? minimo : minimo + (int)(Proximo() % (uint)(maximoInclusive - minimo + 1));
        }

        /// <summary>
        /// Rola a tabela para o nível do jogador e acumula em <paramref name="destino"/> (somando pilhas do
        /// mesmo item). Entradas acima do nível são puladas. Devolve quantas pilhas entraram.
        /// </summary>
        public static int Rolar(IReadOnlyList<EntradaLoot> tabela, int nivel, int semente, List<PilhaItem> destino)
        {
            destino.Clear();
            if (tabela == null) return 0;
            var gerador = new Gerador(semente);
            for (int i = 0; i < tabela.Count; i++)
            {
                EntradaLoot e = tabela[i];
                float sorteio = gerador.Valor();
                int quantidade = gerador.Entre(Math.Max(0, e.minimo), Math.Max(e.minimo, e.maximo));
                if (string.IsNullOrEmpty(e.item) || nivel < e.nivelMinimo || sorteio >= e.chance || quantidade <= 0) continue;
                Somar(destino, e.item, quantidade);
            }
            return destino.Count;
        }

        private static void Somar(List<PilhaItem> destino, string item, int quantidade)
        {
            for (int i = 0; i < destino.Count; i++)
            {
                if (destino[i].id != item) continue;
                destino[i] = new PilhaItem(item, destino[i].quantidade + quantidade);
                return;
            }
            destino.Add(new PilhaItem(item, quantidade));
        }
    }
}
