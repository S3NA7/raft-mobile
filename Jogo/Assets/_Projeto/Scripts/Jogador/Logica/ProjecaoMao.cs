using UnityEngine;

namespace Jogo.Jogador
{
    /// <summary>Projeção pura: um campo de visão próprio, sem outra câmera ou passe de desenho.</summary>
    public static class ProjecaoMao
    {
        public const float CampoVisual = 73f;
        public const float ProporcaoReferencia = 16f / 9f;
        public const float Profundidade = .85f;
        public const float CentroX = .625f;
        public const float CentroY = .24f;
        // Onde o ITEM pode aparecer (a mão é que fica em 55–70% da largura, no terço de baixo). Medido na HUD de
        // verdade pelo HudLayoutTestes em 19,5:9, 20:9 e 16:9: os botões da direita começam em 79% da largura, a
        // barra de itens vai até 14% da altura e o joystick até 17% × 30%. Cada item usa a zona em que fica maior.
        /// <summary>Estreita e alta, à direita da mira: lança, vara, pá, espada, tocha.</summary>
        public static readonly Rect ZonaAlta = Rect.MinMaxRect(.545f, .165f, .775f, .97f);
        /// <summary>Larga e baixa, abaixo da mira: arco e besta, que são abertos para os lados.</summary>
        public static readonly Rect ZonaBaixa = Rect.MinMaxRect(.20f, .165f, .775f, .44f);
        public static Vector3 PosicaoReferencia => Posicao(CampoVisual, ProporcaoReferencia);
        public static Quaternion GiroRepouso => Quaternion.Euler(26f, -14f, 10f);

        public static Vector3 Posicao(float fovVertical, float proporcao)
        {
            float meio = Profundidade * Mathf.Tan(fovVertical * Mathf.Deg2Rad * .5f);
            return new Vector3((CentroX * 2f - 1f) * meio * proporcao,
                (CentroY * 2f - 1f) * meio, Profundidade);
        }

        /// <summary>
        /// A escala é aplicada ANTES da pose, no espaço da câmera. X/Y compensam a projeção,
        /// Z fica intacto: até os oito cantos de objetos profundos conservam a posição na tela.
        /// Escala uniforme e deslocamento do pivô sozinhos não corrigiriam os cantos em profundidades diferentes.
        /// </summary>
        public static Vector3 Escala(float fovVertical, float proporcao)
        {
            float fator = Mathf.Tan(fovVertical * Mathf.Deg2Rad * .5f)
                / Mathf.Tan(CampoVisual * Mathf.Deg2Rad * .5f);
            return new Vector3(fator * proporcao / ProporcaoReferencia, fator, 1f);
        }

        /// <summary>Maior escala (até <paramref name="limite"/>) que mantém um ponto, relativo à pega, dentro da zona.</summary>
        public static float LimitarEscala(Vector3 ponto, float limite, Rect zona)
        {
            float Esquerda = zona.xMin, Direita = zona.xMax, Baixo = zona.yMin, Cima = zona.yMax;
            Vector3 origem = PosicaoReferencia;
            float tangente = Mathf.Tan(CampoVisual * Mathf.Deg2Rad * .5f);
            float horizontal = tangente * ProporcaoReferencia;
            limite = Plano(ponto.x - (2f * Direita - 1f) * horizontal * ponto.z,
                (2f * Direita - 1f) * horizontal * origem.z - origem.x, limite);
            limite = Plano((2f * Esquerda - 1f) * horizontal * ponto.z - ponto.x,
                origem.x - (2f * Esquerda - 1f) * horizontal * origem.z, limite);
            limite = Plano(ponto.y - (2f * Cima - 1f) * tangente * ponto.z,
                (2f * Cima - 1f) * tangente * origem.z - origem.y, limite);
            limite = Plano((2f * Baixo - 1f) * tangente * ponto.z - ponto.y,
                origem.y - (2f * Baixo - 1f) * tangente * origem.z, limite);
            return Plano(-ponto.z, origem.z - .08f, limite);
        }

        private static float Plano(float crescimento, float margem, float limite)
            => crescimento > 0f ? Mathf.Min(limite, margem / crescimento) : limite;
    }
}
