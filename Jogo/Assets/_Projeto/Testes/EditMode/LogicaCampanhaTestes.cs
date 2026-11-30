using System;
using System.Collections.Generic;
using Jogo.Core;
using Jogo.Itens;
using Jogo.Progressao;
using Jogo.Qualidade;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    public sealed class LogicaCampanhaTestes
    {
        private CronogramaCampanha cronograma;
        private string[] catalogo;

        [SetUp]
        public void Preparar()
        {
            cronograma = CronogramaCampanha.CriarPadrao();
            ItemDefinicao[] itens = Resources.LoadAll<ItemDefinicao>("Itens");
            catalogo = new string[itens.Length];
            for (int i = 0; i < itens.Length; i++) catalogo[i] = itens[i].id;
            Assert.Greater(catalogo.Length, 0, "Catálogo real ausente.");
        }

        [TearDown]
        public void Limpar() => UnityEngine.Object.DestroyImmediate(cronograma);

        private LogicaCampanha Criar(int ato, int nivel = 1, List<DadosIlhaTematica> ilhas = null,
            DadosCampanha dados = null) => new LogicaCampanha(cronograma.ParaRegras(),
                dados ?? new DadosCampanha { ato = ato }, ilhas, nivel, catalogo);

        private List<PilhaItem> PossesDoPortao(int ato)
        {
            var posses = new List<PilhaItem>();
            RequisitoCampanha[] requisitos = cronograma.atos[ato - 1].requisitos;
            for (int i = 0; i < requisitos.Length; i++)
                if (requisitos[i].pendencia == PendenciaCampanha.Nenhuma)
                    posses.Add(new PilhaItem(requisitos[i].itemId, requisitos[i].quantidade));
            return posses;
        }

        [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        public void CadaPortaoExigeNivelEItensIndependentemente(int ato)
        {
            // Exercita cada item REAL. A ausência da bússola é coberta separadamente e não é escondida na simulação.
            if (ato == 2) cronograma.atos[1].requisitos = new[] { new RequisitoCampanha("vela") };
            LogicaCampanha logica = Criar(ato - 1);
            AtoCampanha alvo = cronograma.atos[ato - 1];
            List<PilhaItem> completas = PossesDoPortao(ato);
            ResultadoPortaoCampanha baixo = logica.ProximoPortao(alvo.nivelMinimo - 1, completas);
            Assert.IsFalse(baixo.Aberto);
            Assert.IsTrue(baixo.nivelInsuficiente);
            Assert.AreEqual(alvo.nivelMinimo, baixo.nivelNecessario);
            Assert.AreEqual(0, baixo.quantidadeFaltante);
            Assert.IsTrue(logica.ProximoPortao(alvo.nivelMinimo, completas).Aberto);
            for (int i = 0; i < completas.Count; i++)
            {
                PilhaItem original = completas[i];
                completas[i] = new PilhaItem(original.id, original.quantidade - 1);
                ResultadoPortaoCampanha falta = logica.ProximoPortao(alvo.nivelMinimo, completas);
                Assert.IsFalse(falta.Aberto, original.id);
                Assert.IsFalse(falta.nivelInsuficiente);
                Assert.AreEqual(original.id, falta.itemFaltante);
                Assert.AreEqual(1, falta.quantidadeFaltante);
                Assert.IsFalse(logica.TentarAvancar(alvo.nivelMinimo, completas, 0));
                completas[i] = original;
            }
            Assert.IsTrue(logica.TentarAvancar(alvo.nivelMinimo, completas, 0));
            Assert.AreEqual(ato, logica.AtoAtual);
        }

        [Test]
        public void BussolaAusenteNaoViraItemFicticioNemPortaoAberto()
        {
            var logica = Criar(1);
            ResultadoPortaoCampanha r = logica.ProximoPortao(3, PossesDoPortao(2));
            Assert.IsFalse(r.Aberto);
            Assert.AreEqual(PendenciaCampanha.BussolaComoItem, r.pendencia);
            Assert.IsFalse(logica.TentarAvancar(20, PossesDoPortao(2), 0));
        }

        [TestCase(1, 1)] [TestCase(3, 2)] [TestCase(8, 3)] [TestCase(13, 4)] [TestCase(18, 5)]
        public void SaveAntigoDeduzAtoPeloNivel(int nivel, int esperado)
        {
            Assert.AreEqual(esperado, Criar(0, nivel).AtoAtual);
            Assert.AreEqual(1, Criar(1, nivel).AtoAtual, "Save novo não pode pular itens pelo nível.");
        }

        [TestCase("savana", 2)] [TestCase("caverna", 3)] [TestCase("pirata", 4)] [TestCase("vulcao", 5)]
        public void IlhaVisitadaPrevaleceMesmoComNivelBaixo(string bioma, int esperado)
        {
            var ilhas = new List<DadosIlhaTematica> { null, new DadosIlhaTematica { bioma = bioma, visitada = true } };
            var logica = Criar(0, 1, ilhas);
            Assert.AreEqual(esperado, logica.AtoAtual);
            Assert.IsTrue(logica.IlhaLiberada(bioma));
            Assert.IsTrue(logica.AvaliarEntrada(esperado, 1, null).Aberto);
            ilhas[1].visitada = false;
            Assert.AreEqual(1, Criar(0, 1, ilhas).AtoAtual, "Revelada não é visitada.");
        }

        [Test]
        public void IlhaLegadaDesconhecidaVisitadaContinuaAcessivel()
        {
            var logica = Criar(0, 1, new List<DadosIlhaTematica>
            { new DadosIlhaTematica { id = "bioma_legado", visitada = true } });
            Assert.IsTrue(logica.IlhaLiberada("bioma_legado"));
            Assert.IsFalse(logica.IlhaLiberada("desconhecida"));
            Assert.AreEqual(1, logica.AtoAtual);
        }

        [Test]
        public void AtoNaoVoltaComPerdaDeItensNivelOuRecarga()
        {
            var dados = new DadosCampanha { ato = 3 };
            LogicaCampanha logica = Criar(3, dados: dados);
            Assert.IsTrue(logica.TentarAvancar(13, PossesDoPortao(4), 100));
            Assert.IsFalse(logica.TentarAvancar(1, null, 101));
            Assert.AreEqual(4, logica.AtoAtual);
            Assert.IsTrue(logica.IlhaLiberada("caverna"));
            Assert.AreEqual(4, Criar(0, 1, dados: dados).AtoAtual);
        }

        [Test]
        public void MarcoMantemPrazoNaRecargaENaoRepete()
        {
            var dados = new DadosCampanha { ato = 3 };
            var logica = Criar(3, dados: dados);
            double entrada = 600;
            Assert.IsTrue(logica.RegistrarEntradaAtual(entrada));
            double prazo = entrada + cronograma.marcos[2].prazoMinutos * 60;
            Assert.AreEqual(-1, logica.MarcoVencido(8, prazo - 1));
            Assert.AreEqual(2, logica.MarcoVencido(8, prazo));
            logica = Criar(3, dados: dados);
            Assert.IsFalse(logica.RegistrarEntradaAtual(prazo));
            Assert.IsTrue(logica.TentarTempoEntrada(3, out double restaurado));
            Assert.AreEqual(entrada, restaurado);
            Assert.IsTrue(logica.RegistrarMarco(cronograma.marcos[2].id, 8, prazo));
            Assert.IsFalse(logica.RegistrarMarco(cronograma.marcos[2].id, 8, prazo + 1));
            Assert.AreEqual(-1, logica.MarcoVencido(8, prazo + 1));
            Assert.AreEqual(2, dados.marcos.Count);
        }

        [Test]
        public void MarcoVencidoDeAtoAnteriorNaoSome()
        {
            var logica = Criar(3);
            logica.RegistrarEntradaAtual(0);
            Assert.IsTrue(logica.TentarAvancar(13, PossesDoPortao(4), 60));
            Assert.AreEqual(2, logica.MarcoVencido(13, 60 * cronograma.marcos[2].prazoMinutos));
        }

        [Test]
        public void ChefeSoDepoisDo16MesmoComPrazoVencido()
        {
            var logica = Criar(4);
            logica.RegistrarEntradaAtual(0);
            Assert.IsFalse(logica.PodeChefe(15));
            Assert.AreEqual(2, logica.TierNavioPermitido(15, 6, 11));
            Assert.AreEqual(-1, logica.MarcoVencido(15, 100000));
            Assert.IsFalse(logica.RegistrarMarco(cronograma.marcos[3].id, 15, 100000));
            Assert.IsTrue(logica.PodeChefe(16));
            Assert.AreEqual(3, logica.TierNavioPermitido(16, 6, 11));
            Assert.AreEqual(3, logica.MarcoVencido(16, 100000));
            Assert.IsFalse(Criar(3).PodeChefe(20));
            cronograma.nivelChefe = 1;
            Assert.IsFalse(Criar(4).PodeChefe(15), "Configuração estragada não antecipa o chefe do GDD.");
        }

        [Test]
        public void IdsDoCronogramaExistemNoCatalogoReal()
        {
            for (int a = 0; a < cronograma.atos.Length; a++)
                for (int i = 0; i < cronograma.atos[a].requisitos.Length; i++)
                {
                    RequisitoCampanha requisito = cronograma.atos[a].requisitos[i];
                    if (requisito.pendencia != PendenciaCampanha.Nenhuma) continue;
                    CollectionAssert.Contains(catalogo, requisito.itemId);
                }
            for (int i = 0; i < cronograma.novidades.Length; i++)
                if (cronograma.novidades[i].tipo == TipoNovidadeCampanha.Item)
                    CollectionAssert.Contains(catalogo, cronograma.novidades[i].conteudoId);
            Assert.AreEqual(LogicaCampanha.TotalAtos, cronograma.atos.Length);
        }

        [Test]
        public void DadosEstragadosNaoQuebramNemLiberamRequisitosDesconhecidos()
        {
            Assert.AreEqual(5, Criar(int.MaxValue).AtoAtual);
            Assert.AreEqual(1, Criar(-10, -1).AtoAtual);
            var dados = new DadosCampanha { ato = 3, marcos = null };
            var logica = Criar(3, dados: dados);
            Assert.IsFalse(logica.RegistrarEntradaAtual(double.NaN));
            Assert.IsFalse(logica.RegistrarEntradaAtual(-1));
            Assert.IsFalse(logica.RegistrarEntradaAtual(double.PositiveInfinity));
            Assert.AreEqual(-1, logica.MarcoVencido(20, double.NaN));
            Assert.IsFalse(logica.RegistrarMarco("inventado", 20, 10));
            Assert.IsFalse(logica.AvaliarEntrada(99, 20, null).Aberto);
            Assert.IsFalse(logica.AvaliarEntrada(0, 20, null).Aberto);
            Assert.IsFalse(logica.ProximoPortao(20, null).Aberto);
            cronograma.atos[3].requisitos = new[] { new RequisitoCampanha("inexistente") };
            Assert.IsTrue(logica.ProximoPortao(20, new List<PilhaItem> { new PilhaItem("inexistente", 1) }).configuracaoInvalida);
            cronograma.atos[3].requisitos = null;
            Assert.IsFalse(logica.ProximoPortao(20, null).Aberto);
            var semRegras = new LogicaCampanha(default, null, null, 1, null);
            Assert.AreEqual(1, semRegras.AtoAtual);
            Assert.IsFalse(semRegras.ProximoPortao(20, null).Aberto);
        }

        [Test]
        public void TresAguasSomamPilhasIgnoramNegativosESaturamSemEstourar()
        {
            var posses = PossesDoPortao(5);
            posses[1] = new PilhaItem("copo_agua", 1);
            posses.Add(new PilhaItem("copo_agua", 1));
            posses.Add(new PilhaItem("copo_agua", -100));
            var logica = Criar(4);
            Assert.AreEqual(1, logica.ProximoPortao(18, posses).quantidadeFaltante);
            posses.Add(new PilhaItem("copo_agua", int.MaxValue));
            Assert.IsTrue(logica.ProximoPortao(18, posses).Aberto);
            Assert.AreEqual(int.MaxValue, LogicaCampanha.Quantidade(posses, "copo_agua"));
        }

        [Test]
        public void ConsultasERegistroPreparadoNaoAlocamEContadorEnxergaControle()
        {
            var logica = Criar(3);
            var posses = PossesDoPortao(4);
            logica.RegistrarEntradaAtual(0);
            int soma = 0;
            Action consultar = () =>
            {
                for (int i = 0; i < 1000; i++)
                {
                    soma += logica.AtoAtual;
                    if (logica.ProximoPortao(13, posses).Aberto) soma++;
                    if (logica.IlhaLiberada("caverna")) soma++;
                    soma += logica.MarcoVencido(16, 4000);
                    soma += logica.TierNavioPermitido(16, 6, 11);
                    logica.TentarPrazoMarco(2, 16, out _);
                }
            };
            consultar();
            ContadorLixo.Alocacoes(consultar);
            Assert.AreEqual(0, ContadorLixo.Alocacoes(consultar));
            Assert.Greater(soma, 0);
            // Aquece o caminho de escrita num objeto separado para não medir apenas a recusa por repetição.
            var aquecimento = Criar(3);
            aquecimento.RegistrarEntradaAtual(0);
            aquecimento.RegistrarMarco(cronograma.marcos[2].id, 8, 4000);
            bool gravou = false;
            Action registrar = () => gravou = logica.RegistrarMarco(cronograma.marcos[2].id, 8, 4000);
            Assert.AreEqual(0, ContadorLixo.Alocacoes(registrar));
            Assert.IsTrue(gravou);
            object controle = null;
            Action alocar = () => controle = new byte[1024];
            alocar();
            Assert.Greater(ContadorLixo.Alocacoes(alocar), 0, "A prova precisa detectar alocação real.");
            GC.KeepAlive(controle);
        }
    }
}
