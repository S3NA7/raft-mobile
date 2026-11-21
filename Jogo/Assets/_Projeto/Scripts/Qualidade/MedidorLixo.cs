using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Mede o lixo de memória (GC) criado por quadro com o jogo rodando (meta do plano: 0 KB no jogo
    /// normal) e descobre de onde ele vem: para cada tipo de script do jogo, mede com ele ligado e logo
    /// em seguida desligado, e compara (mediana por quadro, para picos isolados não enganarem).
    /// Relatório em Jogo\Logs\lixo-por-quadro.txt.
    /// Roda pelo Editor/ExecutorNoPlay.cs (menu Jogo > Medir lixo de memória ou ferramentas\medir-lixo.ps1).
    /// </summary>
    public class MedidorLixo : TarefaDePlay
    {
        private const float Aquecimento = 8f;
        private const int QuadrosBase = 300;
        private const int QuadrosPorTipo = 90;
        private const int QuadrosDescanso = 20;
        private const string Marca = "[MedidorLixo]";

        private ProfilerRecorder gravador;
        private readonly List<long> valores = new List<long>(QuadrosBase);

        // Resultado da última medição (campos em vez de callbacks, para o medidor não criar lixo).
        private float mediaBytes;
        private float medianaBytes;
        private float picoBytes;
        private float fracaoComLixo;

        private void OnDestroy()
        {
            if (gravador.Valid) gravador.Dispose();
        }

        private IEnumerator Start()
        {
            gravador = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            yield return new WaitForSeconds(Aquecimento);
            if (!gravador.Valid)
            {
                Terminar(false, "o contador 'GC Allocated In Frame' não está disponível");
                yield break;
            }

            yield return Medir(QuadrosBase);
            float baseMediana = medianaBytes;
            var relatorio = new StringBuilder();
            relatorio.AppendLine($"Lixo de memória por quadro (cena de estresse, editor, {DateTime.Now:dd/MM/yyyy HH:mm})");
            relatorio.AppendLine($"Tudo ligado: mediana {medianaBytes:0} B/quadro · média {mediaBytes:0} B · pico {picoBytes:0} B · " +
                                 $"quadros com lixo {fracaoComLixo:P0}");
            relatorio.AppendLine("Quanto o lixo cai sem cada tipo de script (mediana com ele - sem ele; maior primeiro):");

            var economias = new List<KeyValuePair<string, float>>();
            var economiasMedia = new List<KeyValuePair<string, float>>();
            foreach (KeyValuePair<Type, List<MonoBehaviour>> grupo in ScriptsDoJogo())
            {
                // Com ele ligado, logo antes (o jogo muda com o tempo: comparar lado a lado).
                yield return Medir(QuadrosPorTipo);
                float comEle = medianaBytes;
                float comEleMedia = mediaBytes;

                var estavamLigados = new List<MonoBehaviour>();
                foreach (MonoBehaviour script in grupo.Value)
                {
                    if (script != null && script.enabled)
                    {
                        script.enabled = false;
                        estavamLigados.Add(script);
                    }
                }
                if (estavamLigados.Count == 0) continue;

                for (int i = 0; i < QuadrosDescanso; i++) yield return null;
                yield return Medir(QuadrosPorTipo);
                economias.Add(new KeyValuePair<string, float>(grupo.Key.Name, comEle - medianaBytes));
                economiasMedia.Add(new KeyValuePair<string, float>(grupo.Key.Name, comEleMedia - mediaBytes));

                foreach (MonoBehaviour script in estavamLigados) if (script != null) script.enabled = true;
                for (int i = 0; i < QuadrosDescanso; i++) yield return null;
            }

            economias.Sort((a, b) => b.Value.CompareTo(a.Value));
            foreach (KeyValuePair<string, float> economia in economias)
            {
                if (economia.Value >= 16f) relatorio.AppendLine($"  {economia.Key}: {economia.Value:0} B/quadro");
            }
            relatorio.AppendLine("(Valores abaixo de 16 B foram omitidos: são ruído da medição.)");

            // A média pega o lixo que aparece de vez em quando (picos), que a mediana ignora.
            economiasMedia.Sort((a, b) => b.Value.CompareTo(a.Value));
            relatorio.AppendLine("Picos de vez em quando (média com ele - sem ele; maior primeiro, acima de 500 B):");
            foreach (KeyValuePair<string, float> economia in economiasMedia)
            {
                if (economia.Value >= 500f) relatorio.AppendLine($"  {economia.Key}: {economia.Value:0} B/quadro em média");
            }

            Directory.CreateDirectory(PastaLogs);
            string caminho = Path.Combine(PastaLogs, "lixo-por-quadro.txt");
            File.WriteAllText(caminho, relatorio.ToString());
            foreach (string linha in relatorio.ToString().Split('\n'))
            {
                if (linha.Trim().Length > 0) Debug.Log($"{Marca} {linha.TrimEnd()}");
            }
            Terminar(true, $"mediana {baseMediana:0} B/quadro com tudo ligado; relatório em {caminho}");
        }

        /// <summary>Mede alguns quadros seguidos e guarda mediana, média, pico e fração de quadros com lixo.</summary>
        private IEnumerator Medir(int quadros)
        {
            valores.Clear();
            long soma = 0;
            long pico = 0;
            int comLixo = 0;
            for (int i = 0; i < quadros; i++)
            {
                yield return null;
                long valor = gravador.LastValue;
                valores.Add(valor);
                soma += valor;
                if (valor > pico) pico = valor;
                if (valor > 0) comLixo++;
            }
            valores.Sort();
            medianaBytes = valores[valores.Count / 2];
            mediaBytes = soma / (float)quadros;
            picoBytes = pico;
            fracaoComLixo = comLixo / (float)quadros;
        }

        /// <summary>Scripts do jogo na cena (namespace Jogo.*), agrupados por tipo, sem as tarefas automáticas.</summary>
        private static SortedDictionary<Type, List<MonoBehaviour>> ScriptsDoJogo()
        {
            var grupos = new SortedDictionary<Type, List<MonoBehaviour>>(Comparer<Type>.Create((a, b) => string.CompareOrdinal(a.Name, b.Name)));
            foreach (MonoBehaviour script in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                Type tipo = script.GetType();
                if (tipo.Namespace == null || !tipo.Namespace.StartsWith("Jogo")) continue;
                if (script is TarefaDePlay) continue;
                if (!grupos.TryGetValue(tipo, out List<MonoBehaviour> lista))
                {
                    lista = new List<MonoBehaviour>();
                    grupos[tipo] = lista;
                }
                lista.Add(script);
            }
            return grupos;
        }
    }
}
