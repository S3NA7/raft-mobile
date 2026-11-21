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
        }
    }
}
