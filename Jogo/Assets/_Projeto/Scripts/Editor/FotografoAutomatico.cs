using System;
using System.IO;
using Jogo.Qualidade;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Fotógrafo automático (C0-08): abre a cena de estresse (fixa e sem save, sempre igual, para
    /// comparar antes e depois), entra no Play, tira os prints das 6 vistas de referência e sai.
    /// Os PNG ficam em C:\RAFT-MOBILE\Capturas\AAAAMMDD-HHMMSS\ e uma cópia em Capturas\ultimas\.
    ///
    /// - No editor: menu Jogo > Tirar prints das vistas de referência.
    /// - Pelo terminal: ferramentas\fotografar.ps1 (Unity COM placa de vídeo e SEM -quit).
    /// </summary>
    [InitializeOnLoad]
    public static class FotografoAutomatico
    {
        private const string ChavePendente = "Jogo.Fotografo.Pendente";
        private const string ChaveSair = "Jogo.Fotografo.SairNoFim";
        private const string ChaveInicio = "Jogo.Fotografo.Inicio";
        private const double LimiteSegundos = 300;
        private const string Marca = "[FotografoAutomatico]";

        public static string PastaCapturas => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Capturas"));

        // Entrar no Play recarrega os scripts: os avisos são registrados de novo a cada recarga.
        static FotografoAutomatico()
        {
            EditorApplication.playModeStateChanged += AoMudarModo;
            EditorApplication.update += VigiarTempo;
        }

        [MenuItem("Jogo/Tirar prints das vistas de referência", priority = 23)]
        public static void TirarMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Iniciar(sairNoFim: false);
        }

        /// <summary>Chamado pelo terminal (sem -quit): fecha o Unity com 0 (6 prints) ou 1 (falhou).</summary>
        public static void TirarPeloTerminal() => Iniciar(sairNoFim: true);

        private static void Iniciar(bool sairNoFim)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MontarCenaEstresse.CaminhoCena) == null) MontarCenaEstresse.Montar();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MontarCenaEstresse.CaminhoCena) == null)
            {
                Terminar(0, "não consegui montar a cena de estresse", sairNoFim);
                return;
            }
            EditorSceneManager.OpenScene(MontarCenaEstresse.CaminhoCena, OpenSceneMode.Single);
            SessionState.SetBool(ChavePendente, true);
            SessionState.SetBool(ChaveSair, sairNoFim);
            SessionState.SetFloat(ChaveInicio, (float)EditorApplication.timeSinceStartup);
            Debug.Log($"{Marca} Entrando no Play para fotografar...");
            EditorApplication.EnterPlaymode();
        }

        private static void AoMudarModo(PlayModeStateChange estado)
        {
            if (estado != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(ChavePendente, false)) return;
            SessionState.SetBool(ChavePendente, false);

            string pasta = Path.Combine(PastaCapturas, DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            var fotografo = new GameObject("FotografoVistas").AddComponent<FotografoVistas>();
            fotografo.Configurar(pasta, (quantas, erro) => AoTerminarFotos(pasta, quantas, erro));
        }

        private static void AoTerminarFotos(string pasta, int quantas, string erro)
        {
            if (erro == null && quantas > 0)
            {
                // Cópia em "ultimas", para achar sempre no mesmo lugar.
                string ultimas = Path.Combine(PastaCapturas, "ultimas");
                if (Directory.Exists(ultimas)) Directory.Delete(ultimas, true);
                Directory.CreateDirectory(ultimas);
                foreach (string arquivo in Directory.GetFiles(pasta, "*.png")) File.Copy(arquivo, Path.Combine(ultimas, Path.GetFileName(arquivo)));
            }
            Terminar(quantas, erro, SessionState.GetBool(ChaveSair, false), pasta);
        }

        private static void Terminar(int quantas, string erro, bool sairNoFim, string pasta = null)
        {
            if (erro != null) Debug.LogError($"{Marca} ERRO: {erro}");
            else Debug.Log($"{Marca} {quantas} prints salvos em {pasta}");
            SessionState.SetBool(ChaveSair, false);
            SessionState.SetFloat(ChaveInicio, 0f);

            if (sairNoFim) EditorApplication.Exit(erro == null && quantas == 6 ? 0 : 1);
            else if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
        }

        /// <summary>Pelo terminal, nunca fica preso: passou do limite, fecha o Unity com erro.</summary>
        private static void VigiarTempo()
        {
            if (!SessionState.GetBool(ChaveSair, false)) return;
            float inicio = SessionState.GetFloat(ChaveInicio, 0f);
            if (inicio <= 0f || EditorApplication.timeSinceStartup - inicio < LimiteSegundos) return;
            Debug.LogError($"{Marca} ERRO: passou de {LimiteSegundos:0} s sem terminar os prints.");
            EditorApplication.Exit(1);
        }
    }
}
