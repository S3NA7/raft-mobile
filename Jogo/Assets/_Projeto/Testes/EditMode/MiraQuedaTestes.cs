using Jogo.Combate;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>Compensação da queda do projétil na mira assistida (E6, prova do arco).</summary>
    public class MiraQuedaTestes
    {
        [Test]
        public void Elevacao_CanhaoA40m_DaOsTrezeGrausDoGDD()
        {
            Assert.IsTrue(LogicaMiraAssistida.ElevacaoBalistica(40f, 0f, 30f, 9.81f, out float graus));
            Assert.AreEqual(12.9f, graus, 0.1f);
            Assert.IsFalse(LogicaMiraAssistida.ElevacaoBalistica(200f, 0f, 30f, 9.81f, out _), "fora do alcance");
        }

        [Test]
        public void CompensarQueda_OTiroCompensadoPassaPeloAlvo()
        {
            Vector3 origem = new Vector3(0f, 1.7f, 0f);
            Vector3 alvo = new Vector3(0f, -0.35f, 12f); // tubarão a 12 m, logo abaixo da água
            float v = 30f, g = 9.81f;
            Vector3 direcao = LogicaMiraAssistida.CompensarQueda(origem, alvo - origem, alvo, v, g);
            Assert.Greater(direcao.y, (alvo - origem).normalized.y, "levanta a mira");

            // Simula o voo: na distância do alvo, a altura bate com a do alvo (±5 cm).
            Vector3 vel = direcao * v;
            float t = (alvo.z - origem.z) / vel.z;
            float y = origem.y + vel.y * t - 0.5f * g * t * t;
            Assert.AreEqual(alvo.y, y, 0.05f);
        }

        [Test]
        public void CompensarQueda_SemGravidadeOuPerto_NaoMexe()
        {
            Vector3 d = new Vector3(0f, -0.2f, 1f).normalized;
            Assert.AreEqual(d, LogicaMiraAssistida.CompensarQueda(Vector3.zero, d, new Vector3(0f, -2f, 10f), 30f, 0f));
            Assert.AreEqual(d, LogicaMiraAssistida.CompensarQueda(Vector3.zero, d, new Vector3(0f, -0.1f, 0.3f), 30f, 9.81f));
        }
    }
}
