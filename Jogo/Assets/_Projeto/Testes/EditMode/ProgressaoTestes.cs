using System.Collections.Generic;
using Jogo.Core;
using Jogo.Progressao;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>Testes EditMode da progressão (E2, GDD seção 5): curva, tetos por janela, primeira vez, vários níveis e nível máximo.</summary>
    public class ProgressaoTestes
    {
        private ConfigProgressao config;

        [SetUp]
        public void Preparar()
        {
            config = ConfigProgressao.CriarPadrao();
        }

        [TearDown]
        public void Limpar()
        {
            if (config != null) Object.DestroyImmediate(config);
        }

        [Test]
        public void CurvaDeXP_Segue60Mais100N_ETotalAte20()
        {
            var logica = new LogicaProgressao(config, new DadosProgressao());

            Assert.AreEqual(160, logica.XPParaProximoNivel(1), "nível 1 -> 2: 60 + 100*1");
            Assert.AreEqual(260, logica.XPParaProximoNivel(2), "nível 2 -> 3: 60 + 100*2");
            Assert.AreEqual(860, logica.XPParaProximoNivel(8), "nível 8 -> 9: 60 + 100*8");
            Assert.AreEqual(1960, logica.XPParaProximoNivel(19), "nível 19 -> 20: 60 + 100*19");
            Assert.AreEqual(0, logica.XPParaProximoNivel(20), "nível máximo não pede mais XP");

            // M6-01: soma de n=1..19 de (60 + 100n) = 19 * (160 + 1960) / 2 = 20.140 XP.
            Assert.AreEqual(20140, logica.XPTotalAteMaximo());
        }

        [Test]
        public void TetoPorJanela_BloqueiaAcimaDoLimite_EViraDepoisDe10Minutos()
        {
            var dados = new DadosProgressao();
            var logica = new LogicaProgressao(config, dados);

            // Gancho tem teto de 60 XP por janela de 600 s (10 min).
            ResultadoGanhoXP primeiro = logica.GanharXP(FontesXP.Gancho, 55, tempoDeJogo: 10d);
            Assert.AreEqual(55, primeiro.xpConcedido);
            Assert.IsFalse(primeiro.bloqueadoPorTeto);
            Assert.AreEqual(55, logica.XPNaJanelaAtual(FontesXP.Gancho, 10d));

            // Pede 10, mas só restam 5 na janela: concede parcial e sinaliza o teto.
            ResultadoGanhoXP parcial = logica.GanharXP(FontesXP.Gancho, 10, tempoDeJogo: 200d);
            Assert.AreEqual(5, parcial.xpConcedido);
            Assert.IsTrue(parcial.bloqueadoPorTeto);
            Assert.AreEqual(60, logica.XP);

            // Ainda dentro da janela (599 s < 600 s): bloqueia 100%.
            ResultadoGanhoXP bloqueado = logica.GanharXP(FontesXP.Gancho, 1, tempoDeJogo: 599d);
            Assert.AreEqual(0, bloqueado.xpConcedido);
            Assert.IsTrue(bloqueado.bloqueadoPorTeto);
            Assert.AreEqual(60, logica.XP);

            // Aos 600 s (10 min depois do início 0), a janela vira e volta a conceder XP.
            ResultadoGanhoXP novaJanela = logica.GanharXP(FontesXP.Gancho, 25, tempoDeJogo: 600d);
            Assert.AreEqual(25, novaJanela.xpConcedido);
            Assert.IsFalse(novaJanela.bloqueadoPorTeto);
            Assert.AreEqual(85, logica.XP);
            Assert.AreEqual(600d, dados.inicioJanelaXP, 1e-9);
            Assert.AreEqual(25, logica.XPNaJanelaAtual(FontesXP.Gancho, 610d));
        }

        [Test]
        public void TetoPorJanela_EhIndependentePorFonte_EFontesSemTetoNaoBloqueiam()
        {
            var logica = new LogicaProgressao(config, new DadosProgressao());

            // Estoura o teto do gancho (60 XP).
            Assert.AreEqual(60, logica.GanharXP(FontesXP.Gancho, 60, 5d).xpConcedido);
            Assert.AreEqual(0, logica.GanharXP(FontesXP.Gancho, 1, 6d).xpConcedido);

            // Pesca (teto 45) e Construir (teto 40) continuam livres na mesma janela.
            Assert.AreEqual(45, logica.GanharXP(FontesXP.Pesca, 50, 7d).xpConcedido);
            Assert.AreEqual(40, logica.GanharXP(FontesXP.Construir, 45, 8d).xpConcedido);

            // Matar tubarão não tem teto.
            Assert.AreEqual(60, logica.GanharXP(FontesXP.TubaraoMatar, 60, 9d).xpConcedido);
            Assert.AreEqual(60, logica.GanharXP(FontesXP.TubaraoMatar, 60, 10d).xpConcedido);
        }

        [Test]
        public void PrimeiraVezPorId_ConcedeXPApenasUmaVez()
        {
            var dados = new DadosProgressao();
            var logica = new LogicaProgressao(config, dados);

            ResultadoGanhoXP primeira = logica.GanharXP(FontesXP.Fabricar, 20, 30d, idUnico: "corda");
            Assert.AreEqual(20, primeira.xpConcedido);
            Assert.IsFalse(primeira.jaPremiado);
            Assert.IsTrue(logica.JaPremiado("corda"));

            ResultadoGanhoXP repetida = logica.GanharXP(FontesXP.Fabricar, 20, 35d, idUnico: "corda");
            Assert.AreEqual(0, repetida.xpConcedido);
            Assert.IsTrue(repetida.jaPremiado);
            Assert.AreEqual(20, logica.XP);

            // Outra receita ainda premia normalmente.
            ResultadoGanhoXP outra = logica.GanharXP(FontesXP.Fabricar, 20, 40d, idUnico: "copo");
            Assert.AreEqual(20, outra.xpConcedido);
            Assert.AreEqual(40, logica.XP);
            CollectionAssert.AreEquivalent(new[] { "corda", "copo" }, dados.receitasPremiadas);
        }

        [Test]
        public void SubirVariosNiveisDeUmaVez_ConservaRestoEDesbloqueiaTodosOsMarcos()
        {
            var dados = new DadosProgressao();
            var logica = new LogicaProgressao(config, dados);
            var liberados = new List<DesbloqueioNivel>();

            // Nível 1->2 = 160, 2->3 = 260, 3->4 = 360, 4->5 = 460. Total até nível 5 = 1.240 XP.
            // Dando 1.300 XP no nível 1: chega ao nível 5 com 60 XP de resto e libera Savana (3) e Avião T1 (5).
            ResultadoGanhoXP r = logica.GanharXP(FontesXP.NavioTier3, 1300, 100d, novosDesbloqueios: liberados);

            Assert.AreEqual(1300, r.xpConcedido);
            Assert.AreEqual(1, r.nivelAnterior);
            Assert.AreEqual(5, r.nivelAtual);
            Assert.IsTrue(r.SubiuDeNivel);
            Assert.AreEqual(5, logica.Nivel);
            Assert.AreEqual(60, logica.XP);
            Assert.AreEqual(60f / 560f, logica.FracaoNivel, 1e-5f);

            Assert.AreEqual(2, liberados.Count);
            Assert.AreEqual(DesbloqueiosProgressao.IlhaSavana, liberados[0].id);
            Assert.AreEqual(DesbloqueiosProgressao.AviaoTier1, liberados[1].id);
            Assert.IsTrue(logica.Desbloqueado(DesbloqueiosProgressao.IlhaSavana));
            Assert.IsTrue(logica.Desbloqueado(DesbloqueiosProgressao.AviaoTier1));
            Assert.IsFalse(logica.Desbloqueado(DesbloqueiosProgressao.PiratasTier1));
        }

        [Test]
        public void NivelMaximo_TravaEm20_ZeraExcesso_ENaoSobeMais()
        {
            var dados = new DadosProgressao();
            var logica = new LogicaProgressao(config, dados);
            var liberados = new List<DesbloqueioNivel>();

            ResultadoGanhoXP r = logica.GanharXP(FontesXP.NavioTier3, 50000, 120d, novosDesbloqueios: liberados);

            Assert.AreEqual(20, r.nivelAtual);
            Assert.AreEqual(20, logica.Nivel);
            Assert.AreEqual(0, logica.XP);
            Assert.AreEqual(1f, logica.FracaoNivel, 1e-6f);
            Assert.IsTrue(logica.NoNivelMaximo);
            Assert.IsTrue(logica.Desbloqueado(DesbloqueiosProgressao.FarolResgate));
            Assert.AreEqual(config.desbloqueios.Length, liberados.Count);

            // Novos ganhos depois do nível máximo não alteram nível nem XP.
            ResultadoGanhoXP depois = logica.GanharXP(FontesXP.Ilha, 100, 150d, idUnico: "ilha:vulcao");
            Assert.AreEqual(0, depois.xpConcedido);
            Assert.AreEqual(20, logica.Nivel);
            Assert.AreEqual(0, logica.XP);
        }

        [Test]
        public void EstadoSalvoECarregado_PreservaNivelXPTetoEReceitasPremiadas()
        {
            var estado = new EstadoJogo();
            var logicaAntes = new LogicaProgressao(config, estado.progressao);
            logicaAntes.GanharXP(FontesXP.Gancho, 60, 50d);
            logicaAntes.GanharXP(FontesXP.Fabricar, 20, 60d, idUnico: "vara");
            logicaAntes.GanharXP(FontesXP.Ilha, 100, 70d, idUnico: "ilha:savana");

            string json = JsonUtility.ToJson(estado);
            EstadoJogo carregado = JsonUtility.FromJson<EstadoJogo>(json);
            var logicaDepois = new LogicaProgressao(config, carregado.progressao);

            // 60 + 20 + 100 = 180 XP -> nível 2 (custa 160) com 20 XP de resto.
            Assert.AreEqual(2, logicaDepois.Nivel);
            Assert.AreEqual(20, logicaDepois.XP);
            Assert.AreEqual(0, logicaDepois.GanharXP(FontesXP.Gancho, 5, 100d).xpConcedido, "teto do gancho continua valendo");
            Assert.AreEqual(0, logicaDepois.GanharXP(FontesXP.Fabricar, 20, 100d, idUnico: "vara").xpConcedido, "receita já premiada não repete");
            Assert.AreEqual(5, logicaDepois.GanharXP(FontesXP.Gancho, 5, 650d).xpConcedido, "janela vira depois de 600 s");
        }

        [Test]
        public void ConfigPadrao_TemTodasFontesEDesbloqueiosComTextosNaTabela()
        {
            Assert.AreEqual(60, config.xpBase);
            Assert.AreEqual(100, config.xpPorNivel);
            Assert.AreEqual(20, config.nivelMaximo);
            Assert.AreEqual(600d, config.duracaoJanelaSegundos, 1e-9);

            Assert.AreEqual(1, config.XPPadrao(FontesXP.Gancho));
            Assert.AreEqual(60, config.TetoPorJanela(FontesXP.Gancho));
            Assert.AreEqual(3, config.XPPadrao(FontesXP.Pesca));
            Assert.AreEqual(45, config.TetoPorJanela(FontesXP.Pesca));
            Assert.AreEqual(20, config.XPPadrao(FontesXP.Fabricar));
            Assert.AreEqual(2, config.XPPadrao(FontesXP.Construir));
            Assert.AreEqual(40, config.TetoPorJanela(FontesXP.Construir));
            Assert.AreEqual(25, config.XPPadrao(FontesXP.TubaraoEspantar));
            Assert.AreEqual(50, config.TetoPorJanela(FontesXP.TubaraoEspantar));
            Assert.AreEqual(60, config.XPPadrao(FontesXP.TubaraoMatar));
            Assert.AreEqual(100, config.XPPadrao(FontesXP.Ilha));
            Assert.AreEqual(30, config.XPPadrao(FontesXP.Colecionavel));

            Assert.AreEqual(11, config.desbloqueios.Length);
            for (int i = 0; i < config.desbloqueios.Length; i++)
            {
                string chave = config.desbloqueios[i].chaveTexto;
                Assert.IsTrue(Textos.Tentar(chave, out string texto), "Falta chave na tabela pt-BR: " + chave);
                Assert.IsFalse(string.IsNullOrWhiteSpace(texto), chave);
            }
        }
    }
}
