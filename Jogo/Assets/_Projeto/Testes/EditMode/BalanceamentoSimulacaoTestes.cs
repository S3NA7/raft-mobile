using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Jogo.Combate;
using Jogo.Core;
using Jogo.Inimigos.Piratas;
using Jogo.Itens;
using Jogo.Progressao;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace Jogo.Testes
{
    /// <summary>
    /// M6-01: simulação determinística da campanha (sem cena), com a lógica de progressão REAL e os dados REAIS
    /// (Resources/ConfigProgressao, tabelas de saque, Balanceamento, armas). Dois perfis de jogador — ativo e médio —
    /// fazem o mesmo roteiro minuto a minuto (gancho, pesca, construir, receitas novas, tubarão, ilhas ao liberar,
    /// navios a cada 20 min, aviões a cada 16 min). Relatório em Jogo/Logs/simulacao-balanceamento.txt.
    /// Alvo do GDD (seção 5): nível 20 entre 12 e 18 horas de jogo.
    /// </summary>
    public class BalanceamentoSimulacaoTestes
    {
        private struct Perfil
        {
            public string nome;
            public int ganchoPorMinuto;
            public double chanceVencerNavio;
            public double chanceAcertarAviao;
            public double chanceEspantarTubarao;
        }

        private static readonly Perfil Ativo = new Perfil { nome = "ativo", ganchoPorMinuto = 6, chanceVencerNavio = 0.8, chanceAcertarAviao = 0.7, chanceEspantarTubarao = 0.6 };
        private static readonly Perfil Medio = new Perfil { nome = "médio", ganchoPorMinuto = 3, chanceVencerNavio = 0.6, chanceAcertarAviao = 0.45, chanceEspantarTubarao = 0.35 };

        private sealed class Resultado
        {
            public readonly double[] minutoDoNivel = new double[21];
            public double horasAte20;
            public int cartuchosNoFinal;
            public int cartuchosMaximo;
            public int cartuchosGanhos;
            public int avioesSemMunicao;
            public int avioesTentados;
        }

        // Ilhas: nível que revela, colecionáveis e XP dos puzzles (cenas atuais: 5/6/7/5 colecionáveis, 8 puzzles).
        private static readonly (int nivel, string id, int colecionaveis, int[] puzzles)[] Ilhas =
        {
            (3, "savana", 5, new[] { 150, 120 }),
            (8, "caverna", 6, new[] { 200, 150 }),
            (13, "pirata", 7, new[] { 150, 200 }),
            (18, "vulcao", 5, new[] { 200, 150 }),
        };

        private static Resultado Simular(Perfil p)
        {
            ConfigProgressao config = Resources.Load<ConfigProgressao>("ConfigProgressao");
            Assert.IsNotNull(config, "falta Resources/ConfigProgressao");
            var logica = new LogicaProgressao(config, new DadosProgressao());
            var rng = new Random(7);
            var r = new Resultado();
            var visita = new Dictionary<string, double>();
            var loot = new List<PilhaItem>();
            EntradaLoot[] tabelaT1 = TabelaDoTier(1);
            EntradaLoot[] tabelaT2 = TabelaDoTier(2);

            double proxTubarao = 110, proxNavio = -1, proxAviao = -1, caverna = -1;
            int receitas = 0, cartuchos = 0, semente = 1;
            bool temPistola = false;
            int nivelAnterior = 1;
            for (double t = 60; t <= 40 * 3600 && logica.Nivel < 20; t += 60)
            {
                logica.GanharXP(FontesXP.Gancho, config.XPPadrao(FontesXP.Gancho) * p.ganchoPorMinuto, t);
                if ((int)t % 180 == 0) logica.GanharXP(FontesXP.Pesca, config.XPPadrao(FontesXP.Pesca), t);
                if ((int)t % 120 == 0) logica.GanharXP(FontesXP.Construir, config.XPPadrao(FontesXP.Construir), t);
                if ((int)t % 900 == 0 && receitas < 26)
                    logica.GanharXP(FontesXP.Fabricar, config.XPPadrao(FontesXP.Fabricar), t, "receita_" + ++receitas);
                for (; t >= proxTubarao; proxTubarao += 110)
                    if (rng.NextDouble() < p.chanceEspantarTubarao) logica.GanharXP(FontesXP.TubaraoEspantar, config.XPPadrao(FontesXP.TubaraoEspantar), t);
                if ((int)t % 1800 == 0) logica.GanharXP(FontesXP.TubaraoMatar, config.XPPadrao(FontesXP.TubaraoMatar), t);

                foreach (var ilha in Ilhas)
                {
                    if (logica.Nivel >= ilha.nivel && !visita.ContainsKey(ilha.id)) visita[ilha.id] = t + 600;
                    if (!visita.TryGetValue(ilha.id, out double chegada)) continue;
                    double dt = t - chegada;
                    if (dt == 0)
                    {
                        logica.GanharXP(FontesXP.Ilha, config.XPPadrao(FontesXP.Ilha), t, "ilha:" + ilha.id);
                        if (ilha.id == "caverna") caverna = t;
                    }
                    for (int i = 0; i < ilha.puzzles.Length; i++)
                        if (dt == 1200 + i * 1200)
                        {
                            logica.GanharXP(FontesXP.Puzzle, ilha.puzzles[i], t, ilha.id + ":puzzle" + i);
                            // Savana: baú enterrado com pistola + 2 cartuchos (GDD 7.1).
                            if (ilha.id == "savana" && i == 0) { temPistola = true; cartuchos += 2; r.cartuchosGanhos += 2; }
                        }
                    for (int c = 0; c < ilha.colecionaveis; c++)
                        if (dt == 300 + c * 600) logica.GanharXP(FontesXP.Colecionavel, config.XPPadrao(FontesXP.Colecionavel), t, ilha.id + ":col" + c);
                }
                // Caverna: blueprint do cartucho no puzzle; depois, 2 cartuchos por hora (salitre + plástico).
                if (caverna >= 0 && t >= caverna + 2400 && (int)(t - caverna) % 3600 == 0) { cartuchos += 2; r.cartuchosGanhos += 2; }

                if (logica.Nivel >= 6 && proxNavio < 0) proxNavio = t + 1200;
                if (proxNavio >= 0 && t >= proxNavio)
                {
                    int tier = logica.Nivel >= 16 ? 3 : logica.Nivel >= 11 ? 2 : 1;
                    if (rng.NextDouble() < p.chanceVencerNavio)
                    {
                        logica.GanharXP(tier == 1 ? FontesXP.NavioTier1 : tier == 2 ? FontesXP.NavioTier2 : FontesXP.NavioTier3,
                            config.XPPadrao(tier == 1 ? FontesXP.NavioTier1 : tier == 2 ? FontesXP.NavioTier2 : FontesXP.NavioTier3), t);
                        logica.GanharXP(FontesXP.NavioSaquear, config.XPPadrao(FontesXP.NavioSaquear), t);
                        int containers = tier == 1 ? 3 : 4;
                        for (int c = 0; c < containers; c++)
                        {
                            RolarLoot.Rolar(tier == 1 ? tabelaT1 : tabelaT2, logica.Nivel, semente++, loot);
                            foreach (PilhaItem pilha in loot)
                                if (pilha.id == "cartucho") { cartuchos += pilha.quantidade; r.cartuchosGanhos += pilha.quantidade; }
                        }
                    }
                    proxNavio = t + 1200;
                }

                if (logica.Nivel >= 5 && proxAviao < 0) proxAviao = t + 960;
                if (proxAviao >= 0 && t >= proxAviao)
                {
                    int tier = logica.Nivel >= 15 ? 3 : logica.Nivel >= 10 ? 2 : 1;
                    if (temPistola)
                    {
                        r.avioesTentados++;
                        if (cartuchos <= 0) r.avioesSemMunicao++;
                        else
                        {
                            cartuchos--;
                            if (rng.NextDouble() < p.chanceAcertarAviao)
                            {
                                logica.GanharXP(tier == 1 ? FontesXP.AviaoTier1 : tier == 2 ? FontesXP.AviaoTier2 : FontesXP.AviaoTier3,
                                    config.XPPadrao(tier == 1 ? FontesXP.AviaoTier1 : tier == 2 ? FontesXP.AviaoTier2 : FontesXP.AviaoTier3), t);
                                if (tier >= 2) { cartuchos++; r.cartuchosGanhos++; } // drop T2/T3 traz 1 cartucho (GDD 12)
                            }
                        }
                    }
                    proxAviao = t + 960;
                }
                r.cartuchosMaximo = Math.Max(r.cartuchosMaximo, cartuchos);
                for (int n = nivelAnterior + 1; n <= logica.Nivel; n++) r.minutoDoNivel[n] = t / 60d;
                nivelAnterior = logica.Nivel;
            }
            r.horasAte20 = r.minutoDoNivel[20] / 60d;
            r.cartuchosNoFinal = cartuchos;
            return r;
        }

        private static EntradaLoot[] TabelaDoTier(int tier)
        {
            var def = ScriptableObject.CreateInstance<NavioPirataDefinicao>();
            try
            {
                if (tier == 1) def.AplicarPadraoTier1(); else def.AplicarPadraoTier2();
                return def.tabelaLoot;
            }
            finally { UnityEngine.Object.DestroyImmediate(def); }
        }

        private static double Mediana(List<double> valores)
        {
            valores.Sort();
            return valores[valores.Count / 2];
        }

        private static List<double> DuracoesDosNiveis(Resultado r)
        {
            var d = new List<double>();
            for (int n = 2; n <= 20; n++) d.Add(r.minutoDoNivel[n] - r.minutoDoNivel[n - 1]);
            return d;
        }

        private static void Relatar(Resultado ativo, Resultado medio)
        {
            var s = new StringBuilder();
            s.AppendLine("Simulação de balanceamento (M6-01) — " + DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
            foreach ((string nome, Resultado r) in new[] { ("ativo", ativo), ("médio", medio) })
            {
                List<double> d = DuracoesDosNiveis(r);
                double maior = 0; foreach (double x in d) maior = Math.Max(maior, x);
                s.AppendLine($"{nome}: nível 20 em {r.horasAte20:0.0} h · nível 3 (Savana) {r.minutoDoNivel[3]:0} min · 6 (piratas) {r.minutoDoNivel[6]:0} · 8 (Caverna) {r.minutoDoNivel[8]:0} · 13 (Pirata) {r.minutoDoNivel[13]:0} · 18 (Vulcão) {r.minutoDoNivel[18]:0} · nível mais lento {maior:0} min (mediana {Mediana(new List<double>(d)):0})");
                s.AppendLine($"   cartuchos: ganhou {r.cartuchosGanhos}, máximo na mochila {r.cartuchosMaximo}, no nível 20 {r.cartuchosNoFinal}; aviões {r.avioesTentados} (sem munição em {r.avioesSemMunicao})");
            }
            string pasta = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
            Directory.CreateDirectory(pasta);
            File.WriteAllText(Path.Combine(pasta, "simulacao-balanceamento.txt"), s.ToString());
            Debug.Log(s.ToString());
        }

        [Test]
        public void Progressao_JogadorMedioChegaAo20Entre12e18Horas_SemParedeDeGrind()
        {
            Resultado ativo = Simular(Ativo);
            Resultado medio = Simular(Medio);
            Relatar(ativo, medio);

            Assert.That(medio.horasAte20, Is.InRange(11.5, 18.0), "jogador médio fora do alvo do GDD (12–18 h)");
            Assert.That(ativo.horasAte20, Is.InRange(8.0, 18.0), "jogador ativo rápido demais");
            Assert.LessOrEqual(medio.minutoDoNivel[3], 45.0, "a primeira ilha (Savana) demora demais a aparecer");
            foreach (Resultado r in new[] { ativo, medio })
            {
                List<double> d = DuracoesDosNiveis(r);
                double maior = 0; foreach (double x in d) maior = Math.Max(maior, x);
                Assert.LessOrEqual(maior, 2.5 * Mediana(new List<double>(d)), "parede de grind: um nível custa mais de 2,5× a mediana");
            }
        }

        [Test]
        public void Municao_DoSinalizador_EscassaMasDaParaOFinal()
        {
            foreach (Resultado r in new[] { Simular(Ativo), Simular(Medio) })
            {
                Assert.GreaterOrEqual(r.cartuchosNoFinal, 3, "sem 3 cartuchos para o final (GDD 14)");
                Assert.LessOrEqual(r.cartuchosMaximo, 25, "munição sobrando demais (o GDD 4.5 quer escassa)");
            }
        }

        [Test]
        public void TempoParaMatar_TubaraoNavioEJangada_DentroDasFaixas()
        {
            Balanceamento b = Balanceamento.Atual;
            ConfiguracaoCombate combate = ConfiguracaoCombate.Atual;
            Assert.IsNotNull(combate, "falta Resources/Combate/Configuracao");
            ArmaDefinicao canhao = null;
            foreach (ArmaDefinicao arma in combate.armas)
            {
                if (arma == null) continue;
                if (arma.tipo == TipoArma.Canhao) { canhao = arma; continue; }
                int golpes = Mathf.CeilToInt(b.vidaTubarao / Mathf.Max(1f, arma.dano));
                Assert.That(golpes, Is.InRange(2, 6), $"{arma.itemId}: {golpes} acertos para matar o tubarão");
            }
            Assert.IsNotNull(canhao, "falta a arma canhão");
            for (int tier = 1; tier <= 2; tier++)
            {
                var def = ScriptableObject.CreateInstance<NavioPirataDefinicao>();
                if (tier == 1) def.AplicarPadraoTier1(); else def.AplicarPadraoTier2();
                int tirosPorCanhao = Mathf.CeilToInt(def.vidaCanhao / canhao.dano);
                Assert.That(tirosPorCanhao, Is.InRange(1, 3), $"tier {tier}: {tirosPorCanhao} tiros para calar um canhão pirata");
                int balasPorFundacao = Mathf.CeilToInt(b.vidaMaximaFundacao / def.danoBalaJangada);
                Assert.GreaterOrEqual(balasPorFundacao * def.intervaloTiro, 10f, $"tier {tier}: a jangada perde uma fundação rápido demais para reagir");
                int balasParaDerrubar = Mathf.CeilToInt(b.vidaMaximaJogador / def.danoBalaJogador);
                Assert.GreaterOrEqual(balasParaDerrubar, 4, $"tier {tier}: o jogador cai com poucas balas");
                UnityEngine.Object.DestroyImmediate(def);
            }
        }
    }
}
