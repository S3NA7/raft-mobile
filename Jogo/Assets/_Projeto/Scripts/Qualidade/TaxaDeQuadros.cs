using UnityEngine;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Aplica a taxa de quadros ao abrir o jogo: 60 fps (ConfiguracaoQualidade.fpsAlvo) e sem VSync.
    /// No Android quem dá o ritmo é o Optimized Frame Pacing, que também avisa o sistema da taxa do
    /// jogo (o S24 FE não oferece um modo de tela fixo em 60 Hz para o app escolher: medido na C0-05).
    ///
    /// No APK de comparação de API gráfica (símbolo JOGO_COMPARACAO) o limite sobe para 120,
    /// para ver qual API rende mais.
    /// </summary>
    public static class TaxaDeQuadros
    {
        /// <summary>Limite do APK de comparação (a tela do S24 FE vai até 120 Hz).</summary>
        public const int FpsComparacao = 120;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AplicarAoAbrir()
        {
#if JOGO_COMPARACAO
            Aplicar(FpsComparacao);
#else
            Aplicar(ConfiguracaoQualidade.Atual.fpsAlvo);
#endif
        }

        /// <summary>Muda a taxa de quadros (a tela de configurações vai usar isto: 30 ou 60).</summary>
        public static void Aplicar(int fps)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = fps;
        }
    }
}
