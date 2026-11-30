using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Ilha vista de cima, para a navegação dos navios (posição do Unity, no plano XZ).</summary>
    public readonly struct ZonaIlha
    {
        /// <summary>Folga entre a costa de verdade e a zona em que navio nenhum planeja passar.</summary>
        public const float Margem = 28f;

        public readonly Vector2 centro;
        /// <summary>Até onde vai a água rasa, medido na máscara da costa (maior que o raioPraia do bioma).</summary>
        public readonly float raioCosta;
        public float RaioExclusao => raioCosta + Margem;

        public ZonaIlha(Vector2 centro, float raioCosta)
        {
            this.centro = centro;
            this.raioCosta = raioCosta;
        }
    }

    /// <summary>
    /// FIX-02: o navio pirata contorna as ilhas. São só contas no plano XZ, sem física e sem lixo. São três camadas:
    /// escolher por onde entrar (<see cref="EscolherEntrada"/>), contornar pela tangente (<see cref="Desviar"/>) e, por
    /// segurança, nunca deixar o casco chegar à costa (<see cref="Prender"/>).
    /// </summary>
    public static class RotaIlha
    {
        /// <summary>O desvio começa esta distância antes da zona de exclusão.</summary>
        public const float FaixaDesvio = 15f;
        private const int DirecoesTestadas = 24;

        /// <summary>O segmento entre os dois pontos passa por dentro do círculo?</summary>
        public static bool RetaCruza(Vector2 de, Vector2 ate, Vector2 centro, float raio)
        {
            Vector2 trecho = ate - de;
            float comprimento2 = trecho.sqrMagnitude;
            float t = comprimento2 > 1e-6f ? Mathf.Clamp01(Vector2.Dot(centro - de, trecho) / comprimento2) : 0f;
            return (de + trecho * t - centro).sqrMagnitude < raio * raio;
        }

        /// <summary>A entrada fica fora das ilhas e a reta até a jangada não passa por nenhuma?</summary>
        public static bool EntradaLivre(Vector2 entrada, Vector2 jangada, ZonaIlha[] zonas, int quantidade)
        {
            for (int i = 0; i < quantidade; i++)
                if (RetaCruza(entrada, jangada, zonas[i].centro, zonas[i].RaioExclusao)) return false;
            return true;
        }

        /// <summary>
        /// Ponto de entrada do navio. Perto de uma ilha, começa pelo lado oposto a ela (mar aberto); senão, pela
        /// direção preferida. Depois testa as outras, cada vez mais longe da primeira. Devolve false quando nenhuma
        /// serve: a jangada está encostada numa ilha, e quem chama adia o ataque. Mesmo assim, <paramref name="entrada"/>
        /// traz o lado do mar aberto, para os navios que precisam vir (o do final e os de depuração).
        /// </summary>
        public static bool EscolherEntrada(Vector2 jangada, Vector2 preferida, float distancia, ZonaIlha[] zonas,
            int quantidade, out Vector2 entrada)
        {
            Vector2 primeira = preferida.sqrMagnitude > 1e-6f ? preferida.normalized : Vector2.up;
            float menorFolga = float.MaxValue;
            for (int i = 0; i < quantidade; i++)
            {
                Vector2 daIlha = jangada - zonas[i].centro;
                float ate = daIlha.magnitude, folga = ate - zonas[i].RaioExclusao;
                if (folga > distancia || folga >= menorFolga) continue; // longe: nenhuma entrada passa por ela
                menorFolga = folga;
                primeira = ate > 1e-3f ? daIlha / ate : primeira;
            }
            for (int i = 0; i < DirecoesTestadas; i++)
            {
                // 0, +15°, −15°, +30°, −30°... até a direção oposta.
                float angulo = ((i + 1) / 2) * (360f / DirecoesTestadas) * ((i & 1) == 1 ? 1f : -1f);
                entrada = jangada + Girar(primeira, angulo) * distancia;
                if (EntradaLivre(entrada, jangada, zonas, quantidade)) return true;
            }
            entrada = jangada + primeira * distancia;
            return false;
        }

        /// <summary>
        /// Direção (unitária) de quem quer ir de <paramref name="posicao"/> na direção <paramref name="desejada"/>, já
        /// contornando as ilhas próximas pela tangente mais curta. O destino vale quando está dentro da zona (a jangada
        /// encostada na praia): o navio chega só até a distância dele, nunca mais perto da ilha.
        /// </summary>
        public static Vector2 Desviar(Vector2 posicao, Vector2 desejada, Vector2 destino, ZonaIlha[] zonas, int quantidade,
            float raioCasco)
        {
            if (desejada.sqrMagnitude < 1e-8f) return Vector2.up;
            Vector2 direcao = desejada.normalized;
            for (int i = 0; i < quantidade; i++)
            {
                Vector2 radial = posicao - zonas[i].centro;
                float distancia = radial.magnitude;
                radial = distancia > 1e-3f ? radial / distancia : -direcao;
                float limite = Limite(zonas[i], destino, raioCasco);
                if (distancia >= limite + FaixaDesvio) continue;

                float paraDentro = -Vector2.Dot(direcao, radial);
                float forca = Mathf.Clamp01((limite + FaixaDesvio - distancia) / FaixaDesvio);
                if (paraDentro > 0f)
                {
                    // Tira a parte que aponta para a ilha e a troca por andar de lado, pelo lado mais curto.
                    Vector2 tangente = new Vector2(-radial.y, radial.x);
                    float lado = direcao.x * tangente.x + direcao.y * tangente.y >= 0f ? 1f : -1f;
                    direcao += radial * (paraDentro * forca) + tangente * (lado * paraDentro * forca);
                }
                if (distancia < limite) // já dentro da zona: volta para o mar aberto
                    direcao += radial * Mathf.Clamp01((limite - distancia) / ZonaIlha.Margem) * 1.5f;
                direcao = direcao.sqrMagnitude > 1e-6f ? direcao.normalized : radial;
            }
            return direcao;
        }

        /// <summary>Trava final: põe o navio para fora se algum ponto do casco for encostar na costa.</summary>
        public static Vector2 Prender(Vector2 posicao, ZonaIlha[] zonas, int quantidade, float raioCasco)
        {
            for (int i = 0; i < quantidade; i++)
            {
                float minimo = zonas[i].raioCosta + raioCasco;
                Vector2 radial = posicao - zonas[i].centro;
                float distancia = radial.magnitude;
                if (distancia >= minimo) continue;
                posicao = zonas[i].centro + (distancia > 1e-3f ? radial / distancia : Vector2.up) * minimo;
            }
            return posicao;
        }

        /// <summary>
        /// Lado para encostar numa jangada perto de uma ilha: o mar aberto. Devolve false (e não muda nada) quando a
        /// jangada está longe de todas.
        /// </summary>
        public static bool LadoDoMar(Vector2 jangada, ZonaIlha[] zonas, int quantidade, ref Vector2 lado)
        {
            float menorFolga = 0f;
            bool achou = false;
            for (int i = 0; i < quantidade; i++)
            {
                Vector2 daIlha = jangada - zonas[i].centro;
                float folga = daIlha.magnitude - zonas[i].RaioExclusao;
                if (folga >= menorFolga || daIlha.sqrMagnitude < 1e-6f) continue;
                menorFolga = folga;
                lado = daIlha.normalized;
                achou = true;
            }
            return achou;
        }

        /// <summary>Até que distância do centro o navio pode chegar: a zona inteira ou, se o destino estiver nela, a dele.</summary>
        private static float Limite(in ZonaIlha zona, Vector2 destino, float raioCasco) =>
            Mathf.Clamp((destino - zona.centro).magnitude, zona.raioCosta + raioCasco, zona.RaioExclusao);

        private static Vector2 Girar(Vector2 v, float graus)
        {
            float rad = graus * Mathf.Deg2Rad, c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
    }
}
