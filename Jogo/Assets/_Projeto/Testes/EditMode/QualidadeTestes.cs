using Jogo.Qualidade;
using NUnit.Framework;

namespace Jogo.Testes
{
    /// <summary>Testes das regras da qualidade automática (Qualidade/Logica/DecisorQualidade.cs).</summary>
    public class QualidadeTestes
    {
        private const float Trecho = 0.5f;

        private static RegrasQualidade Regras() => new RegrasQualidade
        {
            limiteMsBaixar = 17.5f, segundosParaBaixar = 5f, limiteMsSubir = 12f, segundosParaSubir = 30f,
            termicoParaBaixar = 2, termicoMaximoParaSubir = 0, esperaDepoisDeMudar = 10f,
            degrausResolucao = 3, tamanhoDegrau = 0.05f, janelaConfirmacao = 60f,
        };

        /// <summary>Roda o decisor por alguns segundos e devolve a primeira ação diferente de Nenhuma.</summary>
        private static AcaoQualidade Rodar(DecisorQualidade decisor, float segundos, float ms, int termico, out float quando)
        {
            for (float t = Trecho; t <= segundos + 0.001f; t += Trecho)
            {
                AcaoQualidade acao = decisor.Atualizar(Trecho, ms, termico);
                if (acao != AcaoQualidade.Nenhuma)
                {
                    quando = t;
                    return acao;
                }
            }
            quando = -1f;
            return AcaoQualidade.Nenhuma;
        }

        [Test]
        public void Lento_Por5Segundos_BaixaPrimeiroAResolucao()
        {
            var decisor = new DecisorQualidade(Regras(), 2, 2);
            AcaoQualidade acao = Rodar(decisor, 10f, 20f, 0, out float quando);
            Assert.AreEqual(AcaoQualidade.BaixarResolucao, acao);
            Assert.AreEqual(5f, quando, 0.01f);
            Assert.AreEqual(0.95f, decisor.FatorResolucao, 0.001f);
        }

        [Test]
        public void DepoisDosDegraus_TrocaDePerfil()
        {
            var decisor = new DecisorQualidade(Regras(), 2, 2);
            for (int i = 0; i < 3; i++) Rodar(decisor, 20f, 20f, 0, out _);
            AcaoQualidade acao = Rodar(decisor, 20f, 20f, 0, out _);
            Assert.AreEqual(AcaoQualidade.BaixarPerfil, acao);
            Assert.AreEqual(1, decisor.Perfil);
            Assert.AreEqual(0, decisor.Degrau);
        }

        [Test]
        public void Quente_BaixaNaHora()
        {
            var decisor = new DecisorQualidade(Regras(), 2, 2);
            AcaoQualidade acao = Rodar(decisor, 2f, 8f, 2, out float quando);
            Assert.AreEqual(AcaoQualidade.BaixarResolucao, acao);
            Assert.AreEqual(Trecho, quando, 0.01f);
        }

        [Test]
        public void Quente_LogoDepoisDeSubir_BaixaSemEsperar()
        {
            var decisor = new DecisorQualidade(Regras(), 1, 2);
            Assert.AreEqual(AcaoQualidade.SubirPerfil, Rodar(decisor, 31f, 8f, 0, out _));
            AcaoQualidade acao = Rodar(decisor, 2f, 8f, 2, out float quando);
            Assert.AreEqual(AcaoQualidade.BaixarResolucao, acao, "O calor não pode esperar os 10 s depois da subida.");
            Assert.LessOrEqual(quando, 1f);
        }

        [Test]
        public void FrioEFolgado_SobeDepoisDe30Segundos()
        {
            var decisor = new DecisorQualidade(Regras(), 1, 2);
            AcaoQualidade acao = Rodar(decisor, 40f, 8f, 0, out float quando);
            Assert.AreEqual(AcaoQualidade.SubirPerfil, acao);
            Assert.AreEqual(30f, quando, 0.01f);
            Assert.AreEqual(2, decisor.Perfil);
        }

        [Test]
        public void SubidaQueNaoDeuCerto_DobraAFolgaDaProxima()
        {
            var decisor = new DecisorQualidade(Regras(), 1, 2);
            Assert.AreEqual(AcaoQualidade.SubirPerfil, Rodar(decisor, 31f, 8f, 0, out _));
            // No Alto ficou lento: cai de novo (falha registrada) até voltar ao Médio.
            while (decisor.Perfil == 2) Rodar(decisor, 20f, 20f, 0, out _);
            // Folgado de novo: agora precisa de 60 s (o dobro), não 30.
            AcaoQualidade acao = Rodar(decisor, 120f, 8f, 0, out float quando);
            Assert.AreEqual(AcaoQualidade.SubirPerfil, acao);
            Assert.Greater(quando, 59f);
        }

        [Test]
        public void TrocaDePerfil_ExigeODobroDoTempo_DegrauDeResolucaoNao()
        {
            RegrasQualidade regras = Regras();
            regras.multiplicadorTrocaPerfil = 2f;
            var decisor = new DecisorQualidade(regras, 2, 2);
            Assert.AreEqual(AcaoQualidade.BaixarResolucao, Rodar(decisor, 20f, 20f, 0, out float primeiro));
            Assert.AreEqual(5f, primeiro, 0.01f, "degrau de resolução continua em 5 s");
            for (int i = 0; i < 2; i++) Rodar(decisor, 20f, 20f, 0, out _);
            AcaoQualidade acao = Rodar(decisor, 30f, 20f, 0, out float quando);
            Assert.AreEqual(AcaoQualidade.BaixarPerfil, acao);
            Assert.AreEqual(19.5f, quando, 0.01f, "10 s de espera depois de mudar (o último trecho dela já conta) + 10 s lento (o dobro de 5)");

            var subindo = new DecisorQualidade(regras, 1, 2);
            AcaoQualidade sobe = Rodar(subindo, 90f, 8f, 0, out float quandoSobe);
            Assert.AreEqual(AcaoQualidade.SubirPerfil, sobe);
            Assert.AreEqual(60f, quandoSobe, 0.01f, "subir de perfil pede 60 s de folga (o dobro de 30)");
        }

        [Test]
        public void NoMinimo_NaoPassaDoBaixo()
        {
            var decisor = new DecisorQualidade(Regras(), 0, 2);
            for (int i = 0; i < 10; i++) Rodar(decisor, 20f, 30f, 3, out _);
            Assert.AreEqual(0, decisor.Perfil);
            Assert.AreEqual(3, decisor.Degrau);
        }
    }
}
