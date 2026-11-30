using System;
using Jogo.Core;
using Jogo.Inimigos;
using UnityEditor;
using UnityEngine;

namespace Jogo.Ferramentas
{
    public static class MontarEspeciesTubarao
    {
        public const string Pasta = "Assets/_Projeto/Resources/Especies";

        [MenuItem("Jogo/Inimigos/Montar espécies de tubarão")]
        public static void Montar()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Saia do Play antes de montar as espécies.");
            if (!AssetDatabase.IsValidFolder("Assets/_Projeto/Resources"))
                AssetDatabase.CreateFolder("Assets/_Projeto", "Resources");
            if (!AssetDatabase.IsValidFolder(Pasta)) AssetDatabase.CreateFolder("Assets/_Projeto/Resources", "Especies");
            MontarUma(LogicaTubarao.IdComum, false);
            MontarUma(LogicaTubarao.IdMartelo, true);
            Debug.Log("Espécies preparadas; valores existentes preservados. Martelo novo permanece sem prefab.");
        }

        private static void MontarUma(string id, bool martelo)
        {
            string caminho = Pasta + "/" + id + ".asset";
            var especie = AssetDatabase.LoadAssetAtPath<EspecieTubarao>(caminho);
            bool novo = especie == null;
            if (novo)
            {
                if (!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(caminho)))
                    throw new InvalidOperationException("Outro tipo de asset já ocupa " + caminho);
                especie = ScriptableObject.CreateInstance<EspecieTubarao>();
                Preparar(especie, true, martelo, Balanceamento.Atual);
                if (!martelo) especie.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/_Projeto/Resources/Modelos/Personagens/Tubarao.prefab");
                AssetDatabase.CreateAsset(especie, caminho);
            }
            // Salva edições pendentes do Arthur sem redefinir nenhum campo, inclusive zero/null.
            AssetDatabase.SaveAssetIfDirty(especie);
        }

        /// <summary>Permite verificar a preservação sem escrever assets durante testes EditMode.</summary>
        public static bool Preparar(EspecieTubarao especie, bool novo, bool martelo, Balanceamento atual)
        {
            if (especie == null) throw new ArgumentNullException(nameof(especie));
            if (!novo) return false;
            especie.AplicarPadroesIniciais(atual, martelo);
            return true;
        }
    }
}
