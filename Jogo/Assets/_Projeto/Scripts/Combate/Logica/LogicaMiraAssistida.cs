using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Combate
{
    public enum TipoAlvoMira { Comum, AtiradorExposto, PontoFraco }

    /// <summary>Dados geométricos de um alvo candidato para mira assistida (lógica pura).</summary>
    public readonly struct CandidatoMira
    {
        public readonly Vector3 posicao;
        public readonly float raio;
        public readonly bool valido;
        public readonly TipoAlvoMira tipo;

        public CandidatoMira(Vector3 posicao, float raio = 0.5f, bool valido = true, TipoAlvoMira tipo = TipoAlvoMira.Comum)
        {
            this.posicao = posicao;
            this.raio = Mathf.Max(0f, raio);
            this.valido = valido;
            this.tipo = tipo;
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
        /// Prioriza expostos e pontos fracos no cone central; nos demais casos, prefere o mais próximo.
        /// </summary>
        public static bool EscolherAlvo(
            Vector3 origem,
            Vector3 direcaoMira,
            float alcanceMaximo,
            float anguloConeGraus,
            IReadOnlyList<CandidatoMira> candidatos,
            out int indiceMelhor,
            out float anguloMelhor,
            float fracaoConeCentral = 0.5f)
        {
            indiceMelhor = -1;
            anguloMelhor = float.MaxValue;
            if (candidatos == null || candidatos.Count == 0 || alcanceMaximo <= 0f || anguloConeGraus <= 0f)
                return false;

            float dirSq = direcaoMira.sqrMagnitude;
            if (dirSq <= 1e-8f) return false;
            Vector3 frente = direcaoMira / Mathf.Sqrt(dirSq);

            float melhorDistancia = float.MaxValue;
            TipoAlvoMira melhorTipo = TipoAlvoMira.Comum;
            for (int i = 0; i < candidatos.Count; i++)
            {
                CandidatoMira c = candidatos[i];
                if (!c.valido) continue;

                Vector3 delta = c.posicao - origem;
                float distancia = delta.magnitude;
                if (distancia <= 1e-4f || distancia - c.raio > alcanceMaximo) continue;

                float anguloCentro = Vector3.Angle(frente, delta / distancia);
                // O centro precisa estar no cone: alvos grandes não puxam a mira de fora dele.
                float anguloEfetivo = anguloCentro;
                if (anguloEfetivo > anguloConeGraus) continue;

                bool melhor = indiceMelhor < 0 || CandidatoMelhor(distancia, anguloEfetivo, c.tipo,
                    melhorDistancia, anguloMelhor, melhorTipo, anguloConeGraus * Mathf.Clamp01(fracaoConeCentral));
                if (melhor)
                {
                    indiceMelhor = i;
                    anguloMelhor = anguloEfetivo;
                    melhorDistancia = distancia;
                    melhorTipo = c.tipo;
                }
            }

            return indiceMelhor >= 0;
        }

        /// <summary>Mesma comparação na consulta da cena e nos testes; sem lista temporária.</summary>
        public static bool CandidatoMelhor(float distancia, float angulo, TipoAlvoMira tipo,
            float distanciaMelhor, float anguloMelhor, TipoAlvoMira tipoMelhor, float coneCentral)
        {
            bool prioritario = tipo != TipoAlvoMira.Comum && angulo <= coneCentral;
            bool melhorPrioritario = tipoMelhor != TipoAlvoMira.Comum && anguloMelhor <= coneCentral;
            if (prioritario != melhorPrioritario) return prioritario;
            // Entre dois alvos especiais, acompanha a intenção do dedo: o mais central.
            if (prioritario && !Mathf.Approximately(angulo, anguloMelhor)) return angulo < anguloMelhor;
            if (Mathf.Approximately(distancia, distanciaMelhor)) return angulo < anguloMelhor;
            return distancia < distanciaMelhor;
        }

        /// <summary>Reduz a ajuda durante arrasto rápido e recupera suavemente ao estabilizar o dedo.</summary>
        public static float SuavizarPesoAssistencia(float pesoAtual, float movimentoGraus, float dt,
            float velocidadeReducao, float pesoMinimo, float suavizacao)
        {
            if (dt <= 0f) return Mathf.Clamp01(pesoAtual);
            float velocidade = Mathf.Abs(movimentoGraus) / dt;
            float arrasto = Mathf.Clamp01(velocidade / Mathf.Max(1f, velocidadeReducao));
            float alvo = Mathf.Lerp(1f, Mathf.Clamp01(pesoMinimo), arrasto);
            return Mathf.Lerp(Mathf.Clamp01(pesoAtual), alvo, 1f - Mathf.Exp(-Mathf.Max(0f, suavizacao) * dt));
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
            if (angulo <= 0.001f || angulo > anguloConeGraus) return frente;

            return Vector3.Slerp(frente, dirAlvo, f).normalized;
        }

        /// <summary>
        /// Ângulo de elevação (graus, tiro baixo) para um projétil com <paramref name="velocidade"/> e
        /// <paramref name="gravidade"/> sair da origem e passar pelo alvo a <paramref name="distanciaHorizontal"/> m
        /// e <paramref name="alturaRelativa"/> m (positivo = alvo acima). False se não alcança.
        /// </summary>
        public static bool ElevacaoBalistica(float distanciaHorizontal, float alturaRelativa, float velocidade, float gravidade, out float graus)
        {
            graus = 0f;
            if (distanciaHorizontal <= 1e-4f || velocidade <= 0f) return false;
            if (gravidade <= 1e-5f) { graus = Mathf.Atan2(alturaRelativa, distanciaHorizontal) * Mathf.Rad2Deg; return true; }
            float v2 = velocidade * velocidade;
            float x = distanciaHorizontal;
            float raiz = v2 * v2 - gravidade * (gravidade * x * x + 2f * alturaRelativa * v2);
            if (raiz < 0f) return false;
            graus = Mathf.Atan((v2 - Mathf.Sqrt(raiz)) / (gravidade * x)) * Mathf.Rad2Deg;
            return true;
        }

        /// <summary>
        /// Compensa a queda do projétil (E6, celular): com um alvo travado, levanta a direção da mira pelo
        /// quanto o tiro balístico precisa a mais que a linha reta até o alvo. Mantém o erro lateral do jogador.
        /// </summary>
        public static Vector3 CompensarQueda(Vector3 origem, Vector3 direcao, Vector3 posicaoAlvo, float velocidade, float gravidade)
        {
            Vector3 frente = direcao.sqrMagnitude > 1e-8f ? direcao.normalized : Vector3.forward;
            Vector3 paraAlvo = posicaoAlvo - origem;
            float horizontal = new Vector2(paraAlvo.x, paraAlvo.z).magnitude;
            if (horizontal < 0.5f || gravidade <= 1e-5f) return frente;
            if (!ElevacaoBalistica(horizontal, paraAlvo.y, velocidade, gravidade, out float balistica)) return frente;
            float reta = Mathf.Atan2(paraAlvo.y, horizontal) * Mathf.Rad2Deg;
            float extra = Mathf.Clamp(balistica - reta, 0f, 30f);
            if (extra <= 0.001f) return frente;
            Vector3 eixo = Vector3.Cross(frente, Vector3.up);
            if (eixo.sqrMagnitude < 1e-6f) return frente; // mirando reto para cima/baixo
            // Eixo = frente × cima (aponta para a esquerda no Unity); girar +extra nele levanta a frente.
            return (Quaternion.AngleAxis(extra, eixo.normalized) * frente).normalized;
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
