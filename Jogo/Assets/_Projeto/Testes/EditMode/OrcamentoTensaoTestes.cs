using System;
using Jogo.Core;
using Jogo.Inimigos.Piratas;
using Jogo.Progressao;
using Jogo.Qualidade;
using NUnit.Framework;

namespace Jogo.Testes
{
    public sealed class OrcamentoTensaoTestes
    {
        private static PedidoTensao Pedido(EventoTensao tipo, double quando, double duracao,
            bool garantido = false, double prazo = 0) => new PedidoTensao
            { evento = tipo, liberado = true, agendado = quando, duracaoPrevista = duracao, garantido = garantido, prazo = prazo };

        [TestCase(1)] [TestCase(7)] [TestCase(2026)]
        public void MilharesDeMinutosSemConflitoComGarantiasERespiro(int semente)
        {
            const int minutos = 10000;
            var rng = new Random(semente);
            var cronograma = CronogramaCampanha.CriarPadrao();
            try
            {
                double respiro = Balanceamento.Atual.intervaloEntreEncontros;
                double janelaGarantia = cronograma.marcos[2].prazoMinutos * 60d;
                var orcamento = new OrcamentoTensao(respiro);
                // Durações adversariais vêm de intervalos/tempos existentes. Isto não é previsão de clima real.
                double duracaoNavio = NavioPirataDefinicao.Tier1.tempoIgnorado + NavioPirataDefinicao.Tier1.tempoRendidoMaximo;
                var pedidos = new[]
                {
                    Pedido(EventoTensao.Navio, 0, duracaoNavio),
                    Pedido(EventoTensao.Aviao, 0, LogicaDiretorEncontros.PrimeiroAviaoApos),
                    Pedido(EventoTensao.TempestadePesada, 0, LogicaDiretorPiratas.IntervaloMinimo / 2d),
                    Pedido(EventoTensao.Navio, janelaGarantia, duracaoNavio, true, janelaGarantia),
                };
                int[] minutosOcupados = new int[minutos + 1];
                int total = 0, garantias = 0, conflitos = 0, recusas = 0;
                double inicio = -1, fim = -1, ultimoFim = -1;
                EventoTensao evento = EventoTensao.Nenhum;
                for (double agora = 0; agora < minutos * 60d; agora++)
                {
                    if (evento != EventoTensao.Nenhum && agora >= fim)
                    {
                        Assert.IsTrue(orcamento.Encerrar(evento, fim));
                        conflitos += MarcarOcupacao(minutosOcupados, inicio, fim, total);
                        ultimoFim = fim;
                        evento = EventoTensao.Nenhum;
                    }
                    int escolhido = orcamento.Escolher(pedidos, agora);
                    if (escolhido < 0) { recusas++; continue; }
                    Assert.AreEqual(EventoTensao.Nenhum, evento);
                    if (ultimoFim >= 0) Assert.GreaterOrEqual(agora - ultimoFim, respiro);
                    PedidoTensao p = pedidos[escolhido];
                    Assert.IsTrue(orcamento.ConfirmarInicio(p.evento, agora));
                    total++;
                    inicio = agora;
                    fim = agora + p.duracaoPrevista;
                    evento = p.evento;
                    if (p.garantido)
                    {
                        Assert.LessOrEqual(agora, p.prazo, "Marco elegível atrasou mesmo com espaço reservado.");
                        garantias++;
                        pedidos[escolhido].agendado += janelaGarantia;
                        pedidos[escolhido].prazo += janelaGarantia;
                    }
                    else
                    {
                        pedidos[escolhido].agendado = p.evento == EventoTensao.Aviao
                            ? LogicaDiretorEncontros.ProximoVoo(fim, (float)rng.NextDouble())
                            : LogicaDiretorPiratas.ProximoNavio(fim, (float)rng.NextDouble());
                        // Frações de segundo provocam o caso fim/início dentro do mesmo minuto.
                        pedidos[escolhido].duracaoPrevista = p.evento == EventoTensao.Navio ? duracaoNavio :
                            LogicaDiretorEncontros.PrimeiroAviaoApos + rng.NextDouble() * respiro;
                    }
                }
                if (evento != EventoTensao.Nenhum)
                    conflitos += MarcarOcupacao(minutosOcupados, inicio, Math.Min(fim, minutos * 60d), total);
                Assert.AreEqual(0, conflitos);
                Assert.Greater(total, 100);
                Assert.Greater(recusas, 100);
                Assert.AreEqual((int)((minutos * 60d - 1) / janelaGarantia), garantias);
                TestContext.WriteLine($"semente {semente}: {minutos} min, {total} encontros, {garantias} garantias, {conflitos} conflitos");
            }
            finally { UnityEngine.Object.DestroyImmediate(cronograma); }
        }

        // Oráculo independente: marca TODOS os minutos ocupados, não apenas o minuto do início.
        private static int MarcarOcupacao(int[] donos, double inicio, double fim, int dono)
        {
            int conflitos = 0;
            for (int minuto = (int)Math.Floor(inicio / 60d); minuto < Math.Ceiling(fim / 60d) && minuto < donos.Length; minuto++)
            {
                if (donos[minuto] != 0 && donos[minuto] != dono) conflitos++;
                donos[minuto] = dono;
            }
            return conflitos;
        }

        [Test]
        public void ControleSemOrcamentoPrecisaDetectarConflitos()
        {
            var donos = new int[10001];
            var rng = new Random(7);
            int conflitos = 0, dono = 0;
            for (double t = 0; t < 10000 * 60; t = LogicaDiretorPiratas.ProximoNavio(t, (float)rng.NextDouble()))
                conflitos += MarcarOcupacao(donos, t, t + NavioPirataDefinicao.Tier1.tempoRendidoMaximo, ++dono);
            for (double t = 0; t < 10000 * 60; t = LogicaDiretorEncontros.ProximoVoo(t, (float)rng.NextDouble()))
                conflitos += MarcarOcupacao(donos, t, t + LogicaDiretorEncontros.PrimeiroAviaoApos, ++dono);
            Assert.Greater(conflitos, 0, "Oráculo que nunca vê conflito não prova a regra.");
            var fronteira = new int[3];
            MarcarOcupacao(fronteira, 0, 61, 1);
            Assert.AreEqual(1, MarcarOcupacao(fronteira, 62, 63, 2), "Sem sobreposição em segundos, mas compartilham minuto.");
        }

        [TestCase(61d, 120d)] [TestCase(119.9d, 120d)] [TestCase(120d, 120d)]
        public void FimDeEventoLongoTambemOcupaMinuto(double fim, double liberacao)
        {
            var o = new OrcamentoTensao(0);
            Assert.IsTrue(o.ConfirmarInicio(EventoTensao.Navio, 0));
            Assert.IsFalse(o.ConfirmarInicio(EventoTensao.Aviao, fim));
            Assert.IsTrue(o.Encerrar(EventoTensao.Navio, fim));
            Assert.IsFalse(o.ConfirmarInicio(EventoTensao.Aviao, liberacao - 0.01));
            Assert.IsTrue(o.ConfirmarInicio(EventoTensao.Aviao, liberacao));
        }

        [Test]
        public void RespiroParteDoFimRealNaoDoInicioNemDaEstimativa()
        {
            double respiro = Balanceamento.Atual.intervaloEntreEncontros;
            var o = new OrcamentoTensao(respiro);
            var pedidos = new[] { Pedido(EventoTensao.Aviao, 0, 1) };
            Assert.IsTrue(o.ConfirmarInicio(EventoTensao.Navio, 0));
            Assert.AreEqual(-1, o.Escolher(pedidos, 100000));
            Assert.IsTrue(o.Encerrar(EventoTensao.Navio, 100000));
            double libera = o.ProximoInicioPermitido;
            Assert.AreEqual(-1, o.Escolher(pedidos, libera - 0.01));
            Assert.AreEqual(0, o.Escolher(pedidos, libera));
            Assert.GreaterOrEqual(libera - 100000, respiro);
        }

        [Test]
        public void MarcoVencidoTemPrioridadeMasNaoFuraEventoAtivoOuRespiro()
        {
            var o = new OrcamentoTensao(180);
            var p = new[] { Pedido(EventoTensao.TempestadePesada, 0, 60), Pedido(EventoTensao.Navio, 0, 60, true, 30) };
            Assert.AreEqual(1, o.Escolher(p, 31));
            o.ConfirmarInicio(EventoTensao.Aviao, 0);
            Assert.AreEqual(-1, o.Escolher(p, 31));
            o.Encerrar(EventoTensao.Aviao, 40);
            Assert.AreEqual(-1, o.Escolher(p, 219));
            Assert.AreEqual(-1, o.Escolher(p, 220, 1));
            Assert.AreEqual(1, o.Escolher(p, 220));
        }

        [Test]
        public void ReservaEspacoAntesDoPrazoDoMarco()
        {
            var o = new OrcamentoTensao(180);
            var p = new[] { Pedido(EventoTensao.Navio, 0, 600), Pedido(EventoTensao.Aviao, 300, 60, true, 300) };
            Assert.AreEqual(-1, o.Escolher(p, 0));
            Assert.AreEqual(1, o.Escolher(p, 300));
            p[1].liberado = false;
            Assert.AreEqual(0, o.Escolher(p, 0), "Marco ainda inelegível não reserva para sempre.");
        }

        [Test]
        public void DadosInvalidosRecargaEConsultaSemEfeitoColateral()
        {
            var o = new OrcamentoTensao(0);
            Assert.AreEqual(-1, o.Escolher(null, 0));
            Assert.IsFalse(o.ConfirmarInicio((EventoTensao)99, 0));
            Assert.IsFalse(o.ConfirmarInicio(EventoTensao.Aviao, double.NaN));
            Assert.IsFalse(o.ConfirmarInicio(EventoTensao.Aviao, -1));
            Assert.IsFalse(o.Encerrar(EventoTensao.Nenhum, 0));
            Assert.IsFalse(new OrcamentoTensao(double.NaN).ConfirmarInicio(EventoTensao.Navio, 0));
            Assert.IsTrue(o.Restaurar(EventoTensao.Navio, 100));
            Assert.IsFalse(o.Encerrar(EventoTensao.Navio, 99));
            Assert.IsFalse(o.Encerrar(EventoTensao.Aviao, 100));
            Assert.IsFalse(o.Restaurar(EventoTensao.Nenhum, 200));
            Assert.IsTrue(o.Encerrar(EventoTensao.Navio, 181));
            var recarregado = new OrcamentoTensao(0);
            Assert.IsTrue(recarregado.Restaurar(EventoTensao.Nenhum, 190, 181));
            Assert.AreEqual(240, recarregado.ProximoInicioPermitido);
            var p = new[] { Pedido(EventoTensao.Aviao, 0, 60) };
            Assert.AreEqual(-1, recarregado.Escolher(p, 239));
            Assert.AreEqual(0, recarregado.Escolher(p, 240));
            Assert.AreEqual(0, recarregado.Escolher(p, 240), "Consultar não reserva se a criação falhar.");
            p[0].duracaoPrevista = double.NaN;
            Assert.AreEqual(-1, recarregado.Escolher(p, 240));
        }

        [Test]
        public void ConsultasETransicoesNaoAlocam()
        {
            var o = new OrcamentoTensao(0);
            var p = new[] { Pedido(EventoTensao.Navio, 0, 60) };
            double agora = 0;
            int aceitos = 0;
            Action acao = () =>
            {
                for (int i = 0; i < 1000; i++, agora += 120)
                    if (o.Escolher(p, agora) == 0 && o.ConfirmarInicio(EventoTensao.Navio, agora))
                    { aceitos++; o.Encerrar(EventoTensao.Navio, agora + 60); }
            };
            acao();
            ContadorLixo.Alocacoes(acao);
            Assert.AreEqual(0, ContadorLixo.Alocacoes(acao));
            Assert.AreEqual(3000, aceitos);
        }
    }
}
