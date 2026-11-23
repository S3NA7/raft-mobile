using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Combate
{
    /// <summary>Dados geométricos de um alvo candidato para mira assistida (lógica pura).</summary>
    public readonly struct CandidatoMira
    {
        public readonly Vector3 posicao;
        public readonly float raio;
        public readonly bool valido;

        public CandidatoMira(Vector3 posicao, float raio = 0.5f, bool valido = true)
        {
            this.posicao = posicao;
            this.raio = Mathf.Max(0f, raio);
            this.valido = valido;
        }
    }

    /// <summary>
    /// Regras puras da mira assistida (~10°) e do cone de golpe corpo a corpo (E6, Jogo.Core).
    /// Zero alocação e determinístico para testes EditMode.
    /// </summary>
    public static class LogicaMiraAssistida
    {
        /// <summary>
        /// Escolhe o melhor alvo dentro do cone de <paramref name="anguloConeGraus"/> e do alcance.
        /// Desempata pelo menor ângulo; ângulos próximos (&lt; 1°) desempatam pela menor distância.
        /// </summary>
        public static bool EscolherAlvo(
            Vector3 origem,
            Vector3 direcaoMira,
            float alcanceMaximo,
            float anguloConeGraus,
            IReadOnlyList<CandidatoMira> candidatos,
            out int indiceMelhor,
            out float anguloMelhor)
        {
            indiceMelhor = -1;
            anguloMelhor = float.MaxValue;
            if (candidatos == null || candidatos.Count == 0 || alcanceMaximo <= 0f || anguloConeGraus <= 0f)
                return false;

            float dirSq = direcaoMira.sqrMagnitude;
            if (dirSq <= 1e-8f) return false;
            Vector3 frente = direcaoMira / Mathf.Sqrt(dirSq);

            float melhorDistancia = float.MaxValue;
            for (int i = 0; i < candidatos.Count; i++)
            {
                CandidatoMira c = candidatos[i];
                if (!c.valido) continue;

                Vector3 delta = c.posicao - origem;
                float distancia = delta.magnitude;
                if (distancia <= 1e-4f || distancia - c.raio > alcanceMaximo) continue;

                float anguloCentro = Vector3.Angle(frente, delta / distancia);
                // Margem angular proporcional ao raio aparente do alvo, limitada para não abrir demais o cone.
                float margemRaio = Mathf.Min(6f, Mathf.Atan2(c.raio, distancia) * Mathf.Rad2Deg * 0.5f);
                float anguloEfetivo = Mathf.Max(0f, anguloCentro - margemRaio);
                if (anguloEfetivo > anguloConeGraus) continue;

                bool melhor = indiceMelhor < 0
                    || anguloEfetivo < anguloMelhor - 1f
                    || (Mathf.Abs(anguloEfetivo - anguloMelhor) <= 1f && distancia < melhorDistancia);
                if (melhor)
                {
                    indiceMelhor = i;
                    anguloMelhor = anguloEfetivo;
                    melhorDistancia = distancia;
                }
            }

            return indiceMelhor >= 0;
        }

        /// <summary>
        /// Puxa a direção da mira suavemente em direção ao alvo escolhido conforme a força (0..1).
        /// Fora do cone ou com força 0 devolve a mira original normalizada.
        /// </summary>
        public static Vector3 CalcularDirecaoAssistida(
            Vector3 origem,
            Vector3 direcaoMira,
            Vector3 posicaoAlvo,
            float anguloConeGraus,
            float forca)
        {
            float dirSq = direcaoMira.sqrMagnitude;
            if (dirSq <= 1e-8f) return Vector3.forward;
            Vector3 frente = direcaoMira / Mathf.Sqrt(dirSq);

            float f = Mathf.Clamp01(forca);
            if (f <= 0f || anguloConeGraus <= 0f) return frente;

            Vector3 paraAlvo = posicaoAlvo - origem;
            float distSq = paraAlvo.sqrMagnitude;
            if (distSq <= 1e-8f) return frente;
            Vector3 dirAlvo = paraAlvo / Mathf.Sqrt(distSq);

            float angulo = Vector3.Angle(frente, dirAlvo);
            if (angulo <= 0.001f || angulo > anguloConeGraus + 6f) return frente;

            return Vector3.Slerp(frente, dirAlvo, f).normalized;
        }

        /// <summary>
        /// Verifica se um alvo está ao alcance e dentro do cone de um golpe corpo a corpo.
        /// </summary>
        public static bool AlvoNoConeCorpoACorpo(
            Vector3 origem,
            Vector3 direcao,
            Vector3 posicaoAlvo,
            float raioAlvo,
            float alcance,
            float anguloConeGraus,
            out float distancia,
            out float angulo)
        {
            distancia = 0f;
            angulo = 180f;
            if (alcance <= 0f || anguloConeGraus <= 0f || direcao.sqrMagnitude <= 1e-8f) return false;

            Vector3 delta = posicaoAlvo - origem;
            distancia = delta.magnitude;
            float raio = Mathf.Max(0f, raioAlvo);
            if (distancia - raio > alcance) return false;
            if (distancia <= 1e-4f)
            {
                angulo = 0f;
                return true;
            }

            Vector3 frente = direcao.normalized;
            angulo = Vector3.Angle(frente, delta / distancia);
            // De muito perto, o corpo do alvo ocupa mais ângulo na visão.
            float margemAngular = Mathf.Min(18f, Mathf.Atan2(raio, distancia) * Mathf.Rad2Deg * 0.6f);
            return angulo - margemAngular <= anguloConeGraus;
        }
    }
}
