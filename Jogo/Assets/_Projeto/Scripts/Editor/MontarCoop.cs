using System;
using Jogo.Core;
using Jogo.Jogador;
using UnityEditor;
using UnityEngine;

namespace Jogo.Ferramentas
{
    public static class MontarCoop
    {
        public const string Caminho = "Assets/_Projeto/Resources/ConfiguracaoCoop.asset";

        [MenuItem("Jogo/Cooperativo/Montar configuração")]
        public static void Montar()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Saia do Play antes de montar o cooperativo.");
            var config = AssetDatabase.LoadAssetAtPath<ConfiguracaoCoop>(Caminho);
            if (config == null)
            {
                if (!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(Caminho)))
                    throw new InvalidOperationException("Já existe outro tipo de asset no caminho da configuração cooperativa.");
                if (!AssetDatabase.IsValidFolder("Assets/_Projeto/Resources"))
                    AssetDatabase.CreateFolder("Assets/_Projeto", "Resources");
                config = ScriptableObject.CreateInstance<ConfiguracaoCoop>();
                AssetDatabase.CreateAsset(config, Caminho);
            }

            if (CompletarAusentes(config)) EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config);
            Debug.Log("Configuração cooperativa pronta; ajustes existentes preservados. Escalas sem números no GDD começam em 1.");
        }

        /// <summary>Não redefine campos existentes, nem mesmo ajustes iguais a zero.</summary>
        public static bool CompletarAusentes(ConfiguracaoCoop config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            bool mudou = false;
            if (config.vidaTubaroes == null) { config.vidaTubaroes = new EscalaCoop(); mudou = true; }
            if (config.numeroEsqueletos == null) { config.numeroEsqueletos = new EscalaCoop(); mudou = true; }
            if (config.vidaChefe == null) { config.vidaChefe = new EscalaCoop(); mudou = true; }
            if (config.saque == null) { config.saque = new EscalaCoop(); mudou = true; }
            return mudou;
        }
    }
}
