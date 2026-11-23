using Jogo.Core;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>Regras puras da E7: sinalizador e agenda dos aviões (GDD 12 e 0.3).</summary>
    public class EncontrosTestes
    {
        [Test]
        public void Sinalizador_AcertaDentroDaJanela_PertoDaRota_ParaCima()
        {
            float distancia = RegraSinalizador.DistanciaAteRota(new Vector2(0f, 50f), new Vector2(-500f, 0f), new Vector2(500f, 0f));
            Assert.AreEqual(50f, distancia, 1e-3);
            float inclinacao = RegraSinalizador.Inclinacao(new Vector3(0f, 1f, 1f)); // 45°
            Assert.AreEqual(45f, inclinacao, 1e-3);
            Assert.IsTrue(RegraSinalizador.AviaoVe(true, distancia, inclinacao));
        }

        [Test]
        public void Sinalizador_ErraForaDaJanela_Longe_OuDeitado()
        {
            Assert.IsFalse(RegraSinalizador.AviaoVe(false, 10f, 80f), "fora da janela");
            Assert.IsFalse(RegraSinalizador.AviaoVe(true, 150f, 80f), "longe da rota (raio 120 m)");
            Assert.IsFalse(RegraSinalizador.AviaoVe(true, 10f, 20f), "tiro quase deitado (< 35°)");
            Assert.AreEqual(0f, RegraSinalizador.Inclinacao(Vector3.forward), 1e-3);
        }

        [Test]
        public void Agenda_PrimeiroVoo_EIntervalo12a20Minutos()
        {
            Assert.AreEqual(160d, LogicaDiretorEncontros.PrimeiroVoo(100d), 1e-6);
            Assert.AreEqual(100d + 12 * 60, LogicaDiretorEncontros.ProximoVoo(100d, 0f), 1e-6);
            Assert.AreEqual(100d + 20 * 60, LogicaDiretorEncontros.ProximoVoo(100d, 1f), 1e-6);
        }

        [Test]
        public void Agenda_NuncaDuranteCombatePirata_NemComAviaoNoCeu()
        {
            Assert.IsFalse(LogicaDiretorEncontros.PodeLancarAviao(true, 500d, 400d, false, true, out double adiar));
            Assert.AreEqual(500d + LogicaDiretorEncontros.AdiamentoSeOcupado, adiar, 1e-6);
            Assert.IsFalse(LogicaDiretorEncontros.PodeLancarAviao(true, 500d, 400d, true, false, out _));
            Assert.IsFalse(LogicaDiretorEncontros.PodeLancarAviao(false, 500d, 400d, false, false, out _), "não liberado");
            Assert.IsFalse(LogicaDiretorEncontros.PodeLancarAviao(true, 300d, 400d, false, false, out _), "ainda não é hora");
            Assert.IsTrue(LogicaDiretorEncontros.PodeLancarAviao(true, 500d, 400d, false, false, out _));
        }
    }
}
