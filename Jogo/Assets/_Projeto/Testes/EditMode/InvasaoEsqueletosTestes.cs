using System;
using Jogo.Core;
using Jogo.Qualidade;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>
    /// Testes da lógica pura da invasão de esqueletos (V2-04):
    /// estados do esqueleto, aviso antes do golpe, alvo mais perto (1..4),
    /// 4 fases da invasão em ordem sem pular, interrupções, save/restore,
    /// consistência 30 vs 60 fps, dt inválido/enorme e 0 alocação por quadro.
    /// </summary>
    public class InvasaoEsqueletosTestes
    {
        private static ContextoEsqueleto CriarContexto(
            CandidatoJogador[] jogadores,
            int qtdJogadores,
            bool temCaminho,
            Vector3 proximoPonto,
            bool bloqueadoPorPeca = false,
            int idPeca = -1,
            Vector3 posPeca = default,
            bool pecaExiste = false)
        {
            return new ContextoEsqueleto
            {
                jogadores = jogadores,
                quantidadeJogadores = qtdJogadores,
                temCaminho = temCaminho,
                proximoPonto = proximoPonto,
                bloqueadoPorPeca = bloqueadoPorPeca,
                idPecaBloqueio = idPeca,
                posicaoPecaBloqueio = posPeca,
                pecaAindaExiste = pecaExiste,
            };
        }

        // ---------- Esqueleto: escolha de alvo entre 1 e 4 jogadores ----------

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void Esqueleto_EscolheJogadorVivoMaisPertoEntreUmEQuatro(int quantidade)
        {
            var jogadores = new CandidatoJogador[4];
            for (int i = 0; i < quantidade; i++)
                jogadores[i] = new CandidatoJogador(i, new Vector3((quantidade - i) * 3f, 0f, 0f), true, true);

            bool achou = LogicaEsqueleto.EscolherAlvoMaisPerto(Vector3.zero, jogadores, quantidade, 50f, out CandidatoJogador escolhido);
            Assert.IsTrue(achou);
            Assert.AreEqual(quantidade - 1, escolhido.idJogador);
        }

        [Test]
        public void Esqueleto_BarraJogadoresCaidosInativosForaAlcanceENaN()
        {
            var jogadores = new[]
            {
                new CandidatoJogador(0, new Vector3(1f, 0f, 0f), ativo: true, vivo: false),   // caido
                new CandidatoJogador(1, new Vector3(1.5f, 0f, 0f), ativo: false, vivo: true), // inativo
                new CandidatoJogador(2, new Vector3(float.NaN, 0f, 0f), ativo: true, vivo: true),
                new CandidatoJogador(3, new Vector3(12f, 0f, 0f), ativo: true, vivo: true),   // valido, mas longe se alcance=5
            };

            Assert.IsFalse(LogicaEsqueleto.EscolherAlvoMaisPerto(Vector3.zero, jogadores, 4, 5f, out _));
            Assert.IsTrue(LogicaEsqueleto.EscolherAlvoMaisPerto(Vector3.zero, jogadores, 4, 20f, out CandidatoJogador alvo));
            Assert.AreEqual(3, alvo.idJogador);

            // Se todos caírem durante combate, esqueleto para e cancela golpe.
            ConfigEsqueleto cfg = ConfigEsqueleto.Guerreiro;
            var esq = new LogicaEsqueleto(1, Vector3.zero, in cfg);
            jogadores[3].posicao = new Vector3(1f, 0f, 0f);
            ContextoEsqueleto ctx = CriarContexto(jogadores, 4, true, jogadores[3].posicao);
            ResultadoPassoEsqueleto p1 = esq.Avancar(0.1f, in ctx, in cfg);
            Assert.AreEqual(EstadoEsqueleto.AtacarJogador, p1.estadoAtual);

            jogadores[3].vivo = false;
            ResultadoPassoEsqueleto p2 = esq.Avancar(0.1f, in ctx, in cfg);
            Assert.AreEqual(EstadoEsqueleto.Parado, p2.estadoAtual);
            Assert.AreEqual(SubfaseAtaqueEsqueleto.Nenhuma, p2.subfaseAtaque);
            Assert.IsFalse(p2.golpeNoJogador);
        }

        // ---------- Esqueleto: estados, aviso antes do golpe, peça bloqueando, atordoamento e morte ----------

        [Test]
        public void Esqueleto_AvisoAntesDoGolpe_EsquivaBarraDano()
        {
            ConfigEsqueleto cfg = ConfigEsqueleto.Guerreiro;
            cfg.tempoAvisoGolpe = 0.6f;
            cfg.tempoRecuperacaoGolpe = 0.5f;
            cfg.alcanceAtaqueJogador = 1.8f;
            cfg.alcanceImpactoJogador = 2.1f;

            var jogadores = new[] { new CandidatoJogador(0, new Vector3(1.5f, 0f, 0f), true, true) };
            ContextoEsqueleto ctx = CriarContexto(jogadores, 1, true, jogadores[0].posicao);

            // Caso que vale: jogador fica no alcance após o aviso e toma o golpe.
            var esqAcerto = new LogicaEsqueleto(1, Vector3.zero, in cfg);
            ResultadoPassoEsqueleto inicio = esqAcerto.Avancar(0.1f, in ctx, in cfg);
            Assert.AreEqual(EstadoEsqueleto.AtacarJogador, inicio.estadoAtual);
            Assert.AreEqual(SubfaseAtaqueEsqueleto.Avisando, inicio.subfaseAtaque);
            Assert.IsTrue(inicio.iniciouAviso);
            Assert.IsFalse(inicio.golpeNoJogador, "Nao pode aplicar dano antes do aviso terminar");

            ResultadoPassoEsqueleto meio = esqAcerto.Avancar(0.4f, in ctx, in cfg);
            Assert.AreEqual(SubfaseAtaqueEsqueleto.Avisando, meio.subfaseAtaque);
            Assert.IsFalse(meio.golpeNoJogador);
            Assert.Greater(meio.progressoAviso, 0.7f);

            ResultadoPassoEsqueleto golpe = esqAcerto.Avancar(0.15f, in ctx, in cfg);
            Assert.IsTrue(golpe.golpeNoJogador);
            Assert.AreEqual(0, golpe.idJogadorGolpeado);
            Assert.AreEqual(cfg.danoJogador, golpe.danoGolpe, 1e-4f);
            Assert.AreEqual(SubfaseAtaqueEsqueleto.Recuperando, golpe.subfaseAtaque);

            // Caso que barra: jogador esquiva para fora de alcanceImpactoJogador antes do fim do aviso.
            var esqEsquiva = new LogicaEsqueleto(2, Vector3.zero, in cfg);
            esqEsquiva.Avancar(0.3f, in ctx, in cfg);
            jogadores[0].posicao = new Vector3(4.0f, 0f, 0f);
            ctx = CriarContexto(jogadores, 1, true, jogadores[0].posicao);
            ResultadoPassoEsqueleto errou = esqEsquiva.Avancar(0.4f, in ctx, in cfg);
            Assert.IsFalse(errou.golpeNoJogador, "Esquiva durante o aviso deve impedir o dano");
            Assert.AreEqual(SubfaseAtaqueEsqueleto.Recuperando, errou.subfaseAtaque);
        }

        [Test]
        public void Esqueleto_AtacaPecaQueBloqueiaERetomaQuandoPecaCai()
        {
            ConfigEsqueleto cfg = ConfigEsqueleto.Guerreiro;
            cfg.tempoAvisoGolpe = 0.5f;
            cfg.tempoRecuperacaoGolpe = 0.4f;
            cfg.alcanceAtaquePeca = 1.8f;

            var jogadores = new[] { new CandidatoJogador(0, new Vector3(8f, 0f, 0f), true, true) };
            var esq = new LogicaEsqueleto(1, Vector3.zero, in cfg);

            // Peça bloqueando à frente (x=1.5)
            ContextoEsqueleto ctx = CriarContexto(
                jogadores, 1, false, Vector3.zero,
                bloqueadoPorPeca: true, idPeca: 42, posPeca: new Vector3(1.5f, 0f, 0f), pecaExiste: true);

            ResultadoPassoEsqueleto p1 = esq.Avancar(0.1f, in ctx, in cfg);
            Assert.AreEqual(EstadoEsqueleto.AtacarPeca, p1.estadoAtual);
            Assert.AreEqual(SubfaseAtaqueEsqueleto.Avisando, p1.subfaseAtaque);
            Assert.IsFalse(p1.golpeNaPeca);

            ResultadoPassoEsqueleto p2 = esq.Avancar(0.45f, in ctx, in cfg);
            Assert.IsTrue(p2.golpeNaPeca);
            Assert.AreEqual(42, p2.idPecaGolpeada);
            Assert.AreEqual(cfg.danoPeca, p2.danoGolpe, 1e-4f);

            // Peça destruída: sai de AtacarPeca e volta a andar pelo caminho aberto.
            ctx = CriarContexto(
                jogadores, 1, true, jogadores[0].posicao,
                bloqueadoPorPeca: false, idPeca: -1, posPeca: default, pecaExiste: false);
            ResultadoPassoEsqueleto p3 = esq.Avancar(0.1f, in ctx, in cfg);
            Assert.AreEqual(EstadoEsqueleto.Andar, p3.estadoAtual);
            Assert.Greater(p3.posicaoAtual.x, 0f);
        }

        [Test]
        public void Esqueleto_AtordoadoInterrompeGolpeEMortoBarraTudo()
        {
            ConfigEsqueleto cfg = ConfigEsqueleto.Guerreiro;
            cfg.tempoAvisoGolpe = 0.6f;
            cfg.duracaoAtordoamento = 1.0f;

            var jogadores = new[] { new CandidatoJogador(0, new Vector3(1f, 0f, 0f), true, true) };
            ContextoEsqueleto ctx = CriarContexto(jogadores, 1, true, jogadores[0].posicao);
            var esq = new LogicaEsqueleto(1, Vector3.zero, in cfg);

            esq.Avancar(0.4f, in ctx, in cfg);
            Assert.AreEqual(EstadoEsqueleto.AtacarJogador, esq.Estado);

            // Atordoamento interrompe o aviso e barra o golpe mesmo passando tempo maior que o aviso.
            Assert.IsTrue(esq.ReceberDano(20f, causarAtordoamento: true, in cfg));
            Assert.AreEqual(EstadoEsqueleto.Atordoado, esq.Estado);
            Assert.AreEqual(SubfaseAtaqueEsqueleto.Nenhuma, esq.SubfaseAtaque);

            ResultadoPassoEsqueleto durante = esq.Avancar(0.8f, in ctx, in cfg);
            Assert.AreEqual(EstadoEsqueleto.Atordoado, durante.estadoAtual);
            Assert.IsFalse(durante.golpeNoJogador);

            ResultadoPassoEsqueleto saiu = esq.Avancar(0.3f, in ctx, in cfg);
            Assert.AreEqual(EstadoEsqueleto.AtacarJogador, saiu.estadoAtual);

            // Morte barra dano adicional, atordoamento e ações.
            Assert.IsTrue(esq.ReceberDano(500f, causarAtordoamento: false, in cfg));
            Assert.AreEqual(EstadoEsqueleto.Morto, esq.Estado);
            Assert.IsFalse(esq.Vivo);
            Assert.IsFalse(esq.ReceberDano(10f, causarAtordoamento: true, in cfg));
            esq.AplicarAtordoamento(5f);
            Assert.AreEqual(EstadoEsqueleto.Morto, esq.Estado);

            ResultadoPassoEsqueleto mortoPasso = esq.Avancar(1.0f, in ctx, in cfg);
            Assert.AreEqual(EstadoEsqueleto.Morto, mortoPasso.estadoAtual);
            Assert.IsFalse(mortoPasso.golpeNoJogador);
            Assert.IsFalse(mortoPasso.golpeNaPeca);
        }

        // ---------- Invasão: 4 fases em ordem, limites e bloqueios ----------

        [Test]
        public void Invasao_QuatroFasesEmOrdem_SemPular_LimiteTresEQuatroAtivos()
        {
            ConfigInvasao cfg = ConfigInvasao.Padrao;
            cfg.salvasNecessarias = 3;
            cfg.gerenciarRitmoSalvas = false;
            cfg.totalEsqueletos = 6;
            cfg.maximoEsqueletosAtivos = 4;
            cfg.intervaloEntreSpawns = 0f;
            cfg.tempoAvisoChefe = 1.5f;
            cfg.tempoMaximoSaque = 120f;

            var inv = new LogicaInvasao();
            inv.Iniciar(in cfg);
            Assert.AreEqual(FaseInvasao.SalvasComAviso, inv.Fase);

            // Na Fase 1: tentar pular para atracagem, morte ou saque é barrado.
            Assert.IsFalse(inv.RegistrarAtracagem());
            Assert.IsFalse(inv.RegistrarMorteEsqueleto(in cfg));
            Assert.IsFalse(inv.RegistrarMorteChefe(in cfg));
            Assert.IsFalse(inv.RegistrarSaqueCompleto());

            var ent = new EntradasInvasao { navioAtracado = true, saqueCompletoExterno = true };
            ResultadoPassoInvasao r = inv.Avancar(0.1f, in ent, in cfg);
            Assert.AreEqual(FaseInvasao.SalvasComAviso, r.faseAtual, "Nao pode pular a Fase 1");
            Assert.AreEqual(0, r.spawnsSolicitados);
            Assert.IsFalse(r.entregarRecompensa);

            // Completa as 3 salvas.
            Assert.IsTrue(inv.RegistrarSalvaConcluida(in cfg));
            Assert.AreEqual(FaseInvasao.SalvasComAviso, inv.Fase);
            Assert.IsTrue(inv.RegistrarSalvaConcluida(in cfg));
            Assert.AreEqual(FaseInvasao.SalvasComAviso, inv.Fase);
            Assert.IsTrue(inv.RegistrarSalvaConcluida(in cfg));
            Assert.AreEqual(FaseInvasao.AtracagemEInvasao, inv.Fase);

            // Na Fase 2 antes de atracar: barra spawns.
            ent = new EntradasInvasao { navioAtracado = false, saqueCompletoExterno = true };
            r = inv.Avancar(0.1f, in ent, in cfg);
            Assert.AreEqual(0, r.spawnsSolicitados);
            Assert.IsFalse(r.pranchaEstendida);

            // Atraca: spawna no máximo 4 ativos, 2 ficam esperando vaga na fila.
            ent = new EntradasInvasao { navioAtracado = true, saqueCompletoExterno = true };
            r = inv.Avancar(0.1f, in ent, in cfg);
            Assert.IsTrue(r.pranchaEstendida);
            Assert.AreEqual(4, r.spawnsSolicitados);
            Assert.AreEqual(4, inv.EsqueletosAtivos);
            Assert.AreEqual(2, inv.EsqueletosNaFila);

            // Tentar matar chefe ou saquear enquanto ha esqueletos ativos/na fila e barrado.
            Assert.IsFalse(inv.RegistrarMorteChefe(in cfg));
            Assert.IsFalse(inv.RegistrarSaqueCompleto());

            // Morrem 5 esqueletos (sempre entra quem esperava vaga): ainda resta 1 vivo -> chefe NAO entra.
            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(inv.RegistrarMorteEsqueleto(in cfg));
                r = inv.Avancar(0.1f, in ent, in cfg);
                Assert.AreEqual(FaseInvasao.AtracagemEInvasao, inv.Fase, "Chefe nao pode entrar antes do ultimo esqueleto cair");
            }
            Assert.AreEqual(1, inv.EsqueletosAtivos);
            Assert.AreEqual(0, inv.EsqueletosNaFila);
            Assert.AreEqual(5, inv.EsqueletosDerrotados);

            // Último esqueleto cai: entra na Fase 3 (Chefe) com aviso antes do chefe atuar.
            Assert.IsTrue(inv.RegistrarMorteEsqueleto(in cfg));
            Assert.AreEqual(FaseInvasao.Chefe, inv.Fase);
            r = inv.Avancar(0.5f, in ent, in cfg);
            Assert.IsTrue(r.iniciouAvisoChefe);
            Assert.IsTrue(r.avisoChefeAtivo);
            Assert.IsFalse(r.invocarChefe);
            Assert.IsFalse(inv.RegistrarMorteChefe(in cfg), "Chefe nao pode morrer antes de entrar em combate");

            // Aviso termina: chefe entra e exibe barra de chefe.
            r = inv.Avancar(1.1f, in ent, in cfg);
            Assert.IsTrue(r.invocarChefe);
            Assert.IsTrue(r.barraChefeVisivel);
            Assert.IsFalse(r.entregarRecompensa);

            // Chefe cai -> Fase 4 (Recompensa e saque).
            ent.saqueCompletoExterno = false;
            Assert.IsTrue(inv.RegistrarMorteChefe(in cfg));
            Assert.AreEqual(FaseInvasao.RecompensaESaque, inv.Fase);

            r = inv.Avancar(0.1f, in ent, in cfg);
            Assert.IsTrue(r.entregarRecompensa);
            Assert.IsTrue(r.podeSaquear);
            Assert.IsFalse(r.barraChefeVisivel);

            // Passar mais quadros nunca entrega recompensa em dobro.
            r = inv.Avancar(1.0f, in ent, in cfg);
            Assert.IsFalse(r.entregarRecompensa);

            // Saque completo encerra e limpa o pool antes do navio ir embora.
            Assert.IsTrue(inv.RegistrarSaqueCompleto());
            r = inv.Avancar(0.1f, in ent, in cfg);
            Assert.AreEqual(FaseInvasao.Encerrada, r.faseAtual);
            Assert.AreEqual(MotivoEncerramentoInvasao.Concluida, r.motivoEncerramento);
            Assert.IsTrue(r.limparPool);
            Assert.IsTrue(r.navioPodeIrEmbora);
            Assert.IsFalse(r.pranchaEstendida);
        }

        [Test]
        public void Invasao_LimitaMaximoAtivosEmTresOuQuatroEClampAcimaDeQuatro()
        {
            ConfigInvasao cfg = ConfigInvasao.Padrao;
            cfg.salvasNecessarias = 1;
            cfg.gerenciarRitmoSalvas = false;
            cfg.totalEsqueletos = 6;
            cfg.maximoEsqueletosAtivos = 99; // tenta passar do limite do plano (4)
            cfg.intervaloEntreSpawns = 0f;

            var inv = new LogicaInvasao();
            inv.Iniciar(in cfg);
            inv.RegistrarSalvaConcluida(in cfg);
            var ent = new EntradasInvasao { navioAtracado = true };

            ResultadoPassoInvasao r4 = inv.Avancar(0.1f, in ent, in cfg);
            Assert.AreEqual(4, r4.spawnsSolicitados, "Plano limita o maximo ativo em 4");
            Assert.AreEqual(4, inv.EsqueletosAtivos);
            Assert.AreEqual(2, inv.EsqueletosNaFila);

            // Plano B: 3 ativos no máximo.
            cfg.maximoEsqueletosAtivos = 3;
            var inv3 = new LogicaInvasao();
            inv3.Iniciar(in cfg);
            inv3.RegistrarSalvaConcluida(in cfg);
            ResultadoPassoInvasao r3 = inv3.Avancar(0.1f, in ent, in cfg);
            Assert.AreEqual(3, r3.spawnsSolicitados);
            Assert.AreEqual(3, inv3.EsqueletosAtivos);
            Assert.AreEqual(3, inv3.EsqueletosNaFila);
        }

        [Test]
        public void Invasao_FaseQuatroEncerraQuandoTempoSaqueAcaba()
        {
            ConfigInvasao cfg = ConfigInvasao.Padrao;
            cfg.salvasNecessarias = 1;
            cfg.gerenciarRitmoSalvas = false;
            cfg.totalEsqueletos = 1;
            cfg.tempoAvisoChefe = 0f;
            cfg.tempoMaximoSaque = 10f;

            var inv = new LogicaInvasao();
            inv.Iniciar(in cfg);
            inv.RegistrarSalvaConcluida(in cfg);
            var ent = new EntradasInvasao { navioAtracado = true };
            inv.Avancar(0.1f, in ent, in cfg); // spawna o unico esqueleto
            inv.RegistrarMorteEsqueleto(in cfg);
            inv.Avancar(0.1f, in ent, in cfg); // emite invocarChefe
            inv.RegistrarMorteChefe(in cfg);

            ResultadoPassoInvasao r1 = inv.Avancar(5f, in ent, in cfg);
            Assert.AreEqual(FaseInvasao.RecompensaESaque, r1.faseAtual);
            Assert.IsTrue(r1.entregarRecompensa);
            Assert.AreEqual(5f, r1.tempoSaqueRestante, 1e-3f);

            ResultadoPassoInvasao r2 = inv.Avancar(6f, in ent, in cfg);
            Assert.AreEqual(FaseInvasao.Encerrada, r2.faseAtual);
            Assert.AreEqual(MotivoEncerramentoInvasao.Concluida, r2.motivoEncerramento);
            Assert.IsTrue(r2.limparPool);
            Assert.IsTrue(r2.navioPodeIrEmbora);
            Assert.IsFalse(r2.entregarRecompensa);
        }

        // ---------- Interrupções em todas as fases ----------

        [TestCase(1, true)]
        [TestCase(1, false)]
        [TestCase(2, true)]
        [TestCase(2, false)]
        [TestCase(3, true)]
        [TestCase(3, false)]
        [TestCase(4, true)]
        [TestCase(4, false)]
        public void Invasao_InterrupcaoEmCadaFaseNaoTravaNemDuplicaRecompensa(int faseAlvo, bool porDesmaio)
        {
            ConfigInvasao cfg = ConfigInvasao.Padrao;
            cfg.salvasNecessarias = 1;
            cfg.gerenciarRitmoSalvas = false;
            cfg.totalEsqueletos = 1;
            cfg.tempoAvisoChefe = 0f;

            var inv = new LogicaInvasao();
            inv.Iniciar(in cfg);
            var ent = new EntradasInvasao { navioAtracado = true };

            if (faseAlvo >= 2)
            {
                inv.RegistrarSalvaConcluida(in cfg);
                inv.Avancar(0.1f, in ent, in cfg);
            }
            if (faseAlvo >= 3)
            {
                inv.RegistrarMorteEsqueleto(in cfg);
                inv.Avancar(0.1f, in ent, in cfg);
            }
            if (faseAlvo >= 4)
            {
                inv.RegistrarMorteChefe(in cfg);
                ResultadoPassoInvasao entrada4 = inv.Avancar(0.1f, in ent, in cfg);
                Assert.IsTrue(entrada4.entregarRecompensa);
            }

            Assert.AreEqual((FaseInvasao)faseAlvo, inv.Fase);

            ent.todosJogadoresCaidos = porDesmaio;
            ent.navioDestruido = !porDesmaio;
            ResultadoPassoInvasao interrompida = inv.Avancar(0.1f, in ent, in cfg);

            Assert.AreEqual(FaseInvasao.Encerrada, interrompida.faseAtual);
            Assert.AreEqual(
                porDesmaio ? MotivoEncerramentoInvasao.JogadoresDesmaiaram : MotivoEncerramentoInvasao.NavioDestruido,
                interrompida.motivoEncerramento);
            Assert.IsTrue(interrompida.limparPool);
            Assert.IsTrue(interrompida.navioPodeIrEmbora);
            Assert.IsFalse(interrompida.pranchaEstendida);
            Assert.IsFalse(interrompida.barraChefeVisivel);
            Assert.IsFalse(interrompida.entregarRecompensa, "Interrupcao nunca entrega recompensa (nem em dobro na fase 4)");

            // Chamadas depois de encerrar são idempotentes e não travam.
            Assert.IsFalse(inv.Interromper(MotivoEncerramentoInvasao.NavioDestruido));
            Assert.IsFalse(inv.RegistrarSaqueCompleto());
            ResultadoPassoInvasao depois = inv.Avancar(1f, in ent, in cfg);
            Assert.AreEqual(FaseInvasao.Encerrada, depois.faseAtual);
            Assert.IsFalse(depois.limparPool);
            Assert.IsFalse(depois.entregarRecompensa);
        }

        // ---------- Guardar e restaurar estado ----------

        [Test]
        public void Esqueleto_GuardarERestaurarPreservaEstadoESanitizaCorrompido()
        {
            ConfigEsqueleto cfg = ConfigEsqueleto.Guerreiro;
            var original = new LogicaEsqueleto(7, new Vector3(1f, 0f, 2f), in cfg);
            var jogadores = new[] { new CandidatoJogador(2, new Vector3(1.5f, 0f, 2f), true, true) };
            ContextoEsqueleto ctx = CriarContexto(jogadores, 1, true, jogadores[0].posicao);

            original.Avancar(0.3f, in ctx, in cfg);
            original.ReceberDano(25f, causarAtordoamento: false, in cfg);

            DadosEsqueleto salvo = default;
            original.ExportarEstado(ref salvo);
            string json = JsonUtility.ToJson(salvo);
            DadosEsqueleto lido = JsonUtility.FromJson<DadosEsqueleto>(json);

            var restaurado = new LogicaEsqueleto();
            restaurado.RestaurarEstado(in lido, in cfg);

            Assert.AreEqual(original.IdInstancia, restaurado.IdInstancia);
            Assert.AreEqual(original.Estado, restaurado.Estado);
            Assert.AreEqual(original.SubfaseAtaque, restaurado.SubfaseAtaque);
            Assert.AreEqual(original.VidaAtual, restaurado.VidaAtual, 1e-4f);
            Assert.AreEqual(original.TempoNaSubfase, restaurado.TempoNaSubfase, 1e-4f);
            Assert.AreEqual(original.PosicaoLocal, restaurado.PosicaoLocal);

            // Dados corrompidos com NaN devem ser sanitizados ao restaurar.
            lido.vidaAtual = float.NaN;
            lido.posicaoLocal = new Vector3(float.NaN, 0f, 1f);
            lido.tempoNaSubfase = -5f;
            restaurado.RestaurarEstado(in lido, in cfg);
            Assert.IsFalse(float.IsNaN(restaurado.VidaAtual));
            Assert.IsFalse(float.IsNaN(restaurado.PosicaoLocal.x));
            Assert.GreaterOrEqual(restaurado.TempoNaSubfase, 0f);
        }

        [Test]
        public void Invasao_GuardarERestaurarPreservaContadoresENaoDuplicaRecompensa()
        {
            ConfigInvasao cfg = ConfigInvasao.Padrao;
            cfg.salvasNecessarias = 2;
            cfg.gerenciarRitmoSalvas = false;
            cfg.totalEsqueletos = 6;
            cfg.maximoEsqueletosAtivos = 3;
            cfg.intervaloEntreSpawns = 0f;
            cfg.tempoAvisoChefe = 0f;

            var inv = new LogicaInvasao();
            inv.Iniciar(in cfg);
            inv.RegistrarSalvaConcluida(in cfg);
            inv.RegistrarSalvaConcluida(in cfg);
            var ent = new EntradasInvasao { navioAtracado = true };
            inv.Avancar(0.1f, in ent, in cfg); // 3 ativos, 3 na fila
            inv.RegistrarMorteEsqueleto(in cfg); // 1 morto, 2 ativos, 3 na fila

            DadosInvasao salvoFase2 = default;
            inv.ExportarEstado(ref salvoFase2);
            DadosInvasao lidoFase2 = JsonUtility.FromJson<DadosInvasao>(JsonUtility.ToJson(salvoFase2));

            var restaurada = new LogicaInvasao();
            restaurada.RestaurarEstado(in lidoFase2, in cfg);
            Assert.AreEqual(FaseInvasao.AtracagemEInvasao, restaurada.Fase);
            Assert.AreEqual(1, restaurada.EsqueletosDerrotados);
            Assert.AreEqual(2, restaurada.EsqueletosAtivos);
            Assert.AreEqual(3, restaurada.EsqueletosNaFila);

            // Após load, os 2 que estavam ativos voltam à fila se a cena ainda tem 0 instâncias vivas.
            restaurada.ReconciliarAtivosAposLoad(0);
            Assert.AreEqual(0, restaurada.EsqueletosAtivos);
            Assert.AreEqual(5, restaurada.EsqueletosNaFila);

            // Conclui Fase 2 e Fase 3, chega à Fase 4 e recebe a recompensa.
            for (int i = 0; i < 5; i++)
            {
                restaurada.Avancar(0.1f, in ent, in cfg);
                restaurada.RegistrarMorteEsqueleto(in cfg);
            }
            restaurada.Avancar(0.1f, in ent, in cfg);
            restaurada.RegistrarMorteChefe(in cfg);
            ResultadoPassoInvasao ent4 = restaurada.Avancar(0.1f, in ent, in cfg);
            Assert.IsTrue(ent4.entregarRecompensa);

            // Salva na Fase 4 e restaura: NÃO pode dar recompensa em dobro!
            DadosInvasao salvoFase4 = default;
            restaurada.ExportarEstado(ref salvoFase4);
            var restauradaFase4 = new LogicaInvasao();
            restauradaFase4.RestaurarEstado(in salvoFase4, in cfg);
            ResultadoPassoInvasao aposLoad = restauradaFase4.Avancar(0.1f, in ent, in cfg);
            Assert.AreEqual(FaseInvasao.RecompensaESaque, aposLoad.faseAtual);
            Assert.IsFalse(aposLoad.entregarRecompensa, "Reload na Fase 4 nao pode entregar recompensa em dobro");
        }

        // ---------- Paridade 30 vs 60 fps e resiliência a dt ----------

        [Test]
        public void Esqueleto_ResultadoIgualATrintaESessentaFps()
        {
            ConfigEsqueleto cfg = ConfigEsqueleto.Guerreiro;
            cfg.velocidadeAndar = 2.4f;
            cfg.alcanceAtaqueJogador = 1.8f;
            cfg.tempoAvisoGolpe = 0.65f;
            cfg.tempoRecuperacaoGolpe = 0.85f;

            var jogadores = new[] { new CandidatoJogador(0, new Vector3(4.8f, 0f, 0f), true, true) };
            ContextoEsqueleto ctx = CriarContexto(jogadores, 1, true, jogadores[0].posicao);

            var e30 = new LogicaEsqueleto(1, Vector3.zero, in cfg);
            var e60 = new LogicaEsqueleto(1, Vector3.zero, in cfg);

            int golpes30 = 0;
            int golpes60 = 0;

            // Simula exatamente 3 segundos a 30 fps (90 passos) e a 60 fps (180 passos).
            for (int i = 0; i < 90; i++)
            {
                ResultadoPassoEsqueleto r = e30.Avancar(1f / 30f, in ctx, in cfg);
                if (r.golpeNoJogador) golpes30++;
            }
            for (int i = 0; i < 180; i++)
            {
                ResultadoPassoEsqueleto r = e60.Avancar(1f / 60f, in ctx, in cfg);
                if (r.golpeNoJogador) golpes60++;
            }

            Assert.AreEqual(golpes60, golpes30);
            Assert.Greater(golpes30, 0);
            Assert.AreEqual(e60.Estado, e30.Estado);
            Assert.AreEqual(e60.SubfaseAtaque, e30.SubfaseAtaque);
            Assert.AreEqual(e60.PosicaoLocal.x, e30.PosicaoLocal.x, 1e-3f);
            Assert.AreEqual(e60.PosicaoLocal.z, e30.PosicaoLocal.z, 1e-3f);
            Assert.AreEqual(e60.TempoNaSubfase, e30.TempoNaSubfase, 1e-3f);
        }

        [Test]
        public void Invasao_ResultadoIgualATrintaESessentaFps()
        {
            ConfigInvasao cfg = ConfigInvasao.Padrao;
            cfg.salvasNecessarias = 2;
            cfg.gerenciarRitmoSalvas = true;
            cfg.intervaloEntreSalvas = 1.0f;
            cfg.tempoAvisoSalva = 0.5f;
            cfg.totalEsqueletos = 4;
            cfg.maximoEsqueletosAtivos = 3;
            cfg.intervaloEntreSpawns = 0.5f;

            var inv30 = new LogicaInvasao();
            var inv60 = new LogicaInvasao();
            inv30.Iniciar(in cfg);
            inv60.Iniciar(in cfg);

            var ent = new EntradasInvasao { navioAtracado = true };
            int salvas30 = 0, spawns30 = 0;
            int salvas60 = 0, spawns60 = 0;

            // Simula 4,3 segundos: atravessa as 2 salvas (3,0 s) e faz os spawns na Fase 2 fora de borda exata.
            for (int i = 0; i < 129; i++)
            {
                ResultadoPassoInvasao r = inv30.Avancar(1f / 30f, in ent, in cfg);
                if (r.disparouSalva) salvas30++;
                spawns30 += r.spawnsSolicitados;
            }
            for (int i = 0; i < 258; i++)
            {
                ResultadoPassoInvasao r = inv60.Avancar(1f / 60f, in ent, in cfg);
                if (r.disparouSalva) salvas60++;
                spawns60 += r.spawnsSolicitados;
            }

            Assert.AreEqual(2, salvas30);
            Assert.AreEqual(salvas60, salvas30);
            Assert.AreEqual(spawns60, spawns30);
            Assert.AreEqual(inv60.Fase, inv30.Fase);
            Assert.AreEqual(inv60.EsqueletosAtivos, inv30.EsqueletosAtivos);
            Assert.AreEqual(inv60.EsqueletosNaFila, inv30.EsqueletosNaFila);
        }

        [Test]
        public void DtZeroNegativoNaNInfinitoEEnormeNaoQuebramNada()
        {
            ConfigEsqueleto cfgE = ConfigEsqueleto.Guerreiro;
            var jogadores = new[] { new CandidatoJogador(0, new Vector3(1.5f, 0f, 0f), true, true) };
            ContextoEsqueleto ctx = CriarContexto(jogadores, 1, true, jogadores[0].posicao);
            var esq = new LogicaEsqueleto(1, Vector3.zero, in cfgE);

            float[] ruins = { 0f, -0.5f, float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            for (int i = 0; i < ruins.Length; i++)
            {
                ResultadoPassoEsqueleto r = esq.Avancar(ruins[i], in ctx, in cfgE);
                Assert.IsFalse(float.IsNaN(r.posicaoAtual.x));
                Assert.IsFalse(float.IsNaN(r.progressoAviso));
                Assert.IsFalse(r.golpeNoJogador);
            }

            // dt enorme não gera loop, NaN nem múltiplos golpes.
            esq.AplicarAtordoamento(1.2f);
            ResultadoPassoEsqueleto gigante = esq.Avancar(10000f, in ctx, in cfgE);
            Assert.IsFalse(float.IsNaN(gigante.posicaoAtual.x));
            Assert.AreNotEqual(EstadoEsqueleto.Atordoado, gigante.estadoAtual);

            ConfigInvasao cfgI = ConfigInvasao.Padrao;
            var inv = new LogicaInvasao();
            inv.Iniciar(in cfgI);
            var ent = new EntradasInvasao { navioAtracado = true };

            for (int i = 0; i < ruins.Length; i++)
            {
                ResultadoPassoInvasao ri = inv.Avancar(ruins[i], in ent, in cfgI);
                Assert.AreEqual(FaseInvasao.SalvasComAviso, ri.faseAtual);
                Assert.IsFalse(float.IsNaN(ri.progressoAvisoSalva));
                Assert.IsFalse(float.IsNaN(ri.tempoSaqueRestante));
            }

            // dt enorme não pula da Fase 1 para Fase 4 num único passo.
            ResultadoPassoInvasao riGigante = inv.Avancar(10000f, in ent, in cfgI);
            Assert.AreEqual(FaseInvasao.SalvasComAviso, riGigante.faseAtual);
            Assert.AreEqual(1, riGigante.salvasConcluidas);
        }

        // ---------- Zero alocação por quadro ----------

        [Test]
        public void ZeroAlocacaoPorQuadro_EsqueletoEInvasao()
        {
            ConfigEsqueleto cfgE = ConfigEsqueleto.Guerreiro;
            var jogadores = new[]
            {
                new CandidatoJogador(0, new Vector3(10f, 0f, 0f), true, true),
                new CandidatoJogador(1, new Vector3(5f, 0f, 0f), true, true),
                new CandidatoJogador(2, new Vector3(1.5f, 0f, 0f), true, true),
                new CandidatoJogador(3, new Vector3(2f, 0f, 0f), true, false),
            };
            ContextoEsqueleto ctx = CriarContexto(jogadores, 4, true, jogadores[2].posicao);
            var esq = new LogicaEsqueleto(1, Vector3.zero, in cfgE);

            ConfigInvasao cfgI = ConfigInvasao.Padrao;
            var inv = new LogicaInvasao();
            inv.Iniciar(in cfgI);
            var ent = new EntradasInvasao { navioAtracado = false };

            Action acaoEsqueleto = () => esq.Avancar(1f / 60f, in ctx, in cfgE);
            Action acaoInvasao = () => inv.Avancar(1f / 60f, in ent, in cfgI);

            // Aquece a MESMA ação uma vez antes de medir.
            acaoEsqueleto();
            acaoInvasao();

            Assert.AreEqual(0, ContadorLixo.Alocacoes(acaoEsqueleto), "LogicaEsqueleto.Avancar deve gerar 0 alocacao");
            Assert.AreEqual(0, ContadorLixo.Alocacoes(acaoInvasao), "LogicaInvasao.Avancar deve gerar 0 alocacao");
        }
    }
}
