using UnityEngine;

namespace Jogo.Construcao
{
    /// <summary>
    /// Paleta única de pintura das peças da construção 3D (8 tons náuticos).
    /// <para>
    /// A pintura multiplica a cor de vértice (<c>COLOR</c>) dentro do <see cref="CombinadorConstrucao3D"/>,
    /// sem criar materiais extras nem usar MaterialPropertyBlock.
    /// </para>
    /// <para>
    /// Conferido em <c>Shaders/Toon.shader</c> (linha 257) e <c>Materiais/MadeiraJangada.mat</c>:
    /// o shader <c>Jogo/Toon</c> já lê <c>half4 cor : COLOR</c> e calcula
    /// <c>SAMPLE_TEXTURE2D(_BaseMap, ...) * _BaseColor * entrada.cor</c> direto em espaço linear.
    /// Como o projeto usa <see cref="ColorSpace.Linear"/> e a GPU não converte o atributo de cor de vértice
    /// de sRGB para linear automaticamente, <see cref="Cor(int)"/> devolve o tom em sRGB (para a interface
    /// e uso geral) e <see cref="CorParaVertice(int)"/> devolve o mesmo tom já convertido para linear
    /// (quando o projeto está em espaço linear), evitando cores lavadas na madeira.
    /// </para>
    /// </summary>
    public static class PaletaPintura
    {
        public const int Quantidade = 8;

        private const string IdItemTinta = "tinta";

        // Tons em sRGB: 0 = madeira crua (branco puro, identidade); 1..7 = tons náuticos discretos
        // calibrados com claridade suficiente para não escurecer demais ao multiplicar a madeira.
        private static readonly Color32[] CoresSrgb =
        {
            new Color32(255, 255, 255, 255), // 0: madeira crua (sem alteração)
            new Color32(242, 236, 224, 255), // 1: branco gasto
            new Color32(118, 152, 196, 255), // 2: azul-marinho
            new Color32(170, 212, 230, 255), // 3: azul-claro
            new Color32(152, 202, 182, 255), // 4: verde-mar
            new Color32(218, 126, 110, 255), // 5: vermelho-barco
            new Color32(234, 202, 130, 255), // 6: amarelo-ocre
            new Color32(142, 148, 156, 255), // 7: grafite
        };

        private static readonly Color32[] CoresLineares = CriarTabelaLinear();

        /// <summary>Cor da paleta em sRGB (índice 0 = madeira crua / branco). Índices inválidos devolvem 0.</summary>
        public static Color32 Cor(int indice)
        {
            if ((uint)indice >= Quantidade) return CoresSrgb[0];
            return CoresSrgb[indice];
        }

        /// <summary>
        /// Cor pronta para gravar no canal <c>COLOR</c> da malha: em espaço linear no projeto Linear,
        /// ou em sRGB se o espaço ativo for Gamma. Sem alocação.
        /// </summary>
        public static Color32 CorParaVertice(int indice)
        {
            if ((uint)indice >= Quantidade) return CoresSrgb[0];
            if (indice == 0) return CoresSrgb[0];
            return QualitySettings.activeColorSpace == ColorSpace.Linear
                ? CoresLineares[indice]
                : CoresSrgb[indice];
        }

        /// <summary>Item de tinta gasto para pintar nesta cor: "tinta" para 1..7, null para 0 (madeira crua).</summary>
        public static string IdTinta(int indice)
        {
            return indice >= 1 && indice < Quantidade ? IdItemTinta : null;
        }

        private static Color32[] CriarTabelaLinear()
        {
            var tabela = new Color32[Quantidade];
            for (int i = 0; i < Quantidade; i++)
            {
                Color32 srgb = CoresSrgb[i];
                if (i == 0)
                {
                    tabela[i] = srgb;
                    continue;
                }
                Color linear = ((Color)srgb).linear;
                tabela[i] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(linear.r * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(linear.g * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(linear.b * 255f), 0, 255),
                    srgb.a);
            }
            return tabela;
        }
    }
}
