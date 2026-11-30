using Jogo.Qualidade;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Fotógrafo automático (C0-08): roda o <see cref="FotografoVistas"/> na cena de estresse (fixa e
    /// sem save, sempre igual, para comparar antes e depois). Os PNG ficam em
    /// C:\RAFT-MOBILE\Capturas\AAAAMMDD-HHMMSS\ e uma cópia em Capturas\ultimas\.
    ///
    /// - No editor: menu Jogo > Tirar prints das vistas de referência.
    /// - Pelo terminal: ferramentas\fotografar.ps1 (Unity COM placa de vídeo e SEM -quit).
    /// </summary>
    public static class FotografoAutomatico
    {
        [MenuItem("Jogo/Tirar prints das vistas de referência", priority = 23)]
        public static void TirarMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Iniciar(sairNoFim: false);
        }

        /// <summary>Chamado pelo terminal (sem -quit): fecha o Unity com 0 (9 prints) ou 1 (falhou).</summary>
        public static void TirarPeloTerminal() => Iniciar(sairNoFim: true);

        /// <summary>E5+: fotografa a ilha temática no jogo (FotografoIlha), carregada perto da jangada.</summary>
        public static void TirarIlhaTematica()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MontarCenaEstresse.CaminhoCena) == null) MontarCenaEstresse.Montar();
            ExecutorNoPlay.Iniciar(MontarCenaEstresse.CaminhoCena, typeof(FotografoIlha), true, 240f);
        }

        /// <summary>Frente 2-A (portão): sequência do tubarão rodeando, atacando e recuando (FotografoTubarao).</summary>
        public static void TirarSequenciaTubarao()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MontarCenaEstresse.CaminhoCena) == null) MontarCenaEstresse.Montar();
            ExecutorNoPlay.Iniciar(MontarCenaEstresse.CaminhoCena, typeof(FotografoTubarao), true, 240f);
        }

        /// <summary>E6: prova que cada arma mata o tubarão e o canhão acerta o alvo a 40 m (ProvaCombate).</summary>
        public static void ProvarCombate()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MontarCenaEstresse.CaminhoCena) == null) MontarCenaEstresse.Montar();
            ExecutorNoPlay.Iniciar(MontarCenaEstresse.CaminhoCena, typeof(ProvaCombate), true, 300f);
        }

        /// <summary>E9: prova render, abordagem, convés com ondas grandes, saque, afundar e memória (ProvaNavio).</summary>
        public static void ProvarNavio()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MontarCenaEstresse.CaminhoCena) == null) MontarCenaEstresse.Montar();
            // Bloco A: a 1ª foto do T1 ("1-chegada") saía preta e verde-neon com os shaders provisórios da
            // compilação em segundo plano, o mesmo defeito que as vistas já corrigiam abaixo.
            ShadersSincronosAteOFim();
            ExecutorNoPlay.Iniciar(MontarCenaEstresse.CaminhoCena, typeof(ProvaNavio), true, 360f);
        }

        /// <summary>FIX-02: com uma ilha no caminho, o navio contorna e nunca encosta o casco na costa (ProvaNavioIlha).</summary>
        public static void ProvarNavioIlha()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MontarCenaEstresse.CaminhoCena) == null) MontarCenaEstresse.Montar();
            ExecutorNoPlay.Iniciar(MontarCenaEstresse.CaminhoCena, typeof(ProvaNavioIlha), true, 600f);
        }

        /// <summary>V1-02: prova da construção 3D, com a casa 12×12×3 (ProvaConstrucao).</summary>
        public static void ProvarConstrucao()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MontarCenaEstresse.CaminhoCena) == null) MontarCenaEstresse.Montar();
            ShadersSincronosAteOFim();
            ExecutorNoPlay.Iniciar(MontarCenaEstresse.CaminhoCena, typeof(ProvaConstrucao), true, 420f);
        }

        /// <summary>E12: prova o final (farol, passagem especial, sinais, resgate, modo livre) — ProvaFinal.</summary>
        public static void ProvarFinal()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MontarCenaEstresse.CaminhoCena) == null) MontarCenaEstresse.Montar();
            ExecutorNoPlay.Iniciar(MontarCenaEstresse.CaminhoCena, typeof(ProvaFinal), true, 480f);
        }

        private static void Iniciar(bool sairNoFim)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MontarCenaEstresse.CaminhoCena) == null) MontarCenaEstresse.Montar();
            // Shaders compilados na hora (sem a versão provisória da compilação em segundo plano):
            // o primeiro print saía com cores erradas.
            ShadersSincronosAteOFim();
            ExecutorNoPlay.Iniciar(MontarCenaEstresse.CaminhoCena, typeof(FotografoVistas), sairNoFim, 300f);
        }

        /// <summary>Compila os shaders na hora até o fim da execução no Play e depois devolve a configuração do projeto.</summary>
        private static void ShadersSincronosAteOFim()
        {
            bool antes = EditorSettings.asyncShaderCompilation;
            EditorSettings.asyncShaderCompilation = false;
            System.Action<bool> devolver = null;
            devolver = _ =>
            {
                EditorSettings.asyncShaderCompilation = antes; // não muda a configuração do projeto
                ExecutorNoPlay.AntesDeFinalizar -= devolver;
            };
            ExecutorNoPlay.AntesDeFinalizar += devolver;
        }
    }
}
