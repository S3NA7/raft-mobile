using Jogo.Combate;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    public sealed class SensacaoCombateM2Testes
    {
        private static Vector3 Posicao(float graus, float distancia) =>
            Quaternion.Euler(0f, graus, 0f) * Vector3.forward * distancia;

        [TestCase(TipoAlvoMira.AtiradorExposto)]
        [TestCase(TipoAlvoMira.PontoFraco)]
        public void AlvoEspecialNoCentroTemPrioridadeSobreCorpoProximo(TipoAlvoMira tipo)
        {
            var alvos = new[]
            {
                new CandidatoMira(Posicao(8f, 4f)),
                new CandidatoMira(Posicao(3f, 30f), tipo: tipo)
            };
            Assert.IsTrue(LogicaMiraAssistida.EscolherAlvo(Vector3.zero, Vector3.forward, 50f, 10f,
                alvos, out int indice, out float angulo));
            Assert.AreEqual(1, indice);
            Assert.AreEqual(3f, angulo, 0.01f);
        }

        [TestCase(TipoAlvoMira.AtiradorExposto)]
        [TestCase(TipoAlvoMira.PontoFraco)]
        public void AlvoEspecialNaBordaNaoRoubaPrioridade(TipoAlvoMira tipo)
        {
            var alvos = new[]
            {
                new CandidatoMira(Posicao(7f, 30f), tipo: tipo),
                new CandidatoMira(Posicao(2f, 4f))
            };
            Assert.IsTrue(LogicaMiraAssistida.EscolherAlvo(Vector3.zero, Vector3.forward, 50f, 10f,
                alvos, out int indice, out _));
            Assert.AreEqual(1, indice);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EntreAtiradorEPontoFracoPrefereOQueODedoCentralizou(bool inverterOrdem)
        {
            var central = new CandidatoMira(Posicao(1f, 35f), tipo: TipoAlvoMira.PontoFraco);
            var lateral = new CandidatoMira(Posicao(4f, 8f), tipo: TipoAlvoMira.AtiradorExposto);
            var alvos = inverterOrdem ? new[] { central, lateral } : new[] { lateral, central };
            Assert.IsTrue(LogicaMiraAssistida.EscolherAlvo(Vector3.zero, Vector3.forward, 50f, 10f,
                alvos, out int indice, out _));
            Assert.AreEqual(inverterOrdem ? 0 : 1, indice);
        }

        [Test]
        public void ProtegidoInvalidoForaDoConeEForaDoAlcanceNaoGanhamPrioridade()
        {
            var alvos = new[]
            {
                new CandidatoMira(Posicao(1f, 4f), valido: false, tipo: TipoAlvoMira.AtiradorExposto),
                new CandidatoMira(Posicao(12f, 4f), tipo: TipoAlvoMira.PontoFraco),
                new CandidatoMira(Posicao(1f, 60f), tipo: TipoAlvoMira.PontoFraco),
                new CandidatoMira(Posicao(8f, 10f))
            };
            Assert.IsTrue(LogicaMiraAssistida.EscolherAlvo(Vector3.zero, Vector3.forward, 30f, 10f,
                alvos, out int indice, out _));
            Assert.AreEqual(3, indice);
        }

        [Test]
        public void ConeCentralConfiguradoLimitaAPrioridade()
        {
            var alvos = new[]
            {
                new CandidatoMira(Posicao(1f, 4f)),
                new CandidatoMira(Posicao(4f, 20f), tipo: TipoAlvoMira.PontoFraco)
            };
            LogicaMiraAssistida.EscolherAlvo(Vector3.zero, Vector3.forward, 30f, 10f,
                alvos, out int estreito, out _, 0.3f);
            LogicaMiraAssistida.EscolherAlvo(Vector3.zero, Vector3.forward, 30f, 10f,
                alvos, out int amplo, out _, 0.5f);
            Assert.AreEqual(0, estreito);
            Assert.AreEqual(1, amplo);
        }

        [Test]
        public void ArrastoRapidoReduzAjudaSemSaltoEParadaRecupera()
        {
            float peso = LogicaMiraAssistida.SuavizarPesoAssistencia(1f, 6f, 1f / 60f, 180f, 0.35f, 16f);
            Assert.That(peso, Is.InRange(0.36f, 0.99f));
            for (int i = 0; i < 60; i++)
                peso = LogicaMiraAssistida.SuavizarPesoAssistencia(peso, 6f, 1f / 60f, 180f, 0.35f, 16f);
            Assert.AreEqual(0.35f, peso, 0.001f);
            float inicioRecuperacao = LogicaMiraAssistida.SuavizarPesoAssistencia(peso, 0f, 1f / 60f, 180f, 0.35f, 16f);
            Assert.That(inicioRecuperacao, Is.InRange(0.36f, 0.99f));
            for (int i = 0; i < 60; i++)
                peso = LogicaMiraAssistida.SuavizarPesoAssistencia(peso, 0f, 1f / 60f, 180f, 0.35f, 16f);
            Assert.AreEqual(1f, peso, 0.001f);
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void MesmoArrastoProduzMesmoPesoEmDiferentesTaxasDeQuadros(int fps)
        {
            float peso = 1f;
            for (int i = 0; i < fps / 5; i++)
                peso = LogicaMiraAssistida.SuavizarPesoAssistencia(peso, 180f / fps, 1f / fps, 180f, 0.35f, 16f);
            float esperado = 0.35f + 0.65f * Mathf.Exp(-16f * 0.2f);
            Assert.AreEqual(esperado, peso, 0.0001f);
        }

        [Test]
        public void PausaPreservaPesoEAssistenciaDesligadaPreservaDirecao()
        {
            Assert.AreEqual(0.6f, LogicaMiraAssistida.SuavizarPesoAssistencia(0.6f, 10f, 0f, 180f, 0.35f, 16f));
            Vector3 direcao = new Vector3(0.03f, 0.02f, 1f).normalized;
            Vector3 resultado = LogicaMiraAssistida.CalcularDirecaoAssistida(Vector3.zero, direcao,
                Posicao(4f, 20f), 10f, 0f);
            Assert.Less(Vector3.Distance(direcao, resultado), 0.00001f);
        }

        [Test]
        public void AssistenciaUsaDirecaoAtualDepoisDeViradaBrusca()
        {
            Vector3 alvo = Posicao(3f, 20f);
            LogicaMiraAssistida.CalcularDirecaoAssistida(Vector3.zero, Vector3.forward, alvo, 10f, 0.5f);
            Vector3 resultado = LogicaMiraAssistida.CalcularDirecaoAssistida(Vector3.zero, Vector3.right, alvo, 10f, 0.5f);
            Assert.AreEqual(Vector3.right, resultado, "Não deve reutilizar a direção anterior nem puxar alvo fora do cone.");
        }
    }
}
