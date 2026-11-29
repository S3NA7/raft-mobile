using Jogo.Core;
using NUnit.Framework;

namespace Jogo.Testes
{
    public class EncontrosEspacamentoTestes
    {
        private const double Nunca = double.PositiveInfinity;
        private const double Janela = 180d;

        private static double Respiro(double retorno = Nunca, double ilha = Nunca, double outro = Nunca)
        {
            return LogicaDiretorEncontros.RespiroRestante(retorno, ilha, outro, Janela, Janela, Janela);
        }

        [TestCase(0d)]
        [TestCase(60d)]
        [TestCase(179d)]
        public void Navio_AguardaRespiroDepoisDeDesmaioOuRenascimento(double decorrido)
        {
            double espera = Respiro(retorno: decorrido);
            Assert.AreEqual(Janela - decorrido, espera);
            Assert.IsFalse(LogicaDiretorPiratas.PodeLancarNavio(true, 6, 1000d, 900d, false,
                out double adiar, respiroRestante: espera));
            Assert.GreaterOrEqual(adiar, 1000d + espera);
        }

        [TestCase(0d)]
        [TestCase(120d)]
        [TestCase(179d)]
        public void Navio_AguardaPrimeirosMinutosPertoOuDentroDaIlha(double decorrido)
        {
            Assert.IsFalse(LogicaDiretorPiratas.PodeLancarNavio(true, 11, 0d, 0d, false,
                out _, respiroRestante: Respiro(ilha: decorrido)));
        }

        [TestCase(0d)]
        [TestCase(59d)]
        [TestCase(179d)]
        public void EncontrosDiferentes_NaoComecamNoMesmoMinuto_NemAntesDeTresMinutos(double decorrido)
        {
            double espera = Respiro(outro: decorrido);
            // Testa inclusive quando o outro encontro já terminou.
            Assert.IsFalse(LogicaDiretorPiratas.PodeLancarNavio(true, 6, 0d, 0d, false,
                out double navio, respiroRestante: espera));
            Assert.IsFalse(LogicaDiretorEncontros.PodeLancarAviao(true, 0d, 0d, false, false,
                out double aviao, respiroRestante: espera));
            Assert.GreaterOrEqual(navio, espera);
            Assert.GreaterOrEqual(aviao, espera);
        }

        [Test]
        public void Respiro_LiberaNoLimite_SemBloquearParaSempreNaIlha()
        {
            double espera = Respiro(Janela, Janela, Janela);
            Assert.AreEqual(0d, espera);
            Assert.IsTrue(LogicaDiretorPiratas.PodeLancarNavio(true, 6, 0d, 0d, false,
                out _, respiroRestante: espera));
            Assert.IsTrue(LogicaDiretorEncontros.PodeLancarAviao(true, 0d, 0d, false, false,
                out _, respiroRestante: espera));
            Assert.AreEqual(0d, Respiro());
        }

        [Test]
        public void Respiro_UsaMaiorJanela_SemSomarNemReiniciarTempos()
        {
            Assert.AreEqual(170d, Respiro(120d, 10d, 60d));
            Assert.AreEqual(160d, Respiro(130d, 20d, 70d));
            Assert.AreEqual(Janela, Respiro(retorno: -10d));
        }

        [Test]
        public void DuracoesVemDoChamador_AviaoPodeIgnorarRespiroDeRetornoEIlha()
        {
            Assert.AreEqual(240d, LogicaDiretorEncontros.RespiroRestante(60d, 100d, 90d, 300d, 180d, 180d));
            Assert.AreEqual(0d, LogicaDiretorEncontros.RespiroRestante(0d, 0d, Nunca, 0d, 0d, Janela));
        }

        [Test]
        public void EncontroAtivo_BloqueiaOutroMesmoDepoisDoIntervalo_EImpedeTrioComTempestade()
        {
            // A exclusão vale com qualquer clima, mesmo se a tempestade começar por último.
            Assert.IsFalse(LogicaDiretorPiratas.PodeLancarNavio(true, 6, 0d, 0d, false,
                out _, aviaoAtivo: true, respiroRestante: Respiro(outro: 300d)));
            Assert.IsFalse(LogicaDiretorEncontros.PodeLancarAviao(true, 0d, 0d, false, false,
                out _, navioAtivo: true, respiroRestante: Respiro(outro: 300d)), "Inclui navio rendido/em saque");
        }

        [Test]
        public void SemRespiro_NaoIgnoraNivel_DesbloqueioOuAgenda()
        {
            Assert.IsFalse(LogicaDiretorPiratas.PodeLancarNavio(true, 5, 0d, 0d, false, out _));
            Assert.IsFalse(LogicaDiretorPiratas.PodeLancarNavio(false, 6, 0d, 0d, false, out _));
            Assert.IsFalse(LogicaDiretorPiratas.PodeLancarNavio(true, 6, 0d, 1d, false, out _));
            Assert.IsFalse(LogicaDiretorEncontros.PodeLancarAviao(true, 0d, -1d, false, false, out _));
        }
    }
}
