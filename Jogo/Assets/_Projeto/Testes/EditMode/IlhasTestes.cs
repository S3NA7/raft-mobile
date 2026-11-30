using Jogo.Core;
using NUnit.Framework;

namespace Jogo.Testes
{
    /// <summary>Contas das ilhas temáticas (E4, GDD 7.1 e 0.3).</summary>
    public class IlhasTestes
    {
        private const float Carregar = 350f, Descarregar = 420f, Reposicionar = 600f;

        [Test]
        public void PosicaoAFrente_SegueORumo()
        {
            LogicaIlhas.PosicaoAFrente(1000d, 2000d, 90f, 350f, out double x, out double z);
            Assert.AreEqual(1350d, x, 1e-3);
            Assert.AreEqual(2000d, z, 1e-3);
            LogicaIlhas.PosicaoAFrente(0d, 0d, 0f, 350f, out x, out z);
            Assert.AreEqual(0d, x, 1e-3);
            Assert.AreEqual(350d, z, 1e-3);
        }

        [Test]
        public void Decidir_CarregaPerto_DescarregaLonge_ComFolga()
        {
            Assert.AreEqual(AcaoIlha.Carregar, LogicaIlhas.Decidir(300, false, false, false, Carregar, Descarregar, Reposicionar));
            Assert.AreEqual(AcaoIlha.Nada, LogicaIlhas.Decidir(360, true, false, false, Carregar, Descarregar, Reposicionar), "folga: não descarrega logo depois de carregar");
            Assert.AreEqual(AcaoIlha.Descarregar, LogicaIlhas.Decidir(450, true, false, true, Carregar, Descarregar, Reposicionar));
        }

        [Test]
        public void Decidir_ComOJogadorNela_NuncaDescarrega()
        {
            Assert.AreEqual(AcaoIlha.Nada, LogicaIlhas.Decidir(5000, true, true, true, Carregar, Descarregar, Reposicionar));
            Assert.AreEqual(AcaoIlha.Carregar, LogicaIlhas.Decidir(5000, false, true, true, Carregar, Descarregar, Reposicionar));
        }

        [Test]
        public void Decidir_PassouDireto_VoltaParaAFrente_SoSeNaoVisitou()
        {
            Assert.AreEqual(AcaoIlha.Reposicionar, LogicaIlhas.Decidir(700, false, false, false, Carregar, Descarregar, Reposicionar));
            Assert.AreEqual(AcaoIlha.Nada, LogicaIlhas.Decidir(700, false, false, true, Carregar, Descarregar, Reposicionar));
        }

        // FIX-03: ilhas já visitadas voltam, primeiro as que têm puzzle pendente.
        [Test]
        public void Revisitar_PendentePrimeiro_EmRoda()
        {
            var visitadas = new[] { true, true, true, false };
            var pendentes = new[] { true, false, true, false };
            Assert.AreEqual(0, LogicaIlhas.ProximaARevisitar(visitadas, pendentes, 4, -1));
            Assert.AreEqual(2, LogicaIlhas.ProximaARevisitar(visitadas, pendentes, 4, 0), "a de puzzle resolvido espera");
            Assert.AreEqual(0, LogicaIlhas.ProximaARevisitar(visitadas, pendentes, 4, 2));
        }

        [Test]
        public void Revisitar_SemPendente_PassaPorTodasAsVisitadas()
        {
            var visitadas = new[] { true, false, true };
            var pendentes = new bool[3];
            Assert.AreEqual(2, LogicaIlhas.ProximaARevisitar(visitadas, pendentes, 3, 0));
            Assert.AreEqual(0, LogicaIlhas.ProximaARevisitar(visitadas, pendentes, 3, 2));
        }

        [Test]
        public void Revisitar_UmaSoVoltaSempre_ENenhumaDevolveMenosUm()
        {
            Assert.AreEqual(0, LogicaIlhas.ProximaARevisitar(new[] { true }, new[] { false }, 1, 0));
            Assert.AreEqual(1, LogicaIlhas.ProximaARevisitar(new[] { false, true }, new[] { false, true }, 2, 1));
            Assert.AreEqual(-1, LogicaIlhas.ProximaARevisitar(new bool[4], new bool[4], 4, -1));
            Assert.AreEqual(-1, LogicaIlhas.ProximaARevisitar(new bool[0], new bool[0], 0, -1));
        }
    }
}
