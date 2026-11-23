namespace Jogo.Core
{
    /// <summary>Estados do navio pirata (GDD 11.1).</summary>
    public enum EstadoNavio { Avistado, Aproximando, Combate, Rendido, Abordavel, Afundando, Removido }

    /// <summary>Pontos fracos do navio tier 1 (GDD 11.3).</summary>
    public struct PontosFracosNavio
    {
        public int canhoesTotal;
        public int canhoesVivos;
        public bool mastroInteiro;
        public bool lemeInteiro;
        public int atiradoresTotal;   // tier 2+: tripulação no convés (E11)
        public int atiradoresVivos;
    }

    /// <summary>Tudo que a máquina de estados precisa saber neste instante (sem cena: testável).</summary>
    public struct SituacaoNavio
    {
        public float distanciaJangada;   // m, no plano XZ
        public float tempoNoEstado;      // s desde que entrou no estado atual
        public float tempoSemAtencao;    // s sem o jogador acertar o navio nem ser atacado de perto
        public float tempoDesdeRendicao; // s desde que se rendeu (não zera ao ficar abordável; revisão do Codex)
        public bool encostado;           // chegou ao lado da jangada (rendido)
        public bool saqueado;            // todos os baús abertos
        public int tier;
        public PontosFracosNavio pontos;
    }

    /// <summary>Distâncias e tempos do navio (GDD 11 com as distâncias da seção 0.3).</summary>
    public struct ConfigNavio
    {
        public float distanciaAvistar;      // ~200 m: surge na neblina
        public float distanciaCombate;      // 30–45 m: circula de lado
        public float distanciaDesistencia;  // > 250 m: desiste
        public float tempoAvisoAvistado;    // s parado no avistado (sino) antes de aproximar
        public float tempoIgnorado;         // 5 min sem atenção: vai embora
        public float tempoRendidoMaximo;    // 4 min rendido sem saquear: afunda
        public float tempoAfundando;        // s até sumir

        public static ConfigNavio Padrao => new ConfigNavio
        {
            distanciaAvistar = 200f,
            distanciaCombate = 38f,
            distanciaDesistencia = 250f,
            tempoAvisoAvistado = 6f,
            tempoIgnorado = 300f,
            tempoRendidoMaximo = 240f,
            tempoAfundando = 12f,
        };
    }

    /// <summary>
    /// Máquina de estados pura do navio pirata (E9, GDD 11.1 a 11.3). Avistado → Aproximando → Combate →
    /// Rendido (pontos fracos destruídos) → Abordável (encostou) → Afundando (saqueado ou 4 min) → Removido.
    /// Desistência: longe demais ou ignorado por 5 min → Afundando não, vai embora (Removido).
    /// O componente do navio só move, anima e aplica; quem decide é esta conta.
    /// </summary>
    public static class LogicaNavioPirata
    {
        /// <summary>
        /// Rendição (GDD 11.1): tier 1 = todos os canhões fora, OU mastro E leme destruídos. Com tripulação
        /// (tier 2+, E11) = a tripulação derrotada; sem ela os canhões também param, então canhões e
        /// mastro/leme sozinhos não bastam enquanto houver atirador vivo.
        /// </summary>
        public static bool Rendeu(in PontosFracosNavio p)
        {
            if (p.atiradoresTotal > 0) return p.atiradoresVivos <= 0;
            return (p.canhoesTotal > 0 && p.canhoesVivos <= 0) || (!p.mastroInteiro && !p.lemeInteiro);
        }

        /// <summary>Velocidade relativa por dano: mastro quebrado deixa lento; leme quebrado só gira.</summary>
        public static float MultiplicadorVelocidade(in PontosFracosNavio p) => p.mastroInteiro ? 1f : 0.45f;
        public static bool SoAndaEmCirculo(in PontosFracosNavio p) => !p.lemeInteiro;

        public static EstadoNavio Proximo(EstadoNavio atual, in SituacaoNavio s, in ConfigNavio c)
        {
            switch (atual)
            {
                case EstadoNavio.Avistado:
                    if (s.distanciaJangada > c.distanciaDesistencia * 1.6f) return EstadoNavio.Removido;
                    return s.tempoNoEstado >= c.tempoAvisoAvistado ? EstadoNavio.Aproximando : atual;

                case EstadoNavio.Aproximando:
                    if (Desistiu(s, c)) return EstadoNavio.Removido;
                    if (Rendeu(s.pontos)) return EstadoNavio.Rendido;
                    return s.distanciaJangada <= c.distanciaCombate * 1.15f ? EstadoNavio.Combate : atual;

                case EstadoNavio.Combate:
                    if (Rendeu(s.pontos)) return EstadoNavio.Rendido;
                    if (Desistiu(s, c)) return EstadoNavio.Removido;
                    return atual;

                case EstadoNavio.Rendido:
                    if (s.tempoDesdeRendicao >= c.tempoRendidoMaximo) return EstadoNavio.Afundando;
                    return s.encostado ? EstadoNavio.Abordavel : atual;

                case EstadoNavio.Abordavel:
                    if (s.saqueado) return EstadoNavio.Afundando;
                    return s.tempoDesdeRendicao >= c.tempoRendidoMaximo ? EstadoNavio.Afundando : atual;

                case EstadoNavio.Afundando:
                    return s.tempoNoEstado >= c.tempoAfundando ? EstadoNavio.Removido : atual;

                default:
                    return EstadoNavio.Removido;
            }
        }

        /// <summary>O jogador fugiu para longe ou ignorou o navio por tempo demais (GDD 11.1).</summary>
        public static bool Desistiu(in SituacaoNavio s, in ConfigNavio c) =>
            s.distanciaJangada > c.distanciaDesistencia || s.tempoSemAtencao >= c.tempoIgnorado;

        /// <summary>O navio atira neste estado?</summary>
        public static bool Atira(EstadoNavio estado) => estado == EstadoNavio.Combate || estado == EstadoNavio.Aproximando;
    }
}
