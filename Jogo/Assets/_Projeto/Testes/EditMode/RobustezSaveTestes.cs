using System;
using System.IO;
using Jogo.Core;
using Jogo.Sobrevivencia;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>
    /// M4-02: arquivos JSON reais, sem cena nem save do jogador. Compara todo o estado serializado.
    /// Avião em voo e fôlego não existem no EstadoJogo: esses limites não são uma prova de restauração da cena.
    /// </summary>

    public class RobustezSaveTestes
    {
        private string pasta;
        private ArmazemSave armazem;

        [SetUp]
        public void Preparar()
        {
            pasta = Path.Combine(Path.GetTempPath(), "jogo-robustez-save-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(pasta);
            armazem = new ArmazemSave(pasta);
            PausaJogo.EncerrarPartida();
        }

        [TearDown]
        public void Limpar()
        {
            PausaJogo.EncerrarPartida();
            if (Directory.Exists(pasta)) Directory.Delete(pasta, true);
        }

        private static EstadoJogo CriarEstado()
        {
            var estado = new EstadoJogo
            {
                plataformaJogador = "jangada", vida = 57.25f, fome = 31.5f, sede = 18.75f,
                tempoDeJogo = 1234567.125d, tempoOndas = 23.5f, horaDoDia = 0.875f,
                origemMundoX = 987654321.125d, origemMundoZ = -123456789.25d,
                posicaoJangada = new Vector3(30.5f, 0.25f, -71.75f), rumoJangada = 75f,
                posicaoJogadorLocal = new Vector3(0.25f, 0.5f, -0.75f),
                posicaoJogadorMundo = new Vector3(30.75f, 0.75f, -72.5f), olharJogador = 123.5f,
                proximoAtaqueTubarao = 1234667.375d, tubaraoRenasceEm = -1d,
                itensColetados = 71, ataquesRepelidos = 9
            };
            estado.jangada.celulas.Add(new CelulaJangada(0, 0, "fundacao") { vida = 63.5f });
            estado.jangada.celulas.Add(new CelulaJangada(1, 0, "fundacao"));
            estado.jangada.pecas.Add(new PecaConstruida(TiposPeca.MeiaParede, 1, 0, 0, 1) { id = estado.jangada.NovoId() });
            estado.jangada.pecas.Add(new PecaConstruida(TiposPeca.Escada, 0, 1, 0, 0, 3) { id = estado.jangada.NovoId(), cor = 2 });
            estado.jangada.decoracoes.Add(new DecoracaoLivre { id = estado.jangada.NovoId(), tipo = "barril", andar = 1, x = 0.25f, z = -1.5f, giro = 45f });
            estado.mochila.Add(new EspacoItem("lanca", 1, 0.4f));
            estado.mochila.Add(default);
            estado.bolsaChave.Add(new PilhaItem("pedra_lua", 2));
            estado.sobras.Add(new PilhaItem("pedra", 4));
            var rede = new DadosEstacao(0, 0, "rede");
            rede.guardado.Add(new PilhaItem("tabua", 3));
            estado.jangada.estacoes.Add(rede);
            estado.inventario.Add(new PilhaItem("tabua", 17));
            estado.inventario.Add(new PilhaItem("corda", 5));
            estado.progressao.nivel = 11;
            estado.progressao.xp = 321;
            estado.progressao.inicioJanelaXP = 1234500.125d;
            estado.progressao.desbloqueios.Add("piratas_tier2");
            estado.progressao.receitasPremiadas.Add("corda");
            estado.progressao.xpNaJanela.Add(new ContadorXP { fonte = "gancho", xp = 13 });
            estado.receitasConhecidas.Add("farol");
            estado.coletadosNaIlha.Add("arvore_1");
            estado.equipamento.maoAtual = "espada";
            estado.equipamento.roupa = "roupa_termica";
            estado.equipamento.pes = "nadadeiras";
            return estado;
        }

        private EstadoJogo IdaEVolta(EstadoJogo original)
        {
            string esperado = JsonUtility.ToJson(original);
            Assert.IsNull(armazem.Salvar(1, original), "a gravação deve concluir sem erro");
            // Outra instância lê do disco, sem reutilizar a referência original.
            ResultadoCarregar resultado = new ArmazemSave(pasta).Carregar(1);
            Assert.AreEqual(SituacaoSave.Ok, resultado.situacao);
            Assert.IsTrue(resultado.podeSalvar);
            Assert.IsNotNull(resultado.estado);
            Assert.AreNotSame(original, resultado.estado);
            Assert.AreEqual(esperado, JsonUtility.ToJson(resultado.estado),
                "todos os campos persistidos, inventário e progresso devem voltar idênticos");
            return resultado.estado;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NavioAtivo_PreservaTripulacaoSaqueTempoEJogador(bool jogadorNoNavio)
        {
            EstadoJogo estado = CriarEstado();
            estado.encontros.temNavioAtivo = true;
            estado.encontros.navio = new DadosNavio
            {
                tier = 2, estado = jogadorNoNavio ? "Abordavel" : "Combate",
                x = 987654350.375d, z = -123456800.875d, rumo = 47.5f, tempoRestante = 83.625d
            };
            estado.encontros.navio.atiradoresVivos.AddRange(new[] { false, true });
            estado.encontros.navio.bausSaqueados.AddRange(new[] { "bau_1", "bau_3" });
            estado.encontros.navio.vidaPontosFracos.AddRange(new[] { 0f, 37.5f, 100f });
            if (jogadorNoNavio)
            {
                estado.plataformaJogador = "navio";
                estado.jogadorNaJangada = false;
                estado.posicaoJogadorLocal = new Vector3(-2.25f, 1.75f, 4.5f);
            }

            EstadoJogo salvo = IdaEVolta(estado);
            CollectionAssert.AreEqual(new[] { false, true }, salvo.encontros.navio.atiradoresVivos);
            CollectionAssert.AreEqual(new[] { "bau_1", "bau_3" }, salvo.encontros.navio.bausSaqueados);
            Assert.AreEqual(83.625d, salvo.encontros.navio.tempoRestante);
            Assert.AreEqual(estado.plataformaJogador, salvo.plataformaJogador);
            Assert.AreEqual(estado.posicaoJogadorLocal, salvo.posicaoJogadorLocal);
        }

        [Test]
        public void Mergulho_PreservaPosicaoVidaEInventario_FolegoNaoFazParteDoSave()
        {
            EstadoJogo estado = CriarEstado();
            estado.jogadorNaJangada = false;
            estado.plataformaJogador = "mundo";
            estado.posicaoJogadorMundo = new Vector3(54.25f, -9.5f, -12.75f);
            estado.inventario.Add(new PilhaItem("tanque_oxigenio", 1));
            LogicaOxigenio folego = LogicaOxigenio.Cheio(true);
            folego.Atualizar(23.5f, true, true);
            Assert.Less(folego.Atual, folego.Maximo);

            EstadoJogo salvo = IdaEVolta(estado);
            Assert.AreEqual(estado.posicaoJogadorMundo, salvo.posicaoJogadorMundo);
            // JogadorControle mantém LogicaOxigenio só na memória e começa cheio numa cena nova.
            // Retomar o mesmo processo conserva o ar parcial; reabrir o jogo NÃO restaura esse valor.
            StringAssert.DoesNotContain("\"oxigenio\"", File.ReadAllText(armazem.Caminho(1)));
            StringAssert.DoesNotContain("\"folego\"", File.ReadAllText(armazem.Caminho(1)));
        }

        [Test]
        public void Aviao_PreservaAgendaDosEncontros_VooAtivoNaoFazParteDoSave()
        {
            EstadoJogo estado = CriarEstado();
            // Durante o voo, o diretor já agendou o próximo avião. Não há DadosAviao nem flag de voo ativo.
            // Este teste cobre o que existe no JSON; posição, rota e janela do voo precisam de campos novos.
            estado.encontros.proximoAviaoEm = 917.625d;
            estado.encontros.proximoPirataEm = 431.375d;
            EstadoJogo salvo = IdaEVolta(estado);
            Assert.AreEqual(917.625d, salvo.encontros.proximoAviaoEm);
            Assert.AreEqual(431.375d, salvo.encontros.proximoPirataEm);
        }

        [Test]
        public void DropAtivo_PreservaLootRestantePosicaoTierETempo()
        {
            EstadoJogo estado = CriarEstado();
            estado.encontros.temDropAtivo = true;
            estado.encontros.proximoAviaoEm = 802.125d;
            estado.encontros.drop = new DadosDrop
            {
                tier = 3, x = 987654380.125d, z = -123456820.375d, tempoRestante = 127.875d
            };
            estado.encontros.drop.lootRestante.Add(new PilhaItem("kit_reviver", 2));
            estado.encontros.drop.lootRestante.Add(new PilhaItem("peca_motor", 1));
            EstadoJogo salvo = IdaEVolta(estado);
            Assert.IsTrue(salvo.encontros.temDropAtivo);
            CollectionAssert.AreEqual(estado.encontros.drop.lootRestante, salvo.encontros.drop.lootRestante);
        }

        [Test]
        public void PuzzleParcial_PreservaOrdemDosGatilhosEPassoDaSequencia()
        {
            EstadoJogo estado = CriarEstado();
            var ilha = new DadosIlhaTematica
            {
                id = "savana", bioma = "savana", visitada = true, x = 987654200.5d, z = -123456700.25d
            };
            ilha.coletados.Add("arvore_2");
            ilha.colecionaveis.Add("pagina_1");
            ilha.puzzlesResolvidos.Add("savana/porta");
            ilha.gatilhos.Add(new ValorGatilho { id = "savana/totens/pedra_2", valor = 1 });
            ilha.gatilhos.Add(new ValorGatilho { id = "savana/totens/pedra_1", valor = 1 });
            ilha.gatilhos.Add(new ValorGatilho { id = "savana/totens/__sequencia", valor = 2 });
            estado.ilhas.Add(ilha);
            EstadoJogo salvo = IdaEVolta(estado);
            CollectionAssert.AreEqual(ilha.gatilhos, salvo.ilhas[0].gatilhos);
            CollectionAssert.DoesNotContain(salvo.ilhas[0].puzzlesResolvidos, "savana/totens");
        }

        [TestCase("FarolLigado", false, false)]
        [TestCase("Passagem", false, false)]
        [TestCase("Resgate", false, false)]
        [TestCase("Concluido", true, false)]
        [TestCase("Concluido", true, true)]
        public void Final_PreservaEtapaConclusaoTelaVistaEFarol(string etapa, bool concluido, bool telaVista)
        {
            EstadoJogo estado = CriarEstado();
            estado.final = new DadosFinal { etapa = etapa, concluido = concluido, telaVista = telaVista };
            estado.jangada.estacoes.Add(new DadosEstacao(1, 0, "farol") { ativa = true });
            EstadoJogo salvo = IdaEVolta(estado);
            Assert.AreEqual(etapa, salvo.final.etapa);
            Assert.AreEqual(concluido, salvo.final.concluido);
            Assert.AreEqual(telaVista, salvo.final.telaVista);
            Assert.IsTrue(salvo.jangada.estacoes[1].ativa);
            // O armazenamento preserva a etapa. DiretorFinal reinicia Passagem/Resgate em FarolLigado.
        }

        [TestCase(true, "jangada")]
        [TestCase(false, "mundo")]
        public void MigracaoV2ParaV3_PreservaDadosAntigosEAceitaNovoSave(bool naJangada, string plataforma)
        {
            // JSON v2 sem os blocos da expansão, como nos testes existentes de migração.
            string json = @"{""versao"":2,""tempoDeJogo"":1234.5,""vida"":77.25,""fome"":42.5,""sede"":19.75,
                ""jogadorNaJangada"":$naJangada$,""posicaoJogadorLocal"":{""x"":1.25,""y"":0.5,""z"":-2.75},
                ""posicaoJogadorMundo"":{""x"":81.5,""y"":-7.25,""z"":30.75},
                ""proximoAtaqueTubarao"":1300.5,""tubaraoRenasceEm"":-1,
                ""inventario"":[{""id"":""tabua"",""quantidade"":9},{""id"":""corda"",""quantidade"":3}],
                ""jangada"":{""celulas"":[{""x"":0,""z"":0,""tipo"":""fundacao"",""vida"":63.5}]}}";
            json = json.Replace("$naJangada$", naJangada ? "true" : "false");
            File.WriteAllText(armazem.Caminho(1), json);
            ResultadoCarregar resultado = armazem.Carregar(1);
            Assert.AreEqual(SituacaoSave.Ok, resultado.situacao);
            Assert.IsTrue(resultado.podeSalvar);
            EstadoJogo estado = resultado.estado;
            Assert.IsNotNull(estado);
            Assert.AreEqual(ArmazemSave.VersaoAtual, estado.versao);
            Assert.AreEqual(plataforma, estado.plataformaJogador);
            Assert.AreEqual(naJangada, estado.jogadorNaJangada);
            Assert.AreEqual(new Vector3(1.25f, 0.5f, -2.75f), estado.posicaoJogadorLocal);
            Assert.AreEqual(new Vector3(81.5f, -7.25f, 30.75f), estado.posicaoJogadorMundo);
            Assert.AreEqual(77.25f, estado.vida);
            Assert.AreEqual(42.5f, estado.fome);
            Assert.AreEqual(19.75f, estado.sede);
            Assert.AreEqual(1234.5d, estado.tempoDeJogo);
            Assert.AreEqual(1300.5d, estado.proximoAtaqueTubarao);
            Assert.AreEqual(-1d, estado.tubaraoRenasceEm);
            CollectionAssert.AreEqual(new[] { new PilhaItem("tabua", 9), new PilhaItem("corda", 3) }, estado.inventario);
            Assert.AreEqual(63.5f, estado.jangada.celulas[0].vida);
            Assert.AreEqual(1, estado.progressao.nivel);
            Assert.IsFalse(estado.encontros.temNavioAtivo);
            Assert.IsFalse(estado.encontros.temDropAtivo);
            Assert.IsFalse(estado.final.concluido);
            Assert.IsFalse(estado.final.telaVista);
            IdaEVolta(estado);
        }

        [Test]
        public void ListasNulasNoJson_SaoPreenchidasSemApagarOsOutrosCampos()
        {
            const string json = @"{""versao"":3,""plataformaJogador"":""navio"",""vida"":41.25,
                ""jangada"":{""celulas"":[{""x"":0,""z"":0,""tipo"":""fundacao""}],
                    ""paredes"":null,""estacoes"":[{""tipo"":""rede"",""guardado"":null}]},
                ""inventario"":null,""coletadosNaIlha"":null,""receitasConhecidas"":null,
                ""progressao"":{""nivel"":11,""xp"":71,""desbloqueios"":null,""receitasPremiadas"":null,""xpNaJanela"":null},
                ""ilhas"":[{""id"":""savana"",""coletados"":null,""puzzlesResolvidos"":null,""gatilhos"":null,""colecionaveis"":null}],
                ""encontros"":{""temNavioAtivo"":true,""temDropAtivo"":true,
                    ""navio"":{""tier"":2,""tempoRestante"":71.5,""vidaPontosFracos"":null,""bausSaqueados"":null,""atiradoresVivos"":null},
                    ""drop"":{""tier"":3,""tempoRestante"":91.25,""lootRestante"":null}}}";
            File.WriteAllText(armazem.Caminho(1), json);
            ResultadoCarregar resultado = armazem.Carregar(1);
            Assert.AreEqual(SituacaoSave.Ok, resultado.situacao);
            EstadoJogo estado = resultado.estado;
            Assert.IsNotNull(estado);
            Assert.IsNotNull(estado.inventario);
            Assert.IsNotNull(estado.coletadosNaIlha);
            Assert.IsNotNull(estado.receitasConhecidas);
            Assert.IsNotNull(estado.jangada.paredes);
            Assert.IsNotNull(estado.jangada.estacoes[0].guardado);
            Assert.IsNotNull(estado.jangada.estacoes[0].bau);
            Assert.IsNotNull(estado.jangada.pecas);
            Assert.IsNotNull(estado.mochila);
            Assert.IsNotNull(estado.progressao.desbloqueios);
            Assert.IsNotNull(estado.progressao.receitasPremiadas);
            Assert.IsNotNull(estado.progressao.xpNaJanela);
            Assert.IsNotNull(estado.ilhas[0].coletados);
            Assert.IsNotNull(estado.ilhas[0].puzzlesResolvidos);
            Assert.IsNotNull(estado.ilhas[0].gatilhos);
            Assert.IsNotNull(estado.ilhas[0].colecionaveis);
            Assert.IsNotNull(estado.encontros.navio.vidaPontosFracos);
            Assert.IsNotNull(estado.encontros.navio.bausSaqueados);
            Assert.IsNotNull(estado.encontros.navio.atiradoresVivos);
            Assert.IsNotNull(estado.encontros.drop.lootRestante);
            Assert.AreEqual(41.25f, estado.vida);
            Assert.AreEqual("navio", estado.plataformaJogador);
            Assert.AreEqual(11, estado.progressao.nivel);
            Assert.AreEqual(71, estado.progressao.xp);
            Assert.IsTrue(estado.encontros.temNavioAtivo);
            Assert.IsTrue(estado.encontros.temDropAtivo);
            Assert.AreEqual(71.5d, estado.encontros.navio.tempoRestante);
            Assert.AreEqual(91.25d, estado.encontros.drop.tempoRestante);
            IdaEVolta(estado);
        }

        [Test]
        public void BlocosEListasRaizNulosNoJson_PermitemCarregarESalvar()
        {
            const string json = @"{""versao"":3,""jangada"":{""celulas"":[{""tipo"":""fundacao""}],
                ""estacoes"":null,""paredes"":null},""ilhas"":null,""progressao"":null,
                ""encontros"":null,""equipamento"":null,""final"":null}";
            File.WriteAllText(armazem.Caminho(1), json);
            ResultadoCarregar resultado = armazem.Carregar(1);
            Assert.AreEqual(SituacaoSave.Ok, resultado.situacao);
            EstadoJogo estado = resultado.estado;
            Assert.IsNotNull(estado);
            Assert.IsNotNull(estado.jangada.estacoes);
            Assert.IsNotNull(estado.jangada.paredes);
            Assert.IsNotNull(estado.ilhas);
            Assert.IsNotNull(estado.progressao);
            Assert.IsNotNull(estado.encontros);
            Assert.IsNotNull(estado.encontros.navio);
            Assert.IsNotNull(estado.encontros.drop);
            Assert.IsNotNull(estado.equipamento);
            Assert.IsNotNull(estado.final);
            IdaEVolta(estado);
        }

        [Test]
        public void FundacoesNulas_ContinuamSendoSaveInvalido()
        {
            File.WriteAllText(armazem.Caminho(1), "{\"versao\":3,\"jangada\":{\"celulas\":null}}");
            ResultadoCarregar resultado = armazem.Carregar(1);
            Assert.AreEqual(SituacaoSave.Corrompido, resultado.situacao);
            Assert.IsNull(resultado.estado, "não deve inventar fundações para aceitar um save inválido");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void SegundoPlano_CallbacksEmQualquerOrdem_SinalizamUmaEntradaEMantemPausa(bool focoPrimeiro)
        {
            bool entrou = focoPrimeiro ? PausaJogo.DefinirFoco(false) : PausaJogo.DefinirSuspensao(true);
            Assert.IsTrue(entrou);
            bool repetiu = focoPrimeiro ? PausaJogo.DefinirSuspensao(true) : PausaJogo.DefinirFoco(false);
            Assert.IsFalse(repetiu, "os dois callbacks da mesma saída não devem disparar dois saves");
            PausaJogo.Definir(false); // a HUD ainda não mostrou o menu
            Assert.IsTrue(PausaJogo.Pausado);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsFalse(PausaJogo.MenuRetomadaPendente);

            if (focoPrimeiro) PausaJogo.DefinirFoco(true);
            else PausaJogo.DefinirSuspensao(false);
            PausaJogo.ConfirmarMenuRetomada(); // não libera enquanto falta o outro callback
            Assert.IsTrue(PausaJogo.EmSegundoPlano);
            Assert.IsFalse(PausaJogo.MenuRetomadaPendente);
            if (focoPrimeiro) PausaJogo.DefinirSuspensao(false);
            else PausaJogo.DefinirFoco(true);
            Assert.IsTrue(PausaJogo.MenuRetomadaPendente);
            PausaJogo.Definir(false);
            Assert.AreEqual(0f, Time.timeScale, "voltar ao app não equivale a escolher continuar");
            PausaJogo.ConfirmarMenuRetomada();
            Assert.IsFalse(PausaJogo.MenuRetomadaPendente);
            Assert.IsTrue(PausaJogo.Pausado, "mostrar o menu ainda deixa o jogo pausado");
            PausaJogo.Definir(false); // jogador escolheu continuar no menu
            Assert.IsFalse(PausaJogo.Pausado);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void SegundoPlano_CallbackIsolado_ExigeMenuNaVolta(bool soFoco)
        {
            Assert.IsTrue(soFoco ? PausaJogo.DefinirFoco(false) : PausaJogo.DefinirSuspensao(true));
            Assert.IsFalse(soFoco ? PausaJogo.DefinirFoco(false) : PausaJogo.DefinirSuspensao(true));
            if (soFoco) PausaJogo.DefinirFoco(true);
            else PausaJogo.DefinirSuspensao(false);
            Assert.IsTrue(PausaJogo.MenuRetomadaPendente);
            Assert.IsTrue(PausaJogo.Pausado);
            Assert.AreEqual(0f, Time.timeScale);
        }
    }
}
