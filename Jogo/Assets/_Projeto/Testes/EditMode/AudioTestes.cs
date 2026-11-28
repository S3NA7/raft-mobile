using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Jogo.Audio;
using Jogo.Ferramentas;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>M2-04: todo som que o código pede existe, aponta para clipes válidos e importa leve.</summary>
    public class AudioTestes
    {
        private static readonly string[] Criticos =
        {
            "aviao_motor_longe", "canhao_tiro", "canhao_pavio", "tubarao_morde", "golpe_acerto", "flecha_acerto",
            "puzzle_resolvido", "sem_ar", "navio_sino", "madeira_quebra",
        };

        [Test]
        public void SonsCriticos_TemClipesValidos()
        {
            foreach (string id in Criticos) ConferirEvento(id);
        }

        [Test]
        public void TodoIdUsadoNoCodigoENasCenas_TemSom()
        {
            var ids = new HashSet<string>();
            var tocar = new Regex("SistemaAudio\\.Tocar\\(\"([a-z_]+)\"");
            var campo = new Regex("eventoAudio\\w*\\s*=\\s*\"([a-z_]+)\"");
            foreach (string arquivo in Directory.GetFiles("Assets/_Projeto/Scripts", "*.cs", SearchOption.AllDirectories))
            {
                string texto = File.ReadAllText(arquivo);
                foreach (Match m in tocar.Matches(texto)) ids.Add(m.Groups[1].Value);
                foreach (Match m in campo.Matches(texto)) ids.Add(m.Groups[1].Value);
            }
            var serializado = new Regex("eventoAudio\\w*: ([a-z_]+)");
            foreach (string pasta in new[] { "Assets/_Projeto/Cenas", "Assets/_Projeto/Resources" })
                foreach (string arquivo in Directory.GetFiles(pasta, "*.*", SearchOption.AllDirectories))
                {
                    if (!arquivo.EndsWith(".unity") && !arquivo.EndsWith(".prefab")) continue;
                    foreach (Match m in serializado.Matches(File.ReadAllText(arquivo))) ids.Add(m.Groups[1].Value);
                }
            Assert.Greater(ids.Count, 20, "a busca de ids achou pouco: regex quebrada?");
            foreach (string id in ids) ConferirEvento(id);
        }

        [Test]
        public void ArmasApontamParaEventosComSom()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:ArmaDefinicao"))
            {
                var arma = AssetDatabase.LoadAssetAtPath<Jogo.Combate.ArmaDefinicao>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (EventoAudio e in new[] { arma.audioDisparo, arma.audioAcerto })
                    Assert.IsTrue(e != null && e.TemSom, $"{arma.name}: evento de áudio sem som");
            }
        }

        [Test]
        public void TodosOsSons_ImportamComoVorbisMonoDecompressOnLoad_ESomamMenosDe3MB()
        {
            long total = 0;
            foreach (string arquivo in Directory.GetFiles(MontarAudio.PastaSons, "*.ogg"))
            {
                string caminho = arquivo.Replace('\\', '/');
                var imp = (AudioImporter)AssetImporter.GetAtPath(caminho);
                Assert.IsNotNull(imp, caminho);
                Assert.IsTrue(imp.forceToMono, caminho + ": mono");
                Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, imp.defaultSampleSettings.loadType, caminho);
                Assert.AreEqual(AudioCompressionFormat.Vorbis, imp.defaultSampleSettings.compressionFormat, caminho);
                total += new FileInfo(arquivo).Length;
            }
            Assert.Less(total, 3L * 1024 * 1024, "os sons passam de 3 MB");
        }

        private static void ConferirEvento(string id)
        {
            var e = Resources.Load<EventoAudio>("Audio/" + id);
            Assert.IsNotNull(e, $"falta Resources/Audio/{id}.asset");
            Assert.IsTrue(e.TemSom, $"{id}: sem clipes");
            foreach (AudioClip c in e.clipes)
            {
                Assert.IsNotNull(c, $"{id}: clipe vazio na lista");
                Assert.Greater(c.length, 0.05f, $"{id}: clipe curto demais ({c.name})");
                Assert.Less(c.length, 6f, $"{id}: clipe longo demais ({c.name})");
            }
        }
    }
}
