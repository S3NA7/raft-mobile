using System;
using System.Collections.Generic;

namespace Jogo.Core
{
    /// <summary>
    /// Estado da jangada em dados puros, sem nada da cena do Unity.
    /// É isso que vai para o save (e o que o cooperativo vai sincronizar no futuro).
    /// </summary>
    [Serializable]
    public class DadosJangada
    {
        public List<CelulaJangada> celulas = new List<CelulaJangada>();
        public List<DadosEstacao> estacoes = new List<DadosEstacao>();
        public List<DadosParede> paredes = new List<DadosParede>();

        // Laços simples em vez de Find(x => ...): a função anônima criava lixo de memória a cada
        // chamada, e estas buscas rodam todo quadro (o jogador andando na jangada).
        public CelulaJangada Celula(int x, int z)
        {
            for (int i = 0; i < celulas.Count; i++) if (celulas[i].x == x && celulas[i].z == z) return celulas[i];
            return null;
        }

        public bool Contem(int x, int z) => Celula(x, z) != null;

        public DadosEstacao Estacao(int x, int z)
        {
            for (int i = 0; i < estacoes.Count; i++) if (estacoes[i].x == x && estacoes[i].z == z) return estacoes[i];
            return null;
        }

        public DadosParede Parede(int x, int z, int lado)
        {
            for (int i = 0; i < paredes.Count; i++)
            {
                DadosParede p = paredes[i];
                if (p.x == x && p.z == z && p.lado == lado) return p;
            }
            return null;
        }
    }

    /// <summary>Uma fundação (piso) na grade da jangada.</summary>
    [Serializable]
    public class CelulaJangada
    {
        public int x;
        public int z;

        /// <summary>Identificador estável da peça (por enquanto só "fundacao").</summary>
        public string tipo;

        /// <summary>Resistência de 0 a 100. O tubarão diminui; consertar volta a 100.</summary>
        public float vida = 100f;

        public CelulaJangada() { }

        public CelulaJangada(int x, int z, string tipo)
        {
            this.x = x;
            this.z = z;
            this.tipo = tipo;
            vida = 100f;
        }
    }

    /// <summary>
    /// Uma parede numa borda da grade. Só são guardadas duas bordas por célula
    /// (lado 0 = borda do lado +Z, lado 1 = borda do lado +X); as outras duas
    /// pertencem à célula vizinha. Assim cada parede existe uma vez só.
    /// </summary>
    [Serializable]
    public class DadosParede
    {
        public int x;
        public int z;
        public int lado;

        public DadosParede() { }

        public DadosParede(int x, int z, int lado)
        {
            this.x = x;
            this.z = z;
            this.lado = lado;
        }
    }

    /// <summary>Uma estação (purificador, grelha, rede, horta, vela, cama...) em cima de uma fundação.</summary>
    [Serializable]
    public class DadosEstacao
    {
        public int x;
        public int z;
        public string tipo;

        /// <summary>Id do item que está sendo produzido ("" = parada).</summary>
        public string produzindo = "";

        /// <summary>Segundos que faltam para ficar pronto.</summary>
        public float tempoRestante;

        /// <summary>Itens guardados (a rede de coleta usa).</summary>
        public List<PilhaItem> guardado = new List<PilhaItem>();

        /// <summary>Direção em graus: para onde a rede aponta, ou para onde a vela está virada.</summary>
        public float angulo;

        /// <summary>Ligada/desligada (vela içada).</summary>
        public bool ativa;

        public bool Ocupada => !string.IsNullOrEmpty(produzindo);
        public bool Pronta => Ocupada && tempoRestante <= 0f;

        public int TotalGuardado
        {
            get
            {
                int total = 0;
                foreach (PilhaItem pilha in guardado) total += pilha.quantidade;
                return total;
            }
        }

        public DadosEstacao() { }

        public DadosEstacao(int x, int z, string tipo)
        {
            this.x = x;
            this.z = z;
            this.tipo = tipo;
        }
    }
}
