using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Altura e inclinação de um corpo boiando a partir de 5 leituras das ondas.</summary>
    public struct ResultadoFlutuacao
    {
        public float altura;
        public float inclinacaoX; // graus (+X abaixa a frente)
        public float inclinacaoZ; // graus (+Z levanta o lado direito)
    }

    /// <summary>
    /// Conta pura da flutuação (E9, GDD 0.4): a mesma que a jangada sempre usou, agora compartilhada com o
    /// navio. Média com peso 2 no centro e inclinação pelos lados opostos, limitada. Nunca mexe nas ondas.
    /// </summary>
    public static class CalculoFlutuacao
    {
        public static ResultadoFlutuacao Calcular(float hCentro, float hDireita, float hEsquerda, float hFrente, float hTras,
            float meiaLargura, float meioComprimento, float alturaSobreAgua, float intensidadeBalanco, float inclinacaoMaxima)
        {
            meiaLargura = Mathf.Max(meiaLargura, 0.01f);
            meioComprimento = Mathf.Max(meioComprimento, 0.01f);
            float anguloFrente = Mathf.Atan2(hFrente - hTras, meioComprimento * 2f) * Mathf.Rad2Deg;
            float anguloLado = Mathf.Atan2(hDireita - hEsquerda, meiaLargura * 2f) * Mathf.Rad2Deg;
            return new ResultadoFlutuacao
            {
                altura = (hCentro * 2f + hDireita + hEsquerda + hFrente + hTras) / 6f + alturaSobreAgua,
                inclinacaoX = Mathf.Clamp(-anguloFrente * intensidadeBalanco, -inclinacaoMaxima, inclinacaoMaxima),
                inclinacaoZ = Mathf.Clamp(anguloLado * intensidadeBalanco, -inclinacaoMaxima, inclinacaoMaxima),
            };
        }

        /// <summary>Suavização que não depende da taxa de quadros (1 no primeiro quadro).</summary>
        public static float Fator(float suavizacao, float dt, bool primeiroQuadro) =>
            primeiroQuadro ? 1f : 1f - Mathf.Exp(-suavizacao * dt);
    }
}
