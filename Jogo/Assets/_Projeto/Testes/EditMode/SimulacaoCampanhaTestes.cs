using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using Jogo.Core;
using Jogo.Eventos;
using Jogo.Inimigos.Piratas;
using Jogo.Itens;
using Jogo.Mundo;
using Jogo.Progressao;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace Jogo.Testes
{
    /// <summary>
    /// V2-01: cenário determinístico, não é medição de jogador humano. Não escreve arquivos nem abre cenas.
    /// Estende a ideia do M6-01, cobrando ingredientes, blueprints e portões. Sem concessão de equipamento
    /// ao subir de nível, sem receitas fictícias, sem esperar a duração mínima do ato para avançar.
    /// Os números de XP vêm do asset atual; puzzles e saques vêm do conteúdo serializado atual.
    /// Hipóteses de comportamento (gancho/minuto, chance de vitória) são as do simulador anterior;
    /// calmo = metade da coleta e das chances do médio. Não são números de equilíbrio do jogo.
    /// A ausência da bússola adquirível deve FALHAR, nunca virar Assert.Ignore ou equipamento gratuito.
    /// </summary>
    public sealed class SimulacaoCampanhaTestes
    {
        private struct Perfil
        {
            public string nome;
            public double ganchos, navio, aviao, tubarao;
        }

        private sealed class PuzzleLido
        {
            public string id;
            public int xp;
            public readonly List<string> receitas = new List<string>();
            public readonly List<PilhaItem> itens = new List<PilhaItem>();
        }

        private sealed class IlhaLida
        {
            public BiomaDefinicao bioma;
            public readonly List<PuzzleLido> puzzles = new List<PuzzleLido>();
            public readonly List<PilhaItem> recursos = new List<PilhaItem>();
            public string itemFinal, receitaFinal, idColetaFinal;
            public int xpFinal;
        }

        private sealed class Resultado
        {
            public readonly double[] entradas = { 0, -1, -1, -1, -1 };
            public readonly double[] duracoes = { -1, -1, -1, -1, -1 };
            public double fim = -1, maiorBuraco, observadoAte;
            public int nivel, ato, xpTotal, receitas, eventos, novidades;
            public ResultadoPortaoCampanha bloqueio;
            public bool finalIncompativel;
        }

        [Test]
        public void CampanhaReal_TresPerfisESementesFixas_SemFabricarDuracao()
        {
            CronogramaCampanha c = CronogramaCampanha.CriarPadrao();
            try
            {
                var perfis = new[]
                {
                    new Perfil { nome = "rápido", ganchos = 6, navio = .8, aviao = .7, tubarao = .6 },
                    new Perfil { nome = "médio", ganchos = 3, navio = .6, aviao = .45, tubarao = .35 },
                    new Perfil { nome = "calmo", ganchos = 1.5, navio = .3, aviao = .225, tubarao = .175 },
                };
                int[] sementes = { 1, 7, 2026 };
                var resultados = new Resultado[perfis.Length, sementes.Length];
                TestContext.WriteLine("Perfil | semente | ato 1 h | ato 2 h | ato 3 h | ato 4 h | ato 5 h | resgate h | maior buraco min");
                TestContext.WriteLine("-- = não concluído. Duração mínima nunca é usada para adiar um portão.");
                for (int p = 0; p < perfis.Length; p++)
                    for (int s = 0; s < sementes.Length; s++)
                    {
                        Resultado r = Simular(c, perfis[p], sementes[s]);
                        resultados[p, s] = r;
                        TestContext.WriteLine($"{perfis[p].nome} | {sementes[s]} | {Horas(r.duracoes[0])} | {Horas(r.duracoes[1])} | " +
                            $"{Horas(r.duracoes[2])} | {Horas(r.duracoes[3])} | {Horas(r.duracoes[4])} | {Horas(r.fim)} | {r.maiorBuraco / 60:0.0}");
                        TestContext.WriteLine($"  observado até {r.observadoAte / 3600:0.0} h; ato {r.ato}, nível {r.nivel}, XP {r.xpTotal}; " +
                            $"{r.receitas} receitas, {r.eventos} eventos, {r.novidades} novidades reais. " +
                            $"Portão: nível {r.bloqueio.nivelNecessario}, falta {r.bloqueio.itemFaltante} ×{r.bloqueio.quantidadeFaltante}, " +
                            $"pendência {r.bloqueio.pendencia}, configuração inválida {r.bloqueio.configuracaoInvalida}, final incompatível {r.finalIncompativel}.");
                    }
                {
                    for (int p = 0; p < perfis.Length; p++)
                        for (int s = 0; s < sementes.Length; s++)
                        {
                            Resultado r = resultados[p, s];
                            string contexto = perfis[p].nome + ", semente " + sementes[s];
                            Assert.Greater(r.xpTotal, 0, contexto + ": cenário não realizou atividades.");
                            Assert.Greater(r.receitas, 0, contexto + ": cenário não fabricou nada.");
                            Assert.GreaterOrEqual(r.fim, 0, contexto + ": não houve resgate; ver pendências no relatório.");
                            Assert.LessOrEqual(r.maiorBuraco / 60d, c.intervaloNovidadeMaximo, contexto + ": falta conteúdo novo realizado.");
                            if (p != 1) continue;
                            Assert.That(r.fim / 3600d, Is.InRange(c.campanhaMinimaHoras, c.campanhaMaximaHoras), contexto);
                            for (int a = 0; a < c.atos.Length; a++)
                                Assert.That(r.duracoes[a] / 60d, Is.InRange(c.atos[a].duracaoMinimaMinutos, c.atos[a].duracaoMaximaMinutos),
                                    contexto + ": ato " + (a + 1));
                        }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(c); }
        }

        [Test]
        public void CronogramaTemConteudoParaCobrirAteOFimDeCadaFaixa()
        {
            var c = CronogramaCampanha.CriarPadrao();
            try
            {
                {
                    for (int a = 1; a <= LogicaCampanha.TotalAtos; a++)
                    {
                        double anterior = 0;
                        var identidades = new HashSet<string>();
                        int quantidade = 0;
                        for (int i = 0; i < c.novidades.Length; i++)
                        {
                            NovidadeCampanha n = c.novidades[i];
                            if (n.ato != a) continue;
                            string identidade = n.tipo + ":" + n.conteudoId + ":" + n.tier;
                            Assert.IsTrue(identidades.Add(identidade), "Repetição não é novidade: " + identidade);
                            if (n.minutoPrevisto > 0)
                                Assert.That(n.minutoPrevisto - anterior, Is.InRange(c.intervaloNovidadeMinimo, c.intervaloNovidadeMaximo), "ato " + a);
                            anterior = n.minutoPrevisto;
                            quantidade++;
                        }
                        Assert.Greater(quantidade, 0, "Ato sem novidades.");
                        Assert.LessOrEqual(c.atos[a - 1].duracaoMaximaMinutos - anterior, c.intervaloNovidadeMaximo,
                            "Ato " + a + ": falta novidade na cauda da faixa; não preencher com espera ou repetição.");
                    }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(c); }
        }

        private static string Horas(double segundos) => segundos < 0 ? "--" : (segundos / 3600d).ToString("0.00", CultureInfo.InvariantCulture);

        private static Resultado Simular(CronogramaCampanha c, Perfil perfil, int semente)
        {
            ConfigProgressao config = Resources.Load<ConfigProgressao>("ConfigProgressao");
            Balanceamento b = Resources.Load<Balanceamento>("Balanceamento");
            Assert.IsNotNull(config, "Falta o asset real ConfigProgressao.");
            Assert.IsNotNull(b, "Falta o asset real Balanceamento.");
            var xp = new LogicaProgressao(config, new DadosProgressao());
            var receitas = Resources.LoadAll<ReceitaDefinicao>("Receitas");
            Array.Sort(receitas, (a, outro) => a.ordem.CompareTo(outro.ordem));
            var itens = Resources.LoadAll<ItemDefinicao>("Itens");
            var ids = new string[itens.Length];
            for (int i = 0; i < itens.Length; i++) ids[i] = itens[i].id;
            var ilhas = new IlhaLida[4];
            for (int i = 0; i < ilhas.Length; i++) ilhas[i] = LerIlha(c.atos[i + 1].biomaId);
            var campanha = new LogicaCampanha(c.ParaRegras(), new DadosCampanha { ato = 1 }, null, 1, ids);
            Assert.IsTrue(campanha.RegistrarEntradaAtual(0));
            var posses = new List<PilhaItem>();
            var conhecidas = new HashSet<string>();
            var fabricadas = new HashSet<string>();
            var vistas = new HashSet<string>();
            var loot = new List<PilhaItem>();
            var r = new Resultado();
            var rng = new Random(semente);
            var orcamento = new OrcamentoTensao(b.intervaloEntreEncontros);
            var pedidos = new PedidoTensao[2 + c.marcos.Length];
            var navio1 = NavioPirataDefinicao.Tier1;
            MethodInfo metodoLoot = typeof(DiretorEncontros).GetMethod("MontarLoot", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(metodoLoot, "Adaptar a leitura da tabela real de drops se a API mudar.");
            var montarLootAviao = (Action<int, List<PilhaItem>>)Delegate.CreateDelegate(typeof(Action<int, List<PilhaItem>>), metodoLoot);
            // O prefab real, sem instanciar componente ou invocar ciclos de vida de MonoBehaviour.
            GameObject prefabAviao = Resources.Load<GameObject>("Modelos/Ceu/Aviao_T1");
            double duracaoVoo = LerDuracaoVoo(prefabAviao);
            string[] entulhoIds = (string[])typeof(GeradorEntulho).GetField("Ids", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            float[] pesos = (float[])typeof(GeradorEntulho).GetField("Pesos", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            string barril = LerMetodoBarril();
            double proximoNavio = -1, proximoAviao = -1, fimEvento = -1, ultimaNovidade = 0, ganchosRestantes = 0;
            double proximoTubarao = b.primeiroAtaque, chegada = -1, proximoConteudo = -1;
            int ilhaAtual = -1, recurso = 0, puzzle = 0, colecionavel = 0, tierEvento = 0;
            bool desembarcou = false;
            EventoTensao evento = EventoTensao.Nenhum;
            int nivelFinal = config.nivelMaximo;
            double finalIniciado = -1;
            // Sem contagem fictícia de XP: toda concessão passa pela regra real de teto/primeira vez.
            for (double t = 60; t <= c.limiteSimulacaoHoras * 3600; t += 60)
            {
                r.observadoAte = t;
                if (evento != EventoTensao.Nenhum && t >= fimEvento)
                {
                    Assert.IsTrue(orcamento.Encerrar(evento, fimEvento));
                    if (evento == EventoTensao.Navio && rng.NextDouble() < perfil.navio)
                    {
                        NavioPirataDefinicao def = NavioPirataDefinicao.DoTier(tierEvento);
                        Ganhar(xp, r, def.fonteXPRendicao, t);
                        Ganhar(xp, r, def.fonteXPSaque, t);
                        // Quantidade de containers vem do prefab; sem assumir 3/4 baús.
                        int containers = ContarContainers(tierEvento);
                        for (int k = 0; k < containers; k++)
                        {
                            RolarLoot.Rolar(def.tabelaLoot, xp.Nivel, rng.Next(), loot);
                            for (int j = 0; j < loot.Count; j++) Dar(posses, loot[j].id, loot[j].quantidade);
                        }
                        conhecidas.Add(def.idReceitaBlueprint);
                    }
                    if (evento == EventoTensao.Aviao && LogicaCampanha.Quantidade(posses, "pistola_sinalizadora") > 0 &&
                        Gastar(posses, "cartucho", 1) && rng.NextDouble() < perfil.aviao)
                    {
                        string fonte = tierEvento == 1 ? FontesXP.AviaoTier1 : tierEvento == 2 ? FontesXP.AviaoTier2 : FontesXP.AviaoTier3;
                        Ganhar(xp, r, fonte, t);
                        montarLootAviao(tierEvento, loot);
                        for (int j = 0; j < loot.Count; j++) Dar(posses, loot[j].id, loot[j].quantidade);
                    }
                    evento = EventoTensao.Nenhum;
                }
                // Durante exploração ou encontro, não coleta/constrói simultaneamente no mar.
                bool explorando = ilhaAtual >= 0 && chegada >= 0;
                if (!explorando && evento == EventoTensao.Nenhum)
                {
                    ganchosRestantes += Math.Min(perfil.ganchos, 60d / b.intervaloEntulho);
                    while (ganchosRestantes >= 1)
                    {
                        ganchosRestantes--;
                        double sorteio = rng.NextDouble();
                        int indice = 0;
                        while (indice < pesos.Length - 1 && sorteio >= pesos[indice]) sorteio -= pesos[indice++];
                        string id = entulhoIds[indice];
                        if (id == "barril") AbrirBarril(barril, rng, posses); else Dar(posses, id, 1);
                        Ganhar(xp, r, FontesXP.Gancho, t);
                    }
                    if (t % (c.pescaCadaMinutos * 60) == 0 && LogicaCampanha.Quantidade(posses, "vara") > 0)
                        Ganhar(xp, r, FontesXP.Pesca, t);
                    if (t % (c.construirCadaMinutos * 60) == 0 &&
                        LogicaCampanha.Quantidade(posses, "tabua") >= b.fundacaoTabuas && LogicaCampanha.Quantidade(posses, "plastico") >= b.fundacaoPlasticos)
                    {
                        Gastar(posses, "tabua", b.fundacaoTabuas);
                        Gastar(posses, "plastico", b.fundacaoPlasticos);
                        Ganhar(xp, r, FontesXP.Construir, t);
                    }
                }
                if (t >= proximoTubarao)
                {
                    if (LogicaCampanha.Quantidade(posses, "lanca") > 0 && rng.NextDouble() < perfil.tubarao)
                        Ganhar(xp, r, FontesXP.TubaraoEspantar, t);
                    proximoTubarao = t + b.intervaloAtaqueMinimo + rng.NextDouble() * (b.intervaloAtaqueMaximo - b.intervaloAtaqueMinimo);
                }
                if (t % (c.matarTubaraoCadaMinutos * 60) == 0 && LogicaCampanha.Quantidade(posses, "lanca") > 0)
                    Ganhar(xp, r, FontesXP.TubaraoMatar, t);
                if (!explorando && evento == EventoTensao.Nenhum && t % (c.receitaCadaMinutos * 60) == 0)
                {
                    for (int i = 0; i < receitas.Length; i++)
                    {
                        ReceitaDefinicao receita = receitas[i];
                        if (fabricadas.Contains(receita.resultado) || (receita.precisaBlueprint && !conhecidas.Contains(receita.resultado))) continue;
                        if (!Fabricar(receita, posses, xp, r, t))
                        {
                            // Uma ação fabrica um ingrediente intermediário real que está faltando.
                            // Não entrega a receita final nem ganha XP repetido por fazer mais corda.
                            ReceitaDefinicao intermediaria = Intermediaria(receita, receitas, posses, conhecidas);
                            if (intermediaria == null || !Fabricar(intermediaria, posses, xp, r, t)) continue;
                            Novidade("item:" + intermediaria.resultado, vistas, r, t, ref ultimaNovidade);
                            break;
                        }
                        fabricadas.Add(receita.resultado);
                        Novidade("item:" + receita.resultado, vistas, r, t, ref ultimaNovidade);
                        if (receita.resultado == "rede") campanha.RegistrarMarco(c.marcos[0].id, xp.Nivel, t);
                        break;
                    }
                }
                if (explorando && t >= chegada && t >= proximoConteudo)
                {
                    IlhaLida ilha = ilhas[ilhaAtual];
                    if (recurso < ilha.recursos.Count)
                    {
                        PilhaItem item = ilha.recursos[recurso++];
                        Dar(posses, item.id, item.quantidade);
                        proximoConteudo = t + 60d / perfil.ganchos;
                    }
                    else if (puzzle < ilha.puzzles.Count)
                    {
                        PuzzleLido conteudo = ilha.puzzles[puzzle++];
                        r.xpTotal += xp.GanharXP(FontesXP.Puzzle, conteudo.xp, t, conteudo.id).xpConcedido;
                        for (int k = 0; k < conteudo.receitas.Count; k++) conhecidas.Add(conteudo.receitas[k]);
                        for (int k = 0; k < conteudo.itens.Count; k++) Dar(posses, conteudo.itens[k].id, conteudo.itens[k].quantidade);
                        Novidade("puzzle:" + conteudo.id, vistas, r, t, ref ultimaNovidade);
                        proximoConteudo = t + (c.puzzleMinimoMinutos + rng.NextDouble() * (c.puzzleMaximoMinutos - c.puzzleMinimoMinutos)) * 60;
                    }
                    else if (colecionavel < ilha.bioma.colecionaveis.Length)
                    {
                        Ganhar(xp, r, FontesXP.Colecionavel, t, ilha.bioma.colecionaveis[colecionavel++]);
                        proximoConteudo = t + 60d / perfil.ganchos;
                        // Colecionável repetindo uma atividade não conta como mudança de jogabilidade.
                    }
                    else
                    {
                        if (!string.IsNullOrEmpty(ilha.itemFinal))
                        {
                            Dar(posses, ilha.itemFinal, 1);
                            conhecidas.Add(ilha.receitaFinal);
                            r.xpTotal += xp.GanharXP(FontesXP.Puzzle, ilha.xpFinal, t, ilha.idColetaFinal).xpConcedido;
                            Novidade("item:" + ilha.itemFinal, vistas, r, t, ref ultimaNovidade);
                        }
                        chegada = -1;
                    }
                }
                if (ilhaAtual >= 0 && chegada >= 0 && t >= chegada && !desembarcou)
                {
                    desembarcou = true;
                    Ganhar(xp, r, FontesXP.Ilha, t, "ilha:" + ilhas[ilhaAtual].bioma.id);
                    Novidade("bioma:" + ilhas[ilhaAtual].bioma.id, vistas, r, t, ref ultimaNovidade);
                }
                if (chegada < 0 && campanha.TentarAvancar(xp.Nivel, posses, t))
                {
                    int ato = campanha.AtoAtual;
                    r.duracoes[ato - 2] = t - r.entradas[ato - 2];
                    r.entradas[ato - 1] = t;
                    ilhaAtual = ato - 2;
                    recurso = puzzle = colecionavel = 0;
                    desembarcou = false;
                    chegada = t + b.distanciaIlha / b.velocidadeDeriva;
                    proximoConteudo = chegada;
                    explorando = true;
                }
                if (xp.Desbloqueado(DesbloqueiosProgressao.PiratasTier1) && proximoNavio < 0)
                    proximoNavio = LogicaDiretorPiratas.PrimeiroNavio(t);
                if (xp.Desbloqueado(DesbloqueiosProgressao.AviaoTier1) && proximoAviao < 0)
                    proximoAviao = LogicaDiretorEncontros.PrimeiroVoo(t);
                double duracaoNavio = navio1.tempoIgnorado + navio1.tempoRendidoMaximo + navio1.tempoAfundando;
                pedidos[0] = new PedidoTensao { evento = EventoTensao.Navio, liberado = !explorando && proximoNavio >= 0,
                    agendado = proximoNavio, duracaoPrevista = duracaoNavio };
                pedidos[1] = new PedidoTensao { evento = EventoTensao.Aviao, liberado = !explorando && proximoAviao >= 0,
                    agendado = proximoAviao, duracaoPrevista = duracaoVoo };
                for (int m = 0; m < c.marcos.Length; m++)
                {
                    bool elegivel = campanha.TentarPrazoMarco(m, xp.Nivel, out double prazo);
                    MarcoGarantidoCampanha marco = c.marcos[m];
                    pedidos[m + 2] = new PedidoTensao { evento = marco.evento,
                        liberado = elegivel && !explorando && marco.evento != EventoTensao.Nenhum && marco.id != "campanha.resgate",
                        garantido = true, agendado = prazo, prazo = prazo,
                        duracaoPrevista = marco.evento == EventoTensao.Navio ? duracaoNavio : duracaoVoo };
                }
                int escolhido = orcamento.Escolher(pedidos, t);
                if (escolhido >= 0)
                {
                    evento = pedidos[escolhido].evento;
                    tierEvento = evento == EventoTensao.Navio ? campanha.TierNavioPermitido(xp.Nivel, 6, 11) :
                        xp.Desbloqueado(DesbloqueiosProgressao.AviaoTier3) ? 3 : xp.Desbloqueado(DesbloqueiosProgressao.AviaoTier2) ? 2 : 1;
                    if (escolhido >= 2) tierEvento = c.marcos[escolhido - 2].tier;
                    // T3 sem prefab/definição não é simulado como T2 premiando XP de T3.
                    if (evento == EventoTensao.Navio && (NavioPirataDefinicao.DoTier(tierEvento).tier != tierEvento ||
                        Resources.Load<GameObject>("Piratas/NavioPirata_T" + tierEvento) == null))
                    { evento = EventoTensao.Nenhum; continue; }
                    Assert.IsTrue(orcamento.ConfirmarInicio(evento, t));
                    fimEvento = t + pedidos[escolhido].duracaoPrevista;
                    r.eventos++;
                    Novidade(evento + ":" + tierEvento, vistas, r, t, ref ultimaNovidade);
                    for (int m = 0; m < c.marcos.Length; m++)
                        if (c.marcos[m].evento == evento && c.marcos[m].tier == tierEvento && c.marcos[m].id != "campanha.resgate")
                            campanha.RegistrarMarco(c.marcos[m].id, xp.Nivel, t);
                    if (evento == EventoTensao.Navio) proximoNavio = LogicaDiretorPiratas.ProximoNavio(fimEvento, (float)rng.NextDouble());
                    else proximoAviao = LogicaDiretorEncontros.ProximoVoo(fimEvento, (float)rng.NextDouble());
                }
                // Nível máximo não é vitória. Exige farol fabricado e munição real para a sequência final.
                if (campanha.AtoAtual == 5 && xp.Nivel >= nivelFinal && LogicaCampanha.Quantidade(posses, "farol") > 0 &&
                    LogicaCampanha.Quantidade(posses, "cartucho") >= ConfigFinal.Padrao.sinaisNecessarios && evento == EventoTensao.Nenhum)
                {
                    if (finalIniciado < 0) finalIniciado = t;
                    // Não inventa uma sequência alternativa ao final que o projeto realmente executa.
                    if (LogicaFinal.QuerNavioDaProva(EtapaFinal.Passagem))
                    { r.finalIncompativel = true; break; }
                    if (t >= finalIniciado + ConfigFinal.Padrao.esperaAteAviao + ConfigFinal.Padrao.duracaoResgateMaxima)
                    {
                        r.fim = t;
                        r.duracoes[4] = t - r.entradas[4];
                        break;
                    }
                }
                r.maiorBuraco = Math.Max(r.maiorBuraco, t - ultimaNovidade);
            }
            r.maiorBuraco = Math.Max(r.maiorBuraco, r.observadoAte - ultimaNovidade);
            r.nivel = xp.Nivel;
            r.ato = campanha.AtoAtual;
            r.bloqueio = campanha.ProximoPortao(xp.Nivel, posses);
            return r;
        }

        private static void Ganhar(LogicaProgressao xp, Resultado r, string fonte, double t, string unico = null)
            => r.xpTotal += xp.GanharXP(fonte, xp.Config.XPPadrao(fonte), t, unico).xpConcedido;

        private static void Novidade(string id, HashSet<string> vistas, Resultado r, double t, ref double ultima)
        {
            if (!vistas.Add(id)) return;
            r.maiorBuraco = Math.Max(r.maiorBuraco, t - ultima);
            ultima = t;
            r.novidades++;
        }

        private static ReceitaDefinicao Intermediaria(ReceitaDefinicao alvo, ReceitaDefinicao[] receitas,
            List<PilhaItem> posses, HashSet<string> conhecidas)
        {
            for (int i = 0; i < alvo.ingredientes.Length; i++)
            {
                Ingrediente ingrediente = alvo.ingredientes[i];
                if (LogicaCampanha.Quantidade(posses, ingrediente.id) >= ingrediente.quantidade) continue;
                for (int j = 0; j < receitas.Length; j++)
                    if (receitas[j].resultado == ingrediente.id &&
                        (!receitas[j].precisaBlueprint || conhecidas.Contains(ingrediente.id))) return receitas[j];
            }
            return null;
        }

        private static bool Fabricar(ReceitaDefinicao receita, List<PilhaItem> posses, LogicaProgressao xp, Resultado r, double t)
        {
            for (int i = 0; i < receita.ingredientes.Length; i++)
            {
                Ingrediente ingrediente = receita.ingredientes[i];
                if (LogicaCampanha.Quantidade(posses, ingrediente.id) < ingrediente.quantidade) return false;
            }
            for (int i = 0; i < receita.ingredientes.Length; i++) Gastar(posses, receita.ingredientes[i].id, receita.ingredientes[i].quantidade);
            Dar(posses, receita.resultado, receita.quantidade);
            Ganhar(xp, r, FontesXP.Fabricar, t, "receita:" + receita.resultado);
            r.receitas++;
            return true;
        }

        private static void Dar(List<PilhaItem> posses, string id, int quantidade)
        {
            if (string.IsNullOrEmpty(id) || quantidade <= 0) return;
            for (int i = 0; i < posses.Count; i++)
                if (posses[i].id == id) { posses[i] = new PilhaItem(id, posses[i].quantidade + quantidade); return; }
            posses.Add(new PilhaItem(id, quantidade));
        }

        private static bool Gastar(List<PilhaItem> posses, string id, int quantidade)
        {
            if (LogicaCampanha.Quantidade(posses, id) < quantidade) return false;
            for (int i = 0; i < posses.Count; i++)
                if (posses[i].id == id) { posses[i] = new PilhaItem(id, posses[i].quantidade - quantidade); return true; }
            return false;
        }

        // Leitura de dados das cenas em texto: não abre Unity nem depende de Awake/OnEnable.
        // Falha se o conteúdo mudar para prefab não resolvido, em vez de inventar recompensa de reserva.
        private static IlhaLida LerIlha(string id)
        {
            var ilha = new IlhaLida { bioma = Resources.Load<BiomaDefinicao>("Biomas/" + id) };
            Assert.IsNotNull(ilha.bioma, "Bioma real ausente: " + id);
            string texto = File.ReadAllText(Path.Combine(Application.dataPath, "_Projeto/Cenas/" + ilha.bioma.nomeCena + ".unity"));
            var blocos = new Dictionary<string, string>();
            foreach (Match m in Regex.Matches(texto, @"(?ms)^--- !u!114 &(-?\d+)\r?\n(.*?)(?=^--- |\z)")) blocos.Add(m.Groups[1].Value, m.Groups[2].Value);
            foreach (string bloco in blocos.Values)
            {
                if (bloco.Contains("Jogo.Mundo.Savana.ColetavelIlha"))
                    ilha.recursos.Add(new PilhaItem(Campo(bloco, "idItem"), Inteiro(bloco, "quantidade")));
                if (bloco.Contains("Jogo.Mundo.Vulcao.ColetavelNucleoFarol"))
                {
                    ilha.itemFinal = Campo(bloco, "idItemNucleo");
                    ilha.receitaFinal = Campo(bloco, "idReceitaFarol");
                    ilha.idColetaFinal = Campo(bloco, "idColeta");
                    ilha.xpFinal = Inteiro(bloco, "xpAoColetar");
                }
            }
            for (int p = 0; p < ilha.bioma.puzzles.Length; p++)
            {
                var puzzle = new PuzzleLido { id = ilha.bioma.puzzles[p] };
                string controlador = null;
                foreach (string bloco in blocos.Values)
                    if (Campo(bloco, "idPuzzle") == puzzle.id) { controlador = bloco; break; }
                Assert.IsNotNull(controlador, "Falta controlador serializado de " + puzzle.id);
                string referencias = Regex.Match(controlador, @"(?ms)^  recompensas:\r?\n((?:  - .*\r?\n)*)").Groups[1].Value;
                Assert.IsNotEmpty(referencias, "Sem recompensas legíveis: " + puzzle.id);
                foreach (Match referencia in Regex.Matches(referencias, @"fileID: (-?\d+)"))
                {
                    Assert.IsTrue(blocos.TryGetValue(referencia.Groups[1].Value, out string recompensa), "Recompensa externa precisa de adaptador explícito.");
                    if (recompensa.Contains("Jogo.Puzzles.RecompensaDarXP")) puzzle.xp += Inteiro(recompensa, "xp");
                    if (recompensa.Contains("RecompensaDarBlueprint")) puzzle.receitas.Add(Campo(recompensa, "idReceita"));
                    foreach (Match item in Regex.Matches(recompensa, @"(?m)^  - id: ([^\r\n]+)\r?\n    quantidade: (\d+)"))
                        puzzle.itens.Add(new PilhaItem(item.Groups[1].Value, int.Parse(item.Groups[2].Value, CultureInfo.InvariantCulture)));
                }
                Assert.Greater(puzzle.xp, 0, "XP real do puzzle ausente: " + puzzle.id);
                ilha.puzzles.Add(puzzle);
            }
            return ilha;
        }

        private static string Campo(string bloco, string nome) => Regex.Match(bloco, @"(?m)^  " + nome + @": ([^\r\n]*)").Groups[1].Value;
        private static int Inteiro(string bloco, string nome) => int.Parse(Campo(bloco, nome), CultureInfo.InvariantCulture);

        private static double LerDuracaoVoo(GameObject prefab)
        {
            Assert.IsNotNull(prefab, "Localizar o prefab real do avião no DiretorEncontros; não inventar duração.");
            Assert.IsTrue(prefab.TryGetComponent(out Aviao aviao));
            Assert.Greater(aviao.velocidade, 0);
            Assert.Greater(aviao.percurso, 0);
            return aviao.percurso / aviao.velocidade;
        }

        private static int ContarContainers(int tier)
        {
            GameObject prefab = Resources.Load<GameObject>("Piratas/NavioPirata_T" + tier);
            Assert.IsNotNull(prefab);
            int quantidade = prefab.GetComponentsInChildren<ContainerSaqueNavio>(true).Length;
            Assert.Greater(quantidade, 0);
            return quantidade;
        }

        // AbrirBarril ainda tem números no código existente. Lê os números dessa implementação,
        // sem copiá-los para um segundo balanceamento. Se o formato mudar, o adaptador falha explicitamente.
        private static string LerMetodoBarril()
        {
            string texto = File.ReadAllText(Path.Combine(Application.dataPath, "_Projeto/Scripts/Core/Partida.cs"));
            string corpo = Regex.Match(texto, @"(?s)private void AbrirBarril\(\)\s*\{([^}]+)\}").Groups[1].Value;
            Assert.IsNotEmpty(corpo);
            Assert.AreEqual(5, Regex.Matches(corpo, "Dar\\(").Count, "Atualizar o leitor do barril se o conteúdo mudou.");
            return corpo;
        }

        private static void AbrirBarril(string corpo, Random rng, List<PilhaItem> posses)
        {
            foreach (Match m in Regex.Matches(corpo, "Dar\\(\"([^\"]+)\", Random.Range\\((\\d+), (\\d+)\\)\\)"))
                Dar(posses, m.Groups[1].Value, rng.Next(int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)));
            foreach (Match m in Regex.Matches(corpo, "if \\(Random.value < ([0-9.]+)f\\) Dar\\(\"([^\"]+)\", (\\d+)\\)"))
                if (rng.NextDouble() < double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)) Dar(posses, m.Groups[2].Value, int.Parse(m.Groups[3].Value));
        }
    }
}
