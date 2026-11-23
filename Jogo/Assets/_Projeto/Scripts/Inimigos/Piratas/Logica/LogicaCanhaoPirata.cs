using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Fases de um canhão do navio (GDD 11.2): recarregando → avisando (2 s, círculo + pavio) → tiro.</summary>
    public enum FaseCanhao { Recarregando, Avisando, Disparou }

    /// <summary>
    /// Canhão com aviso justo (E9, GDD 11.2): depois de recarregar, escolhe o ponto de impacto e AVISA por
    /// 2 s (fumaça no cano + anel vermelho onde vai cair) antes de disparar. Conta pura e o arco balístico
    /// que liga o cano ao ponto no tempo de voo pedido (sem física: posição em função do tempo).
    /// </summary>
    public struct LogicaCanhaoPirata
    {
        public float recarga;     // s entre tiros
        public float aviso;       // s de aviso antes do tiro (2 s)
        public FaseCanhao Fase { get; private set; }
        private float relogio;

        public LogicaCanhaoPirata(float recarga, float aviso, float atrasoInicial)
        {
            this.recarga = Mathf.Max(0.5f, recarga);
            this.aviso = Mathf.Max(0.5f, aviso);
            Fase = FaseCanhao.Recarregando;
            relogio = Mathf.Max(0f, atrasoInicial);
        }

        /// <summary>Avança o tempo. Devolve a fase nova quando muda (ou a mesma). "Disparou" dura um passo.</summary>
        public FaseCanhao Avancar(float dt, bool podeAtirar)
        {
            if (Fase == FaseCanhao.Disparou) { Fase = FaseCanhao.Recarregando; relogio = recarga; }
            if (!podeAtirar)
            {
                if (Fase == FaseCanhao.Avisando) { Fase = FaseCanhao.Recarregando; relogio = recarga * 0.5f; }
                return Fase;
            }
            relogio -= dt;
            if (relogio > 0f) return Fase;
            if (Fase == FaseCanhao.Recarregando) { Fase = FaseCanhao.Avisando; relogio = aviso; }
            else if (Fase == FaseCanhao.Avisando) Fase = FaseCanhao.Disparou;
            return Fase;
        }

        /// <summary>Quanto falta do aviso (0..1), para o anel vermelho crescer até o impacto.</summary>
        public float ProgressoAviso => Fase == FaseCanhao.Avisando ? 1f - Mathf.Clamp01(relogio / aviso) : 0f;

        /// <summary>Velocidade inicial para sair de <paramref name="de"/> e cair em <paramref name="para"/> em <paramref name="tempo"/> s.</summary>
        public static Vector3 VelocidadeParaAcertar(Vector3 de, Vector3 para, float tempo, float gravidade)
        {
            tempo = Mathf.Max(0.1f, tempo);
            Vector3 delta = para - de;
            return new Vector3(delta.x / tempo, delta.y / tempo + 0.5f * gravidade * tempo, delta.z / tempo);
        }

        /// <summary>Posição da bala no instante t (arco), para mover sem física.</summary>
        public static Vector3 PosicaoNoArco(Vector3 de, Vector3 velocidade, float t, float gravidade) =>
            de + velocidade * t + 0.5f * gravidade * t * t * Vector3.down;
    }
}
