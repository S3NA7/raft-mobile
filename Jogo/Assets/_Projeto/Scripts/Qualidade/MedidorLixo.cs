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
        private const string Marca = "[MedidorLixo]";

        public static string CaminhoRelatorio => Path.Combine(PastaLogs, "lixo-por-quadro.txt");

        private ProfilerRecorder gravador;
        private readonly List<long> valores = new List<long>(Quadros);
        private readonly List<string> picos = new List<string>();

        private void OnDestroy()
        {
            if (gravador.Valid) gravador.Dispose();
        }

        private IEnumerator Start()
        {
            gravador = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            // M2-01: medir-lixo.ps1 -Combate mede com o jogador atacando sem parar (lança e arco no tubarão).
            DisparosContinuos combate = null;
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

            long soma = 0;
            long pico = 0;
            int comLixo = 0;
            int montadosAntes = Mundo.ItemFlutuante.MontadosDoZero;
            for (int i = 0; i < Quadros; i++)
            {
                yield return null;
                long valor = gravador.LastValue; // lixo do quadro que acabou de terminar
                int montados = Mundo.ItemFlutuante.MontadosDoZero;
                if (valor > LimitePico)
                {
                    string itemNovo = montados != montadosAntes ? " · montou item do zero" : "";
                    picos.Add($"t={Time.time:0.00}s · {valor / 1024f:0.0} KB{itemNovo}");
                }
                montadosAntes = montados;
                valores.Add(valor);
                soma += valor;
                if (valor > pico) pico = valor;
                if (valor > 0) comLixo++;
            }
            valores.Sort();
            float mediana = valores[valores.Count / 2];
            float media = soma / (float)Quadros;

            var relatorio = new StringBuilder();
            string cenario = combate != null ? $"cena de estresse COM COMBATE CONTÍNUO: {combate.Ataques} ataques, {combate.Acertos} acertos" : "cena de estresse";
            relatorio.AppendLine($"Lixo de memória por quadro ({cenario}, editor, {DateTime.Now:dd/MM/yyyy HH:mm})");
            relatorio.AppendLine($"Mediana {mediana:0} B/quadro · média {media:0} B · pico {pico:0} B · quadros com lixo {comLixo / (float)Quadros:P0}");
            relatorio.AppendLine($"Picos acima de {LimitePico / 1024} KB: {picos.Count} em {Quadros} quadros " +
                                 $"(no trecho de controle, logo após abrir: {picosCedo}).");
            for (int i = 0; i < picos.Count && i < 12; i++) relatorio.AppendLine("  " + picos[i]);

            Directory.CreateDirectory(PastaLogs);
            File.WriteAllText(CaminhoRelatorio, relatorio.ToString());
            foreach (string linha in relatorio.ToString().Split('\n'))
            {
                if (linha.Trim().Length > 0) Debug.Log($"{Marca} {linha.TrimEnd()}");
            }
            Terminar(true, $"mediana {mediana:0} B/quadro, média {media:0} B, {picos.Count} picos");
        }
    }
}
