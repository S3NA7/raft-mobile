using System;
using System.IO;
using Jogo.Core;
using Jogo.Puzzles;
using NUnit.Framework;

namespace Jogo.Testes
{
    /// <summary>
    /// Testes unitários (EditMode, C# puro em Jogo.Core) da fase E3:
    /// condições de <see cref="LogicaPuzzle"/> (Todas, Qualquer, Sequência e Combinação)
    /// e persistência de puzzles, gatilhos e colecionáveis em <see cref="EstadoJogo.ilhas"/>.
    /// </summary>
    public class PuzzlesTestes
    {
        [Test]
        public void Todas_ResolveSomenteQuandoTodosAtivos_EUmaVezSo()
        {
            var logica = new LogicaPuzzle(TipoCondicaoPuzzle.Todas, new[]
            {
                new AlvoGatilho("a", 1),
                new AlvoGatilho("b", 1),
            });

            Assert.IsFalse(logica.RegistrarMudanca("a", 1).resolvido);
            // Desativar antes do segundo não resolve.
            Assert.IsFalse(logica.RegistrarMudanca("a", 0).resolvido);
            Assert.IsFalse(logica.RegistrarMudanca("b", 1).resolvido);
            // Agora ambos ativos: resolve.
            ResultadoAvaliacaoPuzzle res = logica.RegistrarMudanca("a", 1);
            Assert.IsTrue(res.resolvido);
            Assert.IsTrue(logica.Resolvido);

            // Depois de resolvido, desativar um gatilho não desfaz a resolução.
            Assert.IsTrue(logica.RegistrarMudanca("a", 0).resolvido);
            Assert.IsTrue(logica.Resolvido);
        }

        [Test]
        public void Qualquer_ResolveNoPrimeiroGatilhoAtivo()
        {
            var logica = new LogicaPuzzle(TipoCondicaoPuzzle.Qualquer, new[]
            {
                new AlvoGatilho("a", 1),
                new AlvoGatilho("b", 1),
                new AlvoGatilho("c", 1),
            });

            Assert.IsFalse(logica.RegistrarMudanca("outro", 1).resolvido, "Gatilho fora da lista não resolve.");
            Assert.IsFalse(logica.RegistrarMudanca("b", 0).resolvido);
            Assert.IsTrue(logica.RegistrarMudanca("b", 1).resolvido);
            Assert.IsTrue(logica.Resolvido);
        }

        [Test]
        public void Sequencia_OrdemCertaResolve_MesmoSaindoDaPlacaEntrePassos()
        {
            var logica = new LogicaPuzzle(TipoCondicaoPuzzle.Sequencia, new[]
            {
                new AlvoGatilho("p1", 1),
                new AlvoGatilho("p2", 1),
                new AlvoGatilho("p3", 1),
            });

            ResultadoAvaliacaoPuzzle r1 = logica.RegistrarMudanca("p1", 1);
            Assert.IsFalse(r1.resolvido);
            Assert.IsFalse(r1.sequenciaReiniciada);
            Assert.AreEqual(1, r1.passoSequencia);

            // Sair da placa 1 (volta para 0) não pode reiniciar a sequência.
            ResultadoAvaliacaoPuzzle r1Sai = logica.RegistrarMudanca("p1", 0);
            Assert.IsFalse(r1Sai.resolvido);
            Assert.IsFalse(r1Sai.sequenciaReiniciada);
            Assert.AreEqual(1, r1Sai.passoSequencia);

            ResultadoAvaliacaoPuzzle r2 = logica.RegistrarMudanca("p2", 1);
            Assert.IsFalse(r2.resolvido);
            Assert.AreEqual(2, r2.passoSequencia);
            logica.RegistrarMudanca("p2", 0);

            ResultadoAvaliacaoPuzzle r3 = logica.RegistrarMudanca("p3", 1);
            Assert.IsTrue(r3.resolvido);
            Assert.IsFalse(r3.sequenciaReiniciada);
            Assert.AreEqual(3, r3.passoSequencia);
        }

        [Test]
        public void Sequencia_ErrarReinicia_EDepoisOrdemCertaResolve()
        {
            var logica = new LogicaPuzzle(TipoCondicaoPuzzle.Sequencia, new[]
            {
                new AlvoGatilho("p1", 1),
                new AlvoGatilho("p2", 1),
                new AlvoGatilho("p3", 1),
            });

            // Acerta o primeiro passo.
            Assert.AreEqual(1, logica.RegistrarMudanca("p1", 1).passoSequencia);
            logica.RegistrarMudanca("p1", 0);

            // Erra pisando na placa 3 antes da 2: precisa reiniciar para 0.
            ResultadoAvaliacaoPuzzle erro = logica.RegistrarMudanca("p3", 1);
            Assert.IsFalse(erro.resolvido);
            Assert.IsTrue(erro.sequenciaReiniciada);
            Assert.AreEqual(0, erro.passoSequencia);
            logica.RegistrarMudanca("p3", 0);

            // Tentar continuar da placa 2 agora também falha porque reiniciou.
            ResultadoAvaliacaoPuzzle erro2 = logica.RegistrarMudanca("p2", 1);
            Assert.IsTrue(erro2.sequenciaReiniciada);
            Assert.AreEqual(0, erro2.passoSequencia);
            logica.RegistrarMudanca("p2", 0);

            // Agora faz na ordem certa do começo.
            Assert.AreEqual(1, logica.RegistrarMudanca("p1", 1).passoSequencia);
            logica.RegistrarMudanca("p1", 0);
            Assert.AreEqual(2, logica.RegistrarMudanca("p2", 1).passoSequencia);
            logica.RegistrarMudanca("p2", 0);
            Assert.IsTrue(logica.RegistrarMudanca("p3", 1).resolvido);
        }

        [Test]
        public void Sequencia_RepetirMesmoGatilhoForaDeHoraReinicia_MasValorDuplicadoIgnora()
        {
            var logica = new LogicaPuzzle(TipoCondicaoPuzzle.Sequencia, new[]
            {
                new AlvoGatilho("p1", 1),
                new AlvoGatilho("p2", 1),
            });

            Assert.AreEqual(1, logica.RegistrarMudanca("p1", 1).passoSequencia);

            // Chamada redundante com o mesmo valor 1: ignora sem reiniciar.
            ResultadoAvaliacaoPuzzle duplicado = logica.RegistrarMudanca("p1", 1);
            Assert.IsFalse(duplicado.sequenciaReiniciada);
            Assert.AreEqual(1, duplicado.passoSequencia);

            // Saiu (0) e pisou em p1 de novo quando esperava p2: erro e reinício.
            logica.RegistrarMudanca("p1", 0);
            ResultadoAvaliacaoPuzzle erro = logica.RegistrarMudanca("p1", 1);
            Assert.IsTrue(erro.sequenciaReiniciada);
            Assert.AreEqual(0, erro.passoSequencia);
        }

        [Test]
        public void Sequencia_ComGatilhoRepetidoNaRegraFunciona()
        {
            var logica = new LogicaPuzzle(TipoCondicaoPuzzle.Sequencia, new[]
            {
                new AlvoGatilho("p1", 1),
                new AlvoGatilho("p2", 1),
                new AlvoGatilho("p1", 1),
            });

            logica.RegistrarMudanca("p1", 1);
            logica.RegistrarMudanca("p1", 0);
            logica.RegistrarMudanca("p2", 1);
            logica.RegistrarMudanca("p2", 0);
            Assert.IsTrue(logica.RegistrarMudanca("p1", 1).resolvido);
        }

        [Test]
        public void Combinacao_ExigeValoresExatosInclusiveZero()
        {
            var logica = new LogicaPuzzle(TipoCondicaoPuzzle.Combinacao, new[]
            {
                new AlvoGatilho("alav1", 1),
                new AlvoGatilho("alav2", 0),
                new AlvoGatilho("alav3", 1),
            });

            // Liga todas (1, 1, 1): não resolve porque alav2 precisa ser 0.
            Assert.IsFalse(logica.RegistrarMudanca("alav1", 1).resolvido);
            Assert.IsFalse(logica.RegistrarMudanca("alav2", 1).resolvido);
            Assert.IsFalse(logica.RegistrarMudanca("alav3", 1).resolvido);

            // Desliga alav2 -> (1, 0, 1): resolve!
            Assert.IsTrue(logica.RegistrarMudanca("alav2", 0).resolvido);
        }

        [Test]
        public void Combinacao_ComSimbolosMultiEstadoExigeValoresExatos()
        {
            var logica = new LogicaPuzzle(TipoCondicaoPuzzle.Combinacao, new[]
            {
                new AlvoGatilho("simbolo_1", 2),
                new AlvoGatilho("simbolo_2", 0),
                new AlvoGatilho("simbolo_3", 3),
            });

            Assert.IsFalse(logica.RegistrarMudanca("simbolo_1", 1).resolvido);
            Assert.IsFalse(logica.RegistrarMudanca("simbolo_1", 2).resolvido);
            Assert.IsFalse(logica.RegistrarMudanca("simbolo_3", 2).resolvido);
            Assert.IsTrue(logica.RegistrarMudanca("simbolo_3", 3).resolvido);
        }

        [Test]
        public void AlvosVazios_NuncaResolve()
        {
            var logica = new LogicaPuzzle(TipoCondicaoPuzzle.Todas, Array.Empty<AlvoGatilho>());
            Assert.IsFalse(logica.RegistrarMudanca("a", 1).resolvido);
            Assert.IsFalse(logica.AvaliarEstadoAtual());
        }

        [Test]
        public void PersistirPuzzle_SalvaECarregaSemDuplicar_EPassaNoSaveV3()
        {
            string pasta = Path.Combine(Path.GetTempPath(), "jogo-testes-puzzles-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(pasta);
            try
            {
                var estado = new EstadoJogo();
                estado.jangada.celulas.Add(new CelulaJangada(0, 0, "fundacao"));

                DadosIlhaTematica ilha = PersistirPuzzle.ObterOuCriarIlha(estado, "teste");
                Assert.AreSame(ilha, PersistirPuzzle.ObterOuCriarIlha(estado, "teste"));
                Assert.AreEqual(1, estado.ilhas.Count);

                // Gatilhos atualizam sem duplicar.
                PersistirPuzzle.DefinirValorGatilho(ilha, "teste/alavancas/alavanca_1", 1);
                PersistirPuzzle.DefinirValorGatilho(ilha, "teste/alavancas/alavanca_1", 2);
                Assert.AreEqual(1, ilha.gatilhos.Count);
                Assert.IsTrue(PersistirPuzzle.TentarObterValorGatilho(ilha, "teste/alavancas/alavanca_1", out int v));
                Assert.AreEqual(2, v);

                // Puzzle resolvido e colecionável sem duplicar.
                Assert.IsTrue(PersistirPuzzle.MarcarPuzzleResolvido(ilha, "teste/alavancas"));
                Assert.IsFalse(PersistirPuzzle.MarcarPuzzleResolvido(ilha, "teste/alavancas"));
                Assert.IsTrue(PersistirPuzzle.RegistrarColecionavel(ilha, "teste/colecionavel_pista_1"));
                Assert.IsFalse(PersistirPuzzle.RegistrarColecionavel(ilha, "teste/colecionavel_pista_1"));
                Assert.IsTrue(PersistirPuzzle.AprenderReceita(estado, "tocha"));
                Assert.IsFalse(PersistirPuzzle.AprenderReceita(estado, "tocha"));

                // Ida e volta real no ArmazemSave (v3).
                var armazem = new ArmazemSave(pasta);
                Assert.IsNull(armazem.Salvar(1, estado));
                EstadoJogo carregado = armazem.Carregar(1).estado;

                DadosIlhaTematica ilhaCarregada = PersistirPuzzle.ObterIlha(carregado, "teste");
                Assert.IsNotNull(ilhaCarregada);
                Assert.IsTrue(PersistirPuzzle.PuzzleResolvido(ilhaCarregada, "teste/alavancas"));
                Assert.IsTrue(PersistirPuzzle.ColecionavelColetado(ilhaCarregada, "teste/colecionavel_pista_1"));
                Assert.IsTrue(PersistirPuzzle.TentarObterValorGatilho(ilhaCarregada, "teste/alavancas/alavanca_1", out int vCarregado));
                Assert.AreEqual(2, vCarregado);
                CollectionAssert.Contains(carregado.receitasConhecidas, "tocha");
            }
            finally
            {
                if (Directory.Exists(pasta)) Directory.Delete(pasta, true);
            }
        }

        [Test]
        public void Sequencia_SalvarNoMeioRecarregarECompletar_PassaNoSaveV3()
        {
            string pasta = Path.Combine(Path.GetTempPath(), "jogo-testes-puzzles-seq-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(pasta);
            try
            {
                const string idIlha = "savana";
                const string idPuzzle = "savana/totens";
                var alvos = new[]
                {
                    new AlvoGatilho("savana/totens/sol", 1),
                    new AlvoGatilho("savana/totens/lua", 1),
                    new AlvoGatilho("savana/totens/onda", 1),
                };

                var estado = new EstadoJogo();
                estado.jangada.celulas.Add(new CelulaJangada(0, 0, "fundacao"));
                DadosIlhaTematica ilha = PersistirPuzzle.ObterOuCriarIlha(estado, idIlha);

                // 1. Avança 2 passos da sequência (Sol e Lua encaixados) e grava gatilhos + passo.
                var logicaAntes = new LogicaPuzzle(TipoCondicaoPuzzle.Sequencia, alvos);
                PersistirPuzzle.DefinirValorGatilho(ilha, "savana/totens/sol", 1);
                ResultadoAvaliacaoPuzzle r1 = logicaAntes.RegistrarMudanca("savana/totens/sol", 1);
                PersistirPuzzle.DefinirPassoSequencia(ilha, idPuzzle, logicaAntes.PassoSequencia);
                Assert.IsFalse(r1.resolvido);
                Assert.AreEqual(1, r1.passoSequencia);

                PersistirPuzzle.DefinirValorGatilho(ilha, "savana/totens/lua", 1);
                ResultadoAvaliacaoPuzzle r2 = logicaAntes.RegistrarMudanca("savana/totens/lua", 1);
                PersistirPuzzle.DefinirPassoSequencia(ilha, idPuzzle, logicaAntes.PassoSequencia);
                Assert.IsFalse(r2.resolvido);
                Assert.AreEqual(2, r2.passoSequencia);

                // Também simula um puzzle de placas físicas cujo progresso está no passo 2 mesmo com placas em 0.
                const string idPlacas = "teste/placas";
                PersistirPuzzle.DefinirValorGatilho(ilha, "teste/placas/p1", 0);
                PersistirPuzzle.DefinirValorGatilho(ilha, "teste/placas/p2", 0);
                PersistirPuzzle.DefinirPassoSequencia(ilha, idPlacas, 2);

                // 2. Salva em disco e recarrega (ArmazemSave v3).
                var armazem = new ArmazemSave(pasta);
                Assert.IsNull(armazem.Salvar(1, estado));
                EstadoJogo carregado = armazem.Carregar(1).estado;
                DadosIlhaTematica ilhaCarregada = PersistirPuzzle.ObterIlha(carregado, idIlha);
                Assert.IsNotNull(ilhaCarregada);

                // 3. Recria a lógica da cena, restaura gatilhos + progresso e completa no 3º passo (Onda).
                var logicaDepois = new LogicaPuzzle(TipoCondicaoPuzzle.Sequencia, alvos);
                logicaDepois.CarregarEstados(ilhaCarregada.gatilhos);
                PersistirPuzzle.RestaurarProgressoSequencia(logicaDepois, ilhaCarregada, idPuzzle);

                Assert.IsFalse(logicaDepois.Resolvido);
                Assert.AreEqual(2, logicaDepois.PassoSequencia);
                Assert.AreEqual(1, logicaDepois.ObterValor("savana/totens/sol"));
                Assert.AreEqual(1, logicaDepois.ObterValor("savana/totens/lua"));
                Assert.AreEqual(0, logicaDepois.ObterValor("savana/totens/onda"));

                ResultadoAvaliacaoPuzzle r3 = logicaDepois.RegistrarMudanca("savana/totens/onda", 1);
                Assert.IsTrue(r3.resolvido);
                Assert.IsFalse(r3.sequenciaReiniciada);
                Assert.AreEqual(3, r3.passoSequencia);

                // 4. Confere que o puzzle de placas físicas também retomou no passo 2 e completa na placa 3.
                var placasDepois = new LogicaPuzzle(TipoCondicaoPuzzle.Sequencia, new[]
                {
                    new AlvoGatilho("teste/placas/p1", 1),
                    new AlvoGatilho("teste/placas/p2", 1),
                    new AlvoGatilho("teste/placas/p3", 1),
                });
                placasDepois.CarregarEstados(ilhaCarregada.gatilhos);
                PersistirPuzzle.RestaurarProgressoSequencia(placasDepois, ilhaCarregada, idPlacas);
                Assert.AreEqual(2, placasDepois.PassoSequencia);
                Assert.IsTrue(placasDepois.RegistrarMudanca("teste/placas/p3", 1).resolvido);
            }
            finally
            {
                if (Directory.Exists(pasta)) Directory.Delete(pasta, true);
            }
        }

        [Test]
        public void Sequencia_SaveAntigoSemChaveSequencia_ReconstroiPassoPelosGatilhosECompleta()
        {
            var alvos = new[]
            {
                new AlvoGatilho("savana/totens/sol", 1),
                new AlvoGatilho("savana/totens/lua", 1),
                new AlvoGatilho("savana/totens/onda", 1),
            };

            // Save antigo: gravou apenas os gatilhos já encaixados, sem "savana/totens/__sequencia".
            var estado = new EstadoJogo();
            DadosIlhaTematica ilha = PersistirPuzzle.ObterOuCriarIlha(estado, "savana");
            PersistirPuzzle.DefinirValorGatilho(ilha, "savana/totens/sol", 1);
            PersistirPuzzle.DefinirValorGatilho(ilha, "savana/totens/lua", 1);

            var logica = new LogicaPuzzle(TipoCondicaoPuzzle.Sequencia, alvos);
            logica.CarregarEstados(ilha.gatilhos);
            PersistirPuzzle.RestaurarProgressoSequencia(logica, ilha, "savana/totens");

            Assert.IsFalse(logica.Resolvido);
            Assert.AreEqual(2, logica.PassoSequencia);

            ResultadoAvaliacaoPuzzle final = logica.RegistrarMudanca("savana/totens/onda", 1);
            Assert.IsTrue(final.resolvido);
            Assert.IsFalse(final.sequenciaReiniciada);
            Assert.AreEqual(3, final.passoSequencia);

            // Segurança contra passo fora dos limites (nunca estoura índice em saves corrompidos).
            var logicaLimite = new LogicaPuzzle(TipoCondicaoPuzzle.Sequencia, alvos);
            logicaLimite.RestaurarPassoSequencia(99);
            Assert.AreEqual(2, logicaLimite.PassoSequencia);
            logicaLimite.RestaurarPassoSequencia(-5);
            Assert.AreEqual(0, logicaLimite.PassoSequencia);
        }
    }
}
