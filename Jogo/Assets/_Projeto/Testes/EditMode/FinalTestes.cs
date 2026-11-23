using Jogo.Core;
using NUnit.Framework;

namespace Jogo.Testes
{
    /// <summary>Final do jogo (E12, GDD 14).</summary>
    public class FinalTestes
    {
        private static readonly ConfigFinal C = ConfigFinal.Padrao;

        [Test]
        public void CaminhoFeliz_FarolNoite_TresSinais_Bote_ModoLivre()
        {
            var s = new SituacaoFinal { temFarol = true, farolLigado = true, noite = false };
            Assert.AreEqual(EtapaFinal.FarolLigado, LogicaFinal.Proxima(EtapaFinal.Inativo, s, 0f, C));
            Assert.AreEqual(EtapaFinal.FarolLigado, LogicaFinal.Proxima(EtapaFinal.FarolLigado, s, 999f, C), "de dia não chama");
            s.noite = true;
            Assert.AreEqual(EtapaFinal.FarolLigado, LogicaFinal.Proxima(EtapaFinal.FarolLigado, s, C.esperaAteAviao - 1f, C));
            Assert.AreEqual(EtapaFinal.Passagem, LogicaFinal.Proxima(EtapaFinal.FarolLigado, s, C.esperaAteAviao, C));
            Assert.IsTrue(LogicaFinal.QuerNavioDaProva(EtapaFinal.Passagem));
            s.sinaisVistos = 2;
            Assert.AreEqual(EtapaFinal.Passagem, LogicaFinal.Proxima(EtapaFinal.Passagem, s, 10f, C));
            s.sinaisVistos = 3;
            Assert.AreEqual(EtapaFinal.Resgate, LogicaFinal.Proxima(EtapaFinal.Passagem, s, 10f, C));
            Assert.AreEqual(EtapaFinal.Resgate, LogicaFinal.Proxima(EtapaFinal.Resgate, s, 5f, C));
            s.boteChegou = true;
            Assert.AreEqual(EtapaFinal.Concluido, LogicaFinal.Proxima(EtapaFinal.Resgate, s, 5f, C));
            Assert.AreEqual(EtapaFinal.Concluido, LogicaFinal.Proxima(EtapaFinal.Concluido, default, 0f, C), "modo livre não volta");
        }

        [Test]
        public void ErrouAPassagem_OAviaoVoltaDepois_EDesligarCancela()
        {
            var s = new SituacaoFinal { temFarol = true, farolLigado = true, noite = true, sinaisVistos = 1, aviaoSaiu = true };
            Assert.AreEqual(EtapaFinal.FarolLigado, LogicaFinal.Proxima(EtapaFinal.Passagem, s, 60f, C));
            s.farolLigado = false;
            Assert.AreEqual(EtapaFinal.Inativo, LogicaFinal.Proxima(EtapaFinal.FarolLigado, s, 0f, C));
            Assert.AreEqual(EtapaFinal.Concluido, LogicaFinal.Proxima(EtapaFinal.Resgate, default, C.duracaoResgateMaxima, C), "bote atrasado não trava o final");
        }

        [Test]
        public void Noite_EBloqueioDeEncontros()
        {
            Assert.IsTrue(LogicaFinal.EhNoite(0.9f));
            Assert.IsTrue(LogicaFinal.EhNoite(0.1f));
            Assert.IsFalse(LogicaFinal.EhNoite(0.5f));
            Assert.IsTrue(LogicaFinal.BloqueiaEncontrosComuns(EtapaFinal.Passagem));
            Assert.IsFalse(LogicaFinal.BloqueiaEncontrosComuns(EtapaFinal.Concluido), "modo livre: aviões e piratas continuam");
        }
    }
}
