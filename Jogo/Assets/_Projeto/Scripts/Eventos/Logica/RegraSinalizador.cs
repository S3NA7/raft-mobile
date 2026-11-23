using UnityEngine;

namespace Jogo.Core
{
    /// <summary>
    /// Regra pura do sinalizador (E7, GDD 12.2 com as distâncias da seção 0.3): o avião "vê" o sinal se o
    /// tiro aconteceu DENTRO da janela de passagem, a distância horizontal até a rota do avião é menor que
    /// o raio (120 m) e o tiro foi para CIMA (inclinação maior que 35°). Sem física: conta testável.
    /// </summary>
    public static class RegraSinalizador
    {
        public const float RaioPadrao = 120f;
        public const float InclinacaoMinimaPadrao = 35f;

        /// <summary>Distância no plano XZ do ponto até a RETA da rota (passa por A e B).</summary>
        public static float DistanciaAteRota(Vector2 ponto, Vector2 rotaA, Vector2 rotaB)
        {
            Vector2 direcao = rotaB - rotaA;
            float comprimento2 = direcao.sqrMagnitude;
            if (comprimento2 < 1e-6f) return Vector2.Distance(ponto, rotaA);
            float t = Vector2.Dot(ponto - rotaA, direcao) / comprimento2;
            return Vector2.Distance(ponto, rotaA + direcao * t);
        }

        /// <summary>Ângulo do tiro acima do horizonte, em graus (direção do disparo).</summary>
        public static float Inclinacao(Vector3 direcaoTiro)
        {
            if (direcaoTiro.sqrMagnitude < 1e-6f) return 0f;
            Vector3 d = direcaoTiro.normalized;
            return Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        public static bool AviaoVe(bool dentroDaJanela, float distanciaAteRota, float inclinacaoGraus,
            float raio = RaioPadrao, float inclinacaoMinima = InclinacaoMinimaPadrao)
        {
            return dentroDaJanela && distanciaAteRota < raio && inclinacaoGraus > inclinacaoMinima;
        }
    }
}
