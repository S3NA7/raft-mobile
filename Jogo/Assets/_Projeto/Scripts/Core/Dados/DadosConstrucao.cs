using System;

namespace Jogo.Core
{
    /// <summary>Medidas e limites da jangada em 3D (V1-02). A célula e a fundação são as de sempre.</summary>
    public static class MedidasJangada
    {
        /// <summary>Lado da célula, em metros (o mesmo da fundação aprovada).</summary>
        public const float Celula = 1.5f;
        /// <summary>Altura de um andar: do piso até o piso de cima, em metros. A parede inteira tem esta altura.</summary>
        public const float AlturaAndar = 2.4f;
        /// <summary>Andares com piso: 0 (as fundações), 1 e 2.</summary>
        public const int MaximoAndares = 3;
        /// <summary>Maior largura e maior comprimento da jangada, em células.</summary>
        public const int MaximoLado = 12;
    }

    /// <summary>
    /// Tipos de peça da construção 3D. São ids estáveis do save: não mude depois de lançar. A fundação continua em
    /// <see cref="DadosJangada.celulas"/> e as estações em <see cref="DadosJangada.estacoes"/>.
    /// </summary>
    public static class TiposPeca
    {
        public const string Pilar = "pilar";
        public const string Piso = "piso";
        public const string Parede = "parede";
        /// <summary>A parede baixa de sempre (1,4 m). As paredes dos saves até a v3 viram esta peça.</summary>
        public const string MeiaParede = "meia_parede";
        public const string Janela = "janela";
        public const string Porta = "porta";
        public const string Cerca = "cerca";
        public const string Escada = "escada";
        public const string EscadaMao = "escada_mao";
        public const string Telhado = "telhado";
        public const string TelhadoInclinado = "telhado_inclinado";

        /// <summary>Fica numa borda entre duas células (uma peça por borda).</summary>
        public static bool EhBorda(string tipo) =>
            tipo == Parede || tipo == MeiaParede || tipo == Janela || tipo == Porta || tipo == Cerca;

        /// <summary>Borda da altura do andar inteiro: segura o piso e o telhado de cima.</summary>
        public static bool EhParedeInteira(string tipo) => tipo == Parede || tipo == Janela || tipo == Porta;
    }

    /// <summary>
    /// Uma peça da construção 3D (pilar, piso de cima, parede, escada, telhado...).
    /// <para>Onde ela encaixa: <b>célula</b> (piso, escadas e telhados) usa x, andar e z, com lado 0. <b>Borda</b>
    /// (parede, meia-parede, janela, porta e cerca) guarda só duas bordas por célula, como sempre: lado 0 = borda +Z e
    /// lado 1 = borda +X. <b>Pilar</b>: lado 0 ou 1 = meio dessa borda; lado 2 = quina +X+Z da célula.</para>
    /// </summary>
    [Serializable]
    public class PecaConstruida
    {
        /// <summary>Número único na jangada: é com ele que as ações do cooperativo citam a peça.</summary>
        public int id;
        public string tipo = "";
        public int x;
        public int andar;
        public int z;
        public int lado;
        /// <summary>Quartos de volta, de 0 a 3. Escada e telhado inclinado sobem para esta direção: 0 = +Z, 1 = +X, 2 = −Z, 3 = −X.</summary>
        public int giro;
        /// <summary>Cor da pintura; 0 = madeira crua.</summary>
        public int cor;
        /// <summary>Porta aberta.</summary>
        public bool aberta;

        public PecaConstruida() { }

        public PecaConstruida(string tipo, int x, int andar, int z, int lado = 0, int giro = 0)
        {
            this.tipo = tipo;
            this.x = x;
            this.andar = andar;
            this.z = z;
            this.lado = lado;
            this.giro = giro;
        }
    }

    /// <summary>Decoração livre em cima de um piso (encaixe de 0,25 m e giro de 15°).</summary>
    [Serializable]
    public class DecoracaoLivre
    {
        public int id;
        public string tipo = "";
        public int andar;
        /// <summary>Posição local da jangada, em metros.</summary>
        public float x;
        public float z;
        /// <summary>Giro em graus.</summary>
        public float giro;
        public int cor;
    }
}
