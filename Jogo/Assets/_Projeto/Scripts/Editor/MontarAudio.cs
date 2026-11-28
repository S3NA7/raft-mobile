using System;
using System.Collections.Generic;
using System.IO;
using Jogo.Audio;
using UnityEditor;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// M2-04: liga os sons de Audio/Sons/&lt;id&gt;_&lt;n&gt;.ogg (gerados por ferramentas/audio/preparar_sons.py) aos
    /// EventoAudio de Resources/Audio/&lt;id&gt;.asset, com volume, alcance e prioridade de cada um. Importa como
    /// Vorbis mono, "Decompress On Load" (efeitos curtos: sem custo de decodificar durante o jogo).
    /// </summary>
    public static class MontarAudio
    {
        public const string PastaSons = "Assets/_Projeto/Audio/Sons/";
        public const string PastaEventos = "Assets/_Projeto/Resources/Audio/";
        private const string Marca = "[MontarAudio]";

        /// <summary>id, volume, alcance em metros (0 = 2D, interface), prioridade (maior = mais importante).</summary>
        public static readonly (string id, float volume, float distancia, int prioridade)[] Eventos =
        {
            ("golpe_acerto", 0.8f, 20f, 160), ("golpe_erro", 0.45f, 12f, 100),
            ("flecha_tiro", 0.6f, 20f, 140), ("flecha_acerto", 0.75f, 30f, 150),
            ("canhao_tiro", 1f, 250f, 220), ("canhao_impacto", 1f, 150f, 210), ("canhao_pavio", 0.6f, 60f, 200),
            ("madeira_quebra", 0.9f, 60f, 190), ("bau_abre", 0.7f, 20f, 150),
            ("navio_afunda", 1f, 200f, 200), ("navio_rendido", 0.8f, 150f, 180), ("navio_sino", 1f, 300f, 230),
            ("nivel_subiu", 0.7f, 0f, 240), ("desbloqueio", 0.6f, 0f, 235), ("puzzle_resolvido", 0.8f, 0f, 245), ("puzzle_erro", 0.7f, 0f, 235),
            ("colecionavel", 0.7f, 0f, 240),
            ("pirata_tiro", 0.8f, 150f, 190), ("pirata_morre", 0.7f, 60f, 150),
            ("aviao_motor_longe", 0.9f, 600f, 230), ("aviao_drop", 0.6f, 200f, 160), ("drop_agua", 0.9f, 200f, 180),
            ("sinalizador_tiro", 0.8f, 60f, 200), ("sinalizador_estouro", 1f, 500f, 220),
            ("coleta", 0.5f, 15f, 90), ("placa", 0.7f, 25f, 140), ("alavanca", 0.7f, 25f, 140),
            ("braseiro_acende", 0.8f, 30f, 150), ("porta_abre", 0.9f, 50f, 170),
            ("tubarao_morde", 1f, 40f, 230), ("sem_ar", 0.8f, 0f, 240),
        };

        [MenuItem("Jogo/Áudio/Ligar sons aos eventos (M2-04)", priority = 70)]
        public static void Montar()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Saia do Play antes de montar o áudio.");
            Directory.CreateDirectory(PastaEventos);
            AssetDatabase.Refresh();
            int clipes = 0;
            foreach (var e in Eventos)
            {
                var lista = new List<AudioClip>();
                for (int n = 1; ; n++)
                {
                    string caminho = PastaSons + e.id + "_" + n + ".ogg";
                    if (!File.Exists(caminho)) break;
                    ConfigurarImportacao(caminho);
                    var clipe = AssetDatabase.LoadAssetAtPath<AudioClip>(caminho);
                    if (clipe == null) throw new InvalidOperationException("Som não importou: " + caminho);
                    lista.Add(clipe);
                }
                if (lista.Count == 0) throw new FileNotFoundException("Rode ferramentas/audio/preparar_sons.py: falta " + e.id);

                string caminhoEvento = PastaEventos + e.id + ".asset";
                var evento = AssetDatabase.LoadAssetAtPath<EventoAudio>(caminhoEvento);
                if (evento == null)
                {
                    evento = ScriptableObject.CreateInstance<EventoAudio>();
                    AssetDatabase.CreateAsset(evento, caminhoEvento);
                }
                evento.clipes = lista.ToArray();
                evento.volume = e.volume;
                evento.distancia = e.distancia;
                evento.prioridade = e.prioridade;
                evento.variacaoTom = e.distancia > 0f ? 0.08f : 0.03f;
                EditorUtility.SetDirty(evento);
                clipes += lista.Count;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} {Eventos.Length} eventos ligados a {clipes} sons (Vorbis mono, Decompress On Load).");
        }

        private static void ConfigurarImportacao(string caminho)
        {
            var imp = AssetImporter.GetAtPath(caminho) as AudioImporter;
            if (imp == null)
            {
                AssetDatabase.ImportAsset(caminho, ImportAssetOptions.ForceSynchronousImport);
                imp = AssetImporter.GetAtPath(caminho) as AudioImporter;
                if (imp == null) throw new InvalidOperationException("Sem importador de áudio: " + caminho);
            }
            AudioImporterSampleSettings s = imp.defaultSampleSettings;
            bool mudou = !imp.forceToMono || imp.loadInBackground || s.loadType != AudioClipLoadType.DecompressOnLoad
                || s.compressionFormat != AudioCompressionFormat.Vorbis || Mathf.Abs(s.quality - 0.5f) > 0.001f
                || s.sampleRateSetting != AudioSampleRateSetting.PreserveSampleRate;
            if (!mudou) return;
            imp.forceToMono = true;
            imp.loadInBackground = false;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.5f;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            imp.defaultSampleSettings = s;
            imp.SaveAndReimport();
        }
    }
}
