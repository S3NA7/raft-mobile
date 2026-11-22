using Jogo.Core;
using Jogo.Qualidade;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Monta a cena de estresse (C0-07) a partir da cena do jogo: abre a Mar.unity, desliga o save,
    /// acrescenta a chuva PROVISÓRIA (partículas presas ao jogador) e o componente CenaEstresse
    /// (jangada 10×10, 2 andares, 60 entulhos, ilha à vista) e salva como Estresse.unity.
    /// A Mar.unity não muda.
    ///
    /// - No editor: menu Jogo > Montar cena de estresse.
    /// - Pelo terminal: ferramentas\rodar-no-unity.ps1 -Metodo Jogo.Ferramentas.MontarCenaEstresse.Montar
    /// - APK com só esta cena: ferramentas\gerar-apk.ps1 -Estresse
    /// </summary>
    public static class MontarCenaEstresse
    {
        private const string CenaJogo = "Assets/_Projeto/Cenas/Mar.unity";
        public const string CaminhoCena = "Assets/_Projeto/Cenas/Estresse.unity";
        private const string Marca = "[MontarCenaEstresse]";

        [MenuItem("Jogo/Montar cena de estresse", priority = 1)]
        public static void MontarMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Montar();
        }

        public static void Montar()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CenaJogo) == null)
            {
                Debug.LogError($"{Marca} Falta a cena do jogo ({CenaJogo}). Rode antes Jogo > Montar cena do jogo.");
                return;
            }
            Scene cena = EditorSceneManager.OpenScene(CenaJogo, OpenSceneMode.Single);

            Partida partida = Object.FindAnyObjectByType<Partida>();
            if (partida == null)
            {
                Debug.LogError($"{Marca} A cena do jogo não tem Partida.");
                return;
            }
            var dados = new SerializedObject(partida);
            dados.FindProperty("usarSave").boolValue = false; // nunca mexe no save do jogador
            dados.ApplyModifiedPropertiesWithoutUndo();

            // A chuva fina e a tempestade já vêm da cena do jogo (P1-06); a CenaEstresse liga a tempestade.

            new GameObject("CenaEstresse").AddComponent<CenaEstresse>();

            EditorSceneManager.SaveScene(cena, CaminhoCena); // "salvar como": a Mar.unity fica igual
            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} Cena salva em {CaminhoCena}");
        }
    }
}
