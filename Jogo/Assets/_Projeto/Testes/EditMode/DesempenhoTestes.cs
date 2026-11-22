using Jogo.Qualidade;
using NUnit.Framework;

namespace Jogo.Testes
{
    /// <summary>Testes das contas do medidor de desempenho (Qualidade/Logica/AmostrasDesempenho.cs).</summary>
    public class DesempenhoTestes
    {
        [Test]
        public void SessentaFps_CertinhoEmTudo()
        {
            var amostras = new AmostrasDesempenho();
            for (int i = 0; i < 600; i++) amostras.Registrar(1f / 60f);
            ResumoDesempenho r = amostras.Fechar();
            Assert.AreEqual(60f, r.fpsMedio, 0.1f);
            Assert.AreEqual(60f, r.fpsMinimo, 0.5f);
            Assert.AreEqual(16.7f, r.msMedio, 0.1f);
            Assert.AreEqual(0, r.travadas);
        }

        [Test]
        public void QuedaNoFimDaJanela_ApareceNoPiorSegundo()
        {
            // 549 quadros a 60 fps e depois 0,9 s a 10 fps logo antes de fechar.
            var amostras = new AmostrasDesempenho();
            for (int i = 0; i < 549; i++) amostras.Registrar(1f / 60f);
            for (int i = 0; i < 9; i++) amostras.Registrar(0.1f);
            ResumoDesempenho r = amostras.Fechar();
            Assert.AreEqual(10f, r.fpsMinimo, 0.5f);
        }

        [Test]
        public void QuadroAcimaDe100ms_ContaComoTravada()
        {
            var amostras = new AmostrasDesempenho();
            amostras.Registrar(1f / 60f);
            amostras.Registrar(0.25f);
            amostras.Registrar(0.1f); // exatamente 100 ms ainda não conta
            ResumoDesempenho r = amostras.Fechar();
            Assert.AreEqual(1, r.travadas);
            Assert.AreEqual(250f, r.msPior, 0.5f);
        }

        [Test]
        public void Fechar_ComecaUmaJanelaNova()
        {
            var amostras = new AmostrasDesempenho();
            amostras.Registrar(0.5f);
            amostras.Fechar();
            for (int i = 0; i < 120; i++) amostras.Registrar(1f / 60f);
            ResumoDesempenho r = amostras.Fechar();
            Assert.AreEqual(120, r.quadros);
            Assert.AreEqual(0, r.travadas);
            Assert.AreEqual(16.7f, r.msPior1Porcento, 0.2f); // o quadro de 500 ms ficou na janela anterior
        }

        [Test]
        public void Pior1Porcento_EAMediaDosQuadrosMaisLentos()
        {
            // 990 quadros de 16 ms e 10 de 40 ms: o 1% mais lento são exatamente os 10 de 40 ms.
            var amostras = new AmostrasDesempenho();
            for (int i = 0; i < 990; i++) amostras.Registrar(0.016f);
            for (int i = 0; i < 10; i++) amostras.Registrar(0.040f);
            ResumoDesempenho r = amostras.Fechar();
            Assert.AreEqual(40f, r.msPior1Porcento, AmostrasDesempenho.LarguraFaixaMs);
        }

        [Test]
        public void Pior1Porcento_SomaQuadrosLongosECurtos()
        {
            // 199 quadros de 16 ms, 1 de 300 ms (histograma grosso) e 1 de 20 ms: 1% de 201 = 3 quadros.
            var amostras = new AmostrasDesempenho();
            for (int i = 0; i < 199; i++) amostras.Registrar(0.016f);
            amostras.Registrar(0.3f);
            amostras.Registrar(0.020f);
            ResumoDesempenho r = amostras.Fechar();
            Assert.AreEqual((300f + 20f + 16f) / 3f, r.msPior1Porcento, AmostrasDesempenho.LarguraFaixaLongaMs / 3f + 0.1f);
        }

        [Test]
        public void Pior1Porcento_SeparaQuadrosLongosDiferentes()
        {
            // 98 quadros rápidos, um de 110 ms e outro de 500 ms: o 1% (1 quadro) é o de 500 ms, não a média dos dois.
            var amostras = new AmostrasDesempenho();
            for (int i = 0; i < 98; i++) amostras.Registrar(0.016f);
            amostras.Registrar(0.11f);
            amostras.Registrar(0.5f);
            ResumoDesempenho r = amostras.Fechar();
            Assert.AreEqual(500f, r.msPior1Porcento, AmostrasDesempenho.LarguraFaixaLongaMs);
        }

        [Test]
        public void Pior1Porcento_QuadroAcimaDe2Segundos_UsaADuracaoReal()
        {
            var amostras = new AmostrasDesempenho();
            for (int i = 0; i < 99; i++) amostras.Registrar(0.016f);
            amostras.Registrar(3f);
            ResumoDesempenho r = amostras.Fechar();
            Assert.AreEqual(3000f, r.msPior1Porcento, 0.5f);
        }

        [Test]
        public void QuadroInvalido_EIgnorado()
        {
            var amostras = new AmostrasDesempenho();
            amostras.Registrar(float.NaN);
            amostras.Registrar(float.PositiveInfinity);
            amostras.Registrar(0f);
            amostras.Registrar(1f / 60f);
            ResumoDesempenho r = amostras.Fechar();
            Assert.AreEqual(1, r.quadros);
            Assert.AreEqual(16.7f, r.msPior1Porcento, 0.2f);
        }
    }
}
