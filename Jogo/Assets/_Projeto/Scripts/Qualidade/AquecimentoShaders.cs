using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace Jogo.Qualidade
{
    /// <summary>
    /// A8-09: prepara, no carregamento, as variantes de shader que o jogo usa (gravadas das provas no Play pelo
    /// RegistradorVariantes). Sem isso, a primeira vez que um material aparece pode custar um quadro longo no meio
    /// da partida. Em build de desenvolvimento o Unity também registra no log cada variante preparada e o tempo
    /// dela, que é a prova de quais ainda ficaram de fora.
    /// </summary>
    public static class AquecimentoShaders
    {
        public const string CaminhoResources = "Aquecimento/VariantesJogo";

        /// <summary>Variantes aquecidas no carregamento (0 = sem lista ou no Unity sem janela).</summary>
        public static int Aquecidas { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Aquecer()
        {
            Aquecidas = 0;
            if (Debug.isDebugBuild && !Application.isEditor) GraphicsSettings.logWhenShaderIsCompiled = true;
            if (Application.isBatchMode) return; // as provas no PC compilam os shaders na hora

            var colecao = Resources.Load<ShaderVariantCollection>(CaminhoResources);
            if (colecao == null || colecao.isWarmedUp) return;
            var relogio = Stopwatch.StartNew();
            colecao.WarmUp();
            Aquecidas = colecao.variantCount;
            Debug.Log($"[Aquecimento] {colecao.variantCount} variantes de {colecao.shaderCount} shaders em {relogio.ElapsedMilliseconds} ms");
        }
    }
}
