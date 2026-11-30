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
    /// normal): mediana, média, pico e os quadros com pico. Quem descobre DE ONDE vem cada pico é o
    /// Editor/AnalisadorProfiler.cs, que lê o Profiler do Unity gravado durante esta medição.
    /// Relatório em Jogo\Logs\lixo-por-quadro.txt.
    /// Roda pelo Editor/ExecutorNoPlay.cs (menu Jogo > Medir lixo de memória ou ferramentas\medir-lixo.ps1).
    /// </summary>
    public class MedidorLixo : TarefaDePlay
    {
        private const float Aquecimento = 8f;
        private const float EsperaAntesDaMedida = 30f;
        private const int Quadros = 280; // cabe no histórico do Profiler (300 quadros)
        private const long LimitePico = 8 * 1024;
        // -Telas: mede rodadas inteiras, depois que tudo já foi aberto algumas vezes (a primeira abertura cria as
        // malhas dos textos uma vez só). O limite de quadros cabe no histórico do Profiler (2000).
        private const int RodadasDeAquecimento = 4, RodadasMedidas = 2, MaximoQuadrosTelas = 1900;
        private const string Marca = "[MedidorLixo]";

        /// <summary>O trecho que vale vai começar (o editor limpa os quadros antigos do Profiler). Só no -Telas.</summary>
        public static event Action VaiMedir;

        public static string CaminhoRelatorio => Path.Combine(PastaLogs, "lixo-por-quadro.txt");

        private ProfilerRecorder gravador;
        private readonly List<long> valores = new List<long>(MaximoQuadrosTelas);
        // Os picos são guardados como números: montar os textos durante a medida criava lixo, que entrava na conta do
        // jogo (2 a 4 B por quadro em 30/11/2026, mais quanto mais picos o editor tinha). O relatório só é escrito no fim.
        private readonly Pico[] picos = new Pico[MaximoQuadrosTelas];
        private int quantosPicos;

        private struct Pico
        {
            public float tempo;
            public long bytes;
            public bool itemNovo;
        }

        private void OnDestroy()
        {
            if (gravador.Valid) gravador.Dispose();
        }

        private IEnumerator Start()
        {
            gravador = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            // M2-01: medir-lixo.ps1 -Combate mede com o jogador atacando sem parar (lança e arco no tubarão).
            DisparosContinuos combate = null;
            UsoContinuo telas = null;
            if (Environment.GetEnvironmentVariable("JOGO_LIXO_COMBATE") == "1")
            {
                yield return new WaitForSeconds(2f);
                combate = gameObject.AddComponent<DisparosContinuos>();
                string falta = combate.Iniciar();
                if (falta != null)
                {
                    Terminar(false, falta);
                    yield break;
                }
            }
            // FIX-04 e V1-02: -Telas usa a Mochila, o Fabricar e o baú sem parar; -Construindo, o modo construção.
            else if (Environment.GetEnvironmentVariable("JOGO_LIXO_TELAS") == "1" ||
                     Environment.GetEnvironmentVariable("JOGO_LIXO_CONSTRUINDO") == "1")
            {
                yield return new WaitForSeconds(2f);
                telas = Environment.GetEnvironmentVariable("JOGO_LIXO_TELAS") == "1"
                    ? gameObject.AddComponent<UsoContinuoTelas>() : (UsoContinuo)gameObject.AddComponent<UsoContinuoConstrucao>();
                string falta = telas.Iniciar();
                if (falta != null)
                {
                    Terminar(false, falta);
                    yield break;
                }
            }
            yield return new WaitForSeconds(Aquecimento);
            if (!gravador.Valid)
            {
                Terminar(false, "o contador 'GC Allocated In Frame' não está disponível");
                yield break;
            }

            // Trecho de controle, cedo: o editor (consulta de celulares pelo adb etc.) ainda pode estar ativo.
            int picosCedo = 0;
            for (int i = 0; i < Quadros; i++)
            {
                yield return null;
                if (gravador.LastValue > LimitePico) picosCedo++;
            }
            // O trecho que vale é bem depois: o editor já sossegou e só sobra o jogo.
            yield return new WaitForSeconds(EsperaAntesDaMedida);

            int rodadaFinal = 0;
            float tempoMedido = 0f;
            if (telas != null)
            {
                int inicial = Mathf.Max(telas.Rodadas + 1, RodadasDeAquecimento);
                while (telas.Rodadas < inicial) yield return null; // começa junto com uma rodada
                rodadaFinal = inicial + RodadasMedidas;
                VaiMedir?.Invoke();
                yield return null;
            }

            long soma = 0;
            long pico = 0;
            int comLixo = 0;
            int montadosAntes = Mundo.ItemFlutuante.MontadosDoZero;
            while (telas == null ? valores.Count < Quadros : telas.Rodadas < rodadaFinal && valores.Count < MaximoQuadrosTelas)
            {
                yield return null;
                tempoMedido += Time.unscaledDeltaTime;
                long valor = gravador.LastValue; // lixo do quadro que acabou de terminar
                int montados = Mundo.ItemFlutuante.MontadosDoZero;
                if (valor > LimitePico)
                {
                    picos[quantosPicos++] = new Pico { tempo = Time.time, bytes = valor, itemNovo = montados != montadosAntes };
                }
                montadosAntes = montados;
                valores.Add(valor);
                soma += valor;
                if (valor > pico) pico = valor;
                if (valor > 0) comLixo++;
            }
            valores.Sort();
            float mediana = valores[valores.Count / 2];
            float media = soma / (float)valores.Count;

            var relatorio = new StringBuilder();
            string cenario = combate != null ? $"cena de estresse COM COMBATE CONTÍNUO: {combate.Ataques} ataques, {combate.Acertos} acertos" : "cena de estresse";
            if (telas != null)
            {
                cenario = $"cena de estresse, {telas.Resumo}; medidos " +
                          $"{valores.Count} quadros em {tempoMedido:0.0} s, rodadas {rodadaFinal - RodadasMedidas + 1} a {telas.Rodadas}";
                // Sem isto, um botão que não faz nada passaria como "0 de lixo".
                if (telas.Rodadas < rodadaFinal - 1 || !telas.UsouDeVerdade)
                {
                    Terminar(false, "o jogo não foi usado de verdade: " + cenario);
                    yield break;
                }
            }
            relatorio.AppendLine($"Lixo de memória por quadro ({cenario}, editor, {DateTime.Now:dd/MM/yyyy HH:mm})");
            relatorio.AppendLine($"Mediana {mediana:0} B/quadro · média {media:0} B · pico {pico:0} B · quadros com lixo {comLixo / (float)valores.Count:P0}");
            relatorio.AppendLine($"Picos acima de {LimitePico / 1024} KB: {quantosPicos} em {valores.Count} quadros " +
                                 $"(no trecho de controle, logo após abrir: {picosCedo}).");
            for (int i = 0; i < quantosPicos && i < 12; i++)
                relatorio.AppendLine($"  t={picos[i].tempo:0.00}s · {picos[i].bytes / 1024f:0.0} KB{(picos[i].itemNovo ? " · montou item do zero" : "")}");

            Directory.CreateDirectory(PastaLogs);
            File.WriteAllText(CaminhoRelatorio, relatorio.ToString());
            foreach (string linha in relatorio.ToString().Split('\n'))
            {
                if (linha.Trim().Length > 0) Debug.Log($"{Marca} {linha.TrimEnd()}");
            }
            Terminar(true, $"mediana {mediana:0} B/quadro, média {media:0} B, {quantosPicos} picos");
        }
    }
}
