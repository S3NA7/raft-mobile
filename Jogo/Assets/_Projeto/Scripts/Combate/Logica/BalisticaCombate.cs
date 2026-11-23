using UnityEngine;

namespace Jogo.Combate
{
    /// <summary>
    /// Contas puras de balística e acerto de projéteis (E6, Jogo.Core).
    /// Sem cena e sem alocação: usado pelo Projetil e pelos testes automáticos.
    /// </summary>
    public static class BalisticaCombate
    {
        /// <summary>
        /// Avança um projétil por <paramref name="dt"/> segundos sob gravidade vertical
        /// (<paramref name="gravidade"/> positiva puxa para baixo, ex.: 9,81 m/s²).
        /// Usa integração do ponto médio (exata para aceleração constante).
        /// </summary>
        public static void PassoBalistico(
            Vector3 posicao,
            Vector3 velocidade,
            float gravidade,
            float dt,
            out Vector3 novaPosicao,
            out Vector3 novaVelocidade)
        {
            if (dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt))
            {
                novaPosicao = posicao;
                novaVelocidade = velocidade;
                return;
            }
            float g = Mathf.Max(0f, gravidade);
            novaPosicao = posicao + velocidade * dt + new Vector3(0f, -0.5f * g * dt * dt, 0f);
            novaVelocidade = velocidade + new Vector3(0f, -g * dt, 0f);
        }

        /// <summary>
        /// Verifica se o segmento [inicio, fim] intercepta (ou começa dentro de) uma esfera.
        /// Devolve o menor parâmetro t em [0, 1] e o ponto exato de entrada.
        /// </summary>
        public static bool SegmentoAcertaEsfera(
            Vector3 inicio,
            Vector3 fim,
            Vector3 centroEsfera,
            float raio,
            out float tAcerto,
            out Vector3 pontoAcerto)
        {
            tAcerto = 0f;
            pontoAcerto = inicio;
            if (raio <= 0f) return false;

            Vector3 m = inicio - centroEsfera;
            float r2 = raio * raio;
            float c = Vector3.Dot(m, m) - r2;
            if (c <= 0f)
            {
                // Já começou dentro da esfera.
                tAcerto = 0f;
                pontoAcerto = inicio;
                return true;
            }

            Vector3 d = fim - inicio;
            float a = Vector3.Dot(d, d);
            if (a <= 1e-10f) return false;

            float b = Vector3.Dot(m, d);
            if (b > 0f) return false; // afastando da esfera desde o início

            float discriminante = b * b - a * c;
            if (discriminante < 0f) return false;

            float t = (-b - Mathf.Sqrt(discriminante)) / a;
            if (t < 0f || t > 1f) return false;

            tAcerto = t;
            pontoAcerto = inicio + d * t;
            return true;
        }

        /// <summary>
        /// Calcula o vetor de velocidade inicial para um projétil com rapidez fixa atingir um ponto.
        /// Devolve false quando o alvo está além do alcance físico para a velocidade/gravidade informadas.
        /// </summary>
        public static bool VelocidadeInicialParaAlvo(
            Vector3 origem,
            Vector3 alvo,
            float velocidadeEscalar,
            float gravidade,
            bool arcoAlto,
            out Vector3 velocidadeInicial)
        {
            velocidadeInicial = Vector3.zero;
            if (velocidadeEscalar <= 0.01f) return false;

            Vector3 delta = alvo - origem;
            Vector3 horizontal = new Vector3(delta.x, 0f, delta.z);
            float distanciaHorizontal = horizontal.magnitude;
            float altura = delta.y;

            if (gravidade <= 0.0001f)
            {
                if (delta.sqrMagnitude <= 1e-8f) return false;
                velocidadeInicial = delta.normalized * velocidadeEscalar;
                return true;
            }

            if (distanciaHorizontal <= 0.001f)
            {
                if (delta.sqrMagnitude <= 1e-8f || altura > velocidadeEscalar * velocidadeEscalar / (2f * gravidade)) return false;
                velocidadeInicial = (altura >= 0f ? Vector3.up : Vector3.down) * velocidadeEscalar;
                return true;
            }

            float v2 = velocidadeEscalar * velocidadeEscalar;
            float v4 = v2 * v2;
            float x = distanciaHorizontal;
            float radicando = v4 - gravidade * (gravidade * x * x + 2f * altura * v2);
            if (radicando < 0f) return false;

            float raiz = Mathf.Sqrt(radicando);
            float tangente = (v2 + (arcoAlto ? raiz : -raiz)) / (gravidade * x);
            float angulo = Mathf.Atan(tangente);

            Vector3 dirHorizontal = horizontal / distanciaHorizontal;
            velocidadeInicial = (dirHorizontal * Mathf.Cos(angulo) + Vector3.up * Mathf.Sin(angulo)) * velocidadeEscalar;
            return true;
        }

        /// <summary>
        /// Dano atenuado linearmente pela distância ao centro da explosão (mínimo 25% na borda do raio).
        /// </summary>
        public static float DanoEmArea(float danoBase, float distancia, float raioExplosao)
        {
            if (danoBase <= 0f || raioExplosao <= 0f || distancia > raioExplosao) return 0f;
            float fracao = 1f - Mathf.Clamp01(distancia / raioExplosao);
            return danoBase * Mathf.Lerp(0.25f, 1f, fracao);
        }
    }
}
