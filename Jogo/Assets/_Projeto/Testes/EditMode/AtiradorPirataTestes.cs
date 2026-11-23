using Jogo.Core;
using NUnit.Framework;

namespace Jogo.Testes
{
    /// <summary>Atiradores do navio tier 2 (E11) e a rendição com tripulação.</summary>
    public class AtiradorPirataTestes
    {
        private static bool Rodar(ref LogicaAtiradorPirata a, float segundos, bool podeAtirar, float distancia, in ConfigAtirador c,
            out int tiros, out int acertos)
        {
            tiros = 0; acertos = 0;
            bool expostoAlgumaVez = false;
            for (float t = 0f; t < segundos; t += 0.05f)
            {
                if (a.Avancar(0.05f, podeAtirar, distancia, c, out bool acertou)) { tiros++; if (acertou) acertos++; }
                expostoAlgumaVez |= a.Exposto;
            }
            return expostoAlgumaVez;
        }

        [Test]
        public void Ciclo_AvisaAntesDeAtirar_EAbaixaDepois()
        {
            ConfigAtirador c = ConfigAtirador.Padrao;
            var a = new LogicaAtiradorPirata(123u, 1f);
            Assert.AreEqual(FaseAtirador.Abaixado, a.Fase);
            Assert.IsFalse(a.Exposto, "abaixado não leva tiro");

            // Até o fim do aviso de mira não atira.
            float antesDoTiro = 1f + c.levantar + c.mirar - 0.1f;
            for (float t = 0f; t < antesDoTiro; t += 0.05f)
                Assert.IsFalse(a.Avancar(0.05f, true, 30f, c, out _), $"atirou cedo em {t:0.00} s");
            Assert.AreEqual(FaseAtirador.Mirando, a.Fase);
            Assert.Greater(a.ProgressoMira(c), 0.8f);
            Assert.IsTrue(a.Exposto);

            bool atirou = false;
            for (int i = 0; i < 10 && !atirou; i++) atirou = a.Avancar(0.05f, true, 30f, c, out _);
            Assert.IsTrue(atirou);
            for (float t = 0f; t < c.depoisDoTiro + c.abaixar + 0.3f; t += 0.05f) a.Avancar(0.05f, true, 30f, c, out _);
            Assert.AreEqual(FaseAtirador.Abaixado, a.Fase);
        }

        [Test]
        public void SemPoderAtirar_FicaAbaixado_EMorto_NaoFazNada()
        {
            ConfigAtirador c = ConfigAtirador.Padrao;
            var a = new LogicaAtiradorPirata(7u, 0f);
            Assert.IsFalse(Rodar(ref a, 20f, false, 30f, c, out int tiros, out _));
            Assert.AreEqual(0, tiros);
            a.Morrer();
            Assert.IsFalse(Rodar(ref a, 20f, true, 30f, c, out tiros, out _));
            Assert.AreEqual(0, tiros);
            Assert.IsFalse(a.Vivo);
        }

        [Test]
        public void Chance_PertoAcertaMaisQueLonge_EMesmaSementeMesmoResultado()
        {
            ConfigAtirador c = ConfigAtirador.Padrao;
            Assert.AreEqual(c.chancePerto, LogicaAtiradorPirata.ChanceDeAcerto(5f, c), 1e-4);
            Assert.AreEqual(c.chanceLonge, LogicaAtiradorPirata.ChanceDeAcerto(200f, c), 1e-4);

            var perto = new LogicaAtiradorPirata(99u, 0f);
            var longe = new LogicaAtiradorPirata(99u, 0f);
            Rodar(ref perto, 600f, true, 10f, c, out int tirosPerto, out int acertosPerto);
            Rodar(ref longe, 600f, true, 80f, c, out int tirosLonge, out int acertosLonge);
            Assert.AreEqual(tirosPerto, tirosLonge, "o ritmo não depende da distância");
            Assert.Greater(acertosPerto, acertosLonge);

            var repetido = new LogicaAtiradorPirata(99u, 0f);
            Rodar(ref repetido, 600f, true, 10f, c, out int tirosRepetido, out int acertosRepetido);
            Assert.AreEqual(tirosPerto, tirosRepetido);
            Assert.AreEqual(acertosPerto, acertosRepetido);
        }

        [Test]
        public void Rendicao_ComTripulacao_SoQuandoOsAtiradoresCaem()
        {
            var p = new PontosFracosNavio { canhoesTotal = 3, canhoesVivos = 0, mastroInteiro = false, lemeInteiro = false, atiradoresTotal = 2, atiradoresVivos = 1 };
            Assert.IsFalse(LogicaNavioPirata.Rendeu(p), "tier 2: com atirador vivo não se rende");
            p.atiradoresVivos = 0;
            Assert.IsTrue(LogicaNavioPirata.Rendeu(p));
            var tier1 = new PontosFracosNavio { canhoesTotal = 2, canhoesVivos = 0, mastroInteiro = true, lemeInteiro = true };
            Assert.IsTrue(LogicaNavioPirata.Rendeu(tier1), "tier 1 continua como antes");
        }
    }
}
