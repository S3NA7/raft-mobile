using Jogo.Audio;
using Jogo.Progressao;
using UnityEditor;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Monta no editor os assets padrão da Fase E2 (progressão):
    /// - <c>Assets/_Projeto/Resources/ConfigProgressao.asset</c> com a curva, fontes/tetos e desbloqueios da seção 5 do GDD;
    /// - ganchos de áudio vazios <c>nivel_subiu.asset</c> e <c>desbloqueio.asset</c> em <c>Resources/Audio/</c>.
    /// </summary>
    public static class MontarProgressao
    {
        private const string PastaResources = "Assets/_Projeto/Resources";
        private const string PastaAudio = PastaResources + "/Audio";
        public const string CaminhoConfig = PastaResources + "/ConfigProgressao.asset";

        [MenuItem("Jogo/Montar progressão (E2)", priority = 55)]
        public static void Montar()
        {
            GarantirPasta(PastaResources);
            GarantirPasta(PastaAudio);

            var config = AssetDatabase.LoadAssetAtPath<ConfigProgressao>(CaminhoConfig);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<ConfigProgressao>();
                AssetDatabase.CreateAsset(config, CaminhoConfig);
            }

            config.AplicarPadroes();
            EditorUtility.SetDirty(config);

            GarantirEventoAudio("nivel_subiu");
            GarantirEventoAudio("desbloqueio");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[MontarProgressao] ConfigProgressao montado em {CaminhoConfig}: " +
                      $"curva {config.xpBase}+{config.xpPorNivel}·n (máx. {config.nivelMaximo}), " +
                      $"{config.fontes.Length} fontes e {config.desbloqueios.Length} desbloqueios.");
        }

        private static void GarantirEventoAudio(string id)
        {
            string caminho = PastaAudio + "/" + id + ".asset";
            var evento = AssetDatabase.LoadAssetAtPath<EventoAudio>(caminho);
            if (evento != null) return;

            evento = ScriptableObject.CreateInstance<EventoAudio>();
            evento.distancia = 0f; // som 2D de interface
            evento.volume = 0.9f;
            evento.prioridade = 200;
            AssetDatabase.CreateAsset(evento, caminho);
            EditorUtility.SetDirty(evento);
        }

        private static void GarantirPasta(string caminho)
        {
            if (AssetDatabase.IsValidFolder(caminho)) return;
            int barra = caminho.LastIndexOf('/');
            string pai = caminho.Substring(0, barra);
            string filho = caminho.Substring(barra + 1);
            GarantirPasta(pai);
            AssetDatabase.CreateFolder(pai, filho);
        }
    }
}
