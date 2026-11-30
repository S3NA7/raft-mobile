using System;
using System.Collections.Generic;
using Jogo.Core;
using Jogo.Qualidade;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    public sealed class LogicaMarVivoTestes
    {
        private static ContextoMarVivo CriarContextoMarAberto(
            double tempo = 0d,
            float hora = 0.25f,
            int ato = 1,
            double x = 0d,
            double z = 0d,
            float dirX = 0f,
            float dirZ = 1f,
            float raioJangada = 3f)
        {
            return new ContextoMarVivo
            {
                tempoDeJogo = tempo,
                horaDoDia = hora,
                ato = ato,
                jangadaX = x,
                jangadaZ = z,
                direcaoMovimentoX = dirX,
                direcaoMovimentoZ = dirZ,
                raioJangada = raioJangada,
                hortasExpostas = 1,
                grelhasComComida = 1,
                bilhetesDisponiveis = 2
            };
        }

        [TestCase(0u)]
        [TestCase(1u)]
        [TestCase(7u)]
        [TestCase(2026u)]
        public void Ritmo30Minutos_GeraCincoASeteCoisasDiferentes_SemDuasAoMesmoTempo(uint semente)
        {
            ConfiguracaoMarVivo cfg = ConfiguracaoMarVivo.CriarPadrao();
            var logica = new LogicaMarVivo(cfg, semente);

            var surgidos = new List<ElementoMarVivo>(16);
            var temposDisparo = new List<double>(16);
            var distintos = new HashSet<TipoMarVivo>();

            double tempoAtual = 0d;
            int maxSimultaneosEmCurso = 0;
            bool repetiuEmSeguida = false;
            TipoMarVivo anterior = TipoMarVivo.Nenhum;

            logica.ElementoSurgiu += e =>
            {
                surgidos.Add(e);
                temposDisparo.Add(tempoAtual);
                distintos.Add(e.tipo);
                if (e.tipo == anterior) repetiuEmSeguida = true;
                anterior = e.tipo;
            };

            ContextoMarVivo ctx = CriarContextoMarAberto(hora: 0.25f, ato: 2);
            const float dt = 1f / 30f;
            const int passos = 30 * 60 * 30;

            for (int i = 0; i < passos; i++)
            {
                tempoAtual += dt;
                ctx.tempoDeJogo = tempoAtual;
                ctx.jangadaZ += 0.8d * dt;
                logica.Atualizar(dt, in ctx);

                int emCurso = 0;
                for (int j = 0; j < logica.QuantidadeAtivos; j++)
                    if (logica.ObterAtivo(j).eventoEmCurso) emCurso++;
                if (emCurso > maxSimultaneosEmCurso) maxSimultaneosEmCurso = emCurso;
            }

            Assert.That(surgidos.Count, Is.InRange(5, 7), $"semente {semente}: total fora de 5..7");
            Assert.GreaterOrEqual(distintos.Count, 5, $"semente {semente}: poucas coisas diferentes");
            Assert.LessOrEqual(maxSimultaneosEmCurso, 1, "nunca dois acontecimentos ao mesmo tempo");
            Assert.IsFalse(repetiuEmSeguida, "não pode repetir o mesmo tipo em seguida");

            for (int i = 1; i < temposDisparo.Count; i++)
                Assert.GreaterOrEqual(temposDisparo[i] - temposDisparo[i - 1], cfg.intervaloMinimoSegundos - 0.1d);
        }

        [Test]
        public void Semente_IgualRepeteSequencia_DiferenteVaria()
        {
            ConfiguracaoMarVivo cfg = ConfiguracaoMarVivo.CriarPadrao();
            var a = new LogicaMarVivo(cfg, 42u);
            var b = new LogicaMarVivo(cfg, 42u);
            var c = new LogicaMarVivo(cfg, 99u);

            var seqA = SimularSequencia(a, 1800, 1f / 30f, 3);
            var seqB = SimularSequencia(b, 1800, 1f / 30f, 3);
            var seqC = SimularSequencia(c, 1800, 1f / 30f, 3);

            Assert.AreEqual(seqA.Count, seqB.Count);
            Assert.Greater(seqA.Count, 0);
            for (int i = 0; i < seqA.Count; i++)
            {
                Assert.AreEqual(seqA[i].tipo, seqB[i].tipo);
                Assert.AreEqual(seqA[i].x, seqB[i].x, 1e-6d);
                Assert.AreEqual(seqA[i].z, seqB[i].z, 1e-6d);
            }

            bool algumaDiferenca = seqA.Count != seqC.Count;
            for (int i = 0; !algumaDiferenca && i < seqA.Count; i++)
                if (seqA[i].tipo != seqC[i].tipo || Math.Abs(seqA[i].x - seqC[i].x) > 1e-3d)
                    algumaDiferenca = true;
            Assert.IsTrue(algumaDiferenca, "sementes diferentes precisam variar a sequência");
        }

        [Test]
        public void VariacaoPorAto_RespeitaAtoMinimoEPesosPorAto()
        {
            ConfiguracaoMarVivo cfg = ConfiguracaoMarVivo.CriarPadrao();
            cfg.primeiroEventoMinimoSegundos = 1f;
            cfg.primeiroEventoMaximoSegundos = 1f;
            cfg.intervaloMinimoSegundos = 2f;
            cfg.intervaloMaximoSegundos = 2f;
            cfg.janelaSemRepeticao = 1;

            for (int i = 0; i < cfg.tipos.Length; i++)
            {
                ConfigTipoMarVivo t = cfg.tipos[i];
                if (t.tipo == TipoMarVivo.Baleia)
                {
                    t.atoMinimo = 3;
                    t.pesoAto1 = 10f; // proibido no ato 1 mesmo com peso alto
                    t.pesoAto3 = 50f;
                    t.duracaoMinimaSegundos = 1f;
                    t.duracaoMaximaSegundos = 1f;
                    t.habilitado = true;
                }
                else if (t.tipo == TipoMarVivo.Cardume || t.tipo == TipoMarVivo.GarrafaMensagem)
                {
                    t.atoMinimo = 1;
                    t.pesoAto1 = 1f;
                    t.pesoAto3 = 1f;
                    t.duracaoMinimaSegundos = 1f;
                    t.duracaoMaximaSegundos = 1f;
                    t.habilitado = true;
                }
                else
                {
                    t.habilitado = false;
                }
                cfg.tipos[i] = t;
            }

            var ato1 = new LogicaMarVivo(cfg, 123u);
            var seqAto1 = SimularSequencia(ato1, 120, 0.1f, 1);
            Assert.Greater(seqAto1.Count, 10);
            for (int i = 0; i < seqAto1.Count; i++)
                Assert.AreNotEqual(TipoMarVivo.Baleia, seqAto1[i].tipo, "ato 1 precisa barrar tipo de atoMinimo 3");

            var ato3 = new LogicaMarVivo(cfg, 123u);
            var seqAto3 = SimularSequencia(ato3, 120, 0.1f, 3);
            int baleiasAto3 = 0;
            for (int i = 0; i < seqAto3.Count; i++)
                if (seqAto3[i].tipo == TipoMarVivo.Baleia) baleiasAto3++;
            Assert.Greater(baleiasAto3, 5, "ato 3 precisa liberar e favorecer o tipo");
        }

        [Test]
        public void NaoRepeteOMesmoEmSeguida_EBarraQuandoSoHaUmTipoElegivel()
        {
            ConfiguracaoMarVivo cfg = ConfiguracaoMarVivo.CriarPadrao();
            cfg.primeiroEventoMinimoSegundos = 1f;
            cfg.primeiroEventoMaximoSegundos = 1f;
            cfg.intervaloMinimoSegundos = 2f;
            cfg.intervaloMaximoSegundos = 2f;
            cfg.janelaSemRepeticao = 1;

            for (int i = 0; i < cfg.tipos.Length; i++)
            {
                ConfigTipoMarVivo t = cfg.tipos[i];
                if (t.tipo == TipoMarVivo.Baleia)
                {
                    t.habilitado = true;
                    t.pesoAto1 = 10000f;
                    t.duracaoMinimaSegundos = 1f;
                    t.duracaoMaximaSegundos = 1f;
                }
                else if (t.tipo == TipoMarVivo.Cardume)
                {
                    t.habilitado = true;
                    t.pesoAto1 = 0.01f;
                    t.duracaoMinimaSegundos = 1f;
                    t.duracaoMaximaSegundos = 1f;
                }
                else t.habilitado = false;
                cfg.tipos[i] = t;
            }

            var doisTipos = new LogicaMarVivo(cfg, 5u);
            var seq = SimularSequencia(doisTipos, 30, 0.1f, 1);
            Assert.GreaterOrEqual(seq.Count, 8);
            for (int i = 1; i < seq.Count; i++)
                Assert.AreNotEqual(seq[i - 1].tipo, seq[i].tipo);

            // Caso que barra: apenas 1 tipo habilitado no total. Após o primeiro, não pode repetir em seguida.
            for (int i = 0; i < cfg.tipos.Length; i++)
            {
                ConfigTipoMarVivo t = cfg.tipos[i];
                if (t.tipo == TipoMarVivo.Cardume) t.habilitado = false;
                cfg.tipos[i] = t;
            }
            var umTipo = new LogicaMarVivo(cfg, 5u);
            var seqUnico = SimularSequencia(umTipo, 30, 0.1f, 1);
            Assert.AreEqual(1, seqUnico.Count, "com apenas um tipo elegível, o segundo disparo é barrado para não repetir");
            Assert.AreEqual(MotivoBloqueioMarVivo.NenhumTipoElegivel, umTipo.UltimoMotivoBloqueio);
        }

        [Test]
        public void LimiteGlobalETipo_BarraQuandoCheio_ELiberaQuandoFicaParaTras()
        {
            ConfiguracaoMarVivo cfg = ConfiguracaoMarVivo.CriarPadrao();
            cfg.primeiroEventoMinimoSegundos = 1f;
            cfg.primeiroEventoMaximoSegundos = 1f;
            cfg.intervaloMinimoSegundos = 1f;
            cfg.intervaloMaximoSegundos = 1f;
            cfg.exigirSemOutroEventoAtivo = false;
            cfg.maximoElementosAtivosNoMundo = 2;
            cfg.distanciaDescarteAtras = 60f;
            cfg.janelaSemRepeticao = 1;

            for (int i = 0; i < cfg.tipos.Length; i++)
            {
                ConfigTipoMarVivo t = cfg.tipos[i];
                bool estrutura = t.tipo == TipoMarVivo.BalsaAbandonada || t.tipo == TipoMarVivo.GarrafaMensagem;
                t.habilitado = estrutura;
                t.maximoSimultaneo = 1;
                t.removeAoExpirarTempo = false;
                t.duracaoMinimaSegundos = 1f;
                t.duracaoMaximaSegundos = 1f;
                t.tempoMaximoVidaNoMundoSegundos = 600f;
                t.distanciaMinimaJogador = 30f;
                t.distanciaMaximaJogador = 45f;
                t.anguloMaximoFrenteGraus = 10f;
                cfg.tipos[i] = t;
            }

            var logica = new LogicaMarVivo(cfg, 10u);
            int saisParaTras = 0;
            logica.ElementoSaiu += (_, motivo) =>
            {
                if (motivo == MotivoSaidaMarVivo.FicouParaTras) saisParaTras++;
            };

            ContextoMarVivo ctx = CriarContextoMarAberto(ato: 1, z: 0d, dirX: 0f, dirZ: 1f);
            ctx.jangadaAncorada = true;

            // Jangada parada: gera até encher as 2 vagas e depois barra por limite global.
            for (int i = 0; i < 60; i++)
            {
                ctx.tempoDeJogo += 0.5d;
                logica.Atualizar(0.5f, in ctx);
            }
            Assert.AreEqual(2, logica.QuantidadeAtivos);
            Assert.AreEqual(MotivoBloqueioMarVivo.LimiteGlobalAtingido, logica.UltimoMotivoBloqueio);

            // Caso que vale: jangada navega adiante, elementos ficam para trás e liberam as vagas.
            ctx.jangadaAncorada = false;
            for (int i = 0; i < 25; i++)
            {
                ctx.tempoDeJogo += 1d;
                ctx.jangadaZ += 8d; // avança 200 m -> tudo que estava a 30..45 m fica para trás (< -60 m)
                logica.Atualizar(1f, in ctx);
            }
            Assert.GreaterOrEqual(saisParaTras, 2, "o que ficou para trás deve sumir e liberar a vaga");
        }

        [Test]
        public void ProximidadeJogadorEIlhas_BarraDentroDeIlhaOuPerto_EValidaCorredorLivre()
        {
            ConfiguracaoMarVivo cfg = ConfiguracaoMarVivo.CriarPadrao();
            cfg.primeiroEventoMinimoSegundos = 1f;
            cfg.primeiroEventoMaximoSegundos = 1f;
            cfg.intervaloMinimoSegundos = 2f;
            cfg.intervaloMaximoSegundos = 2f;
            cfg.janelaSemRepeticao = 1;
            cfg.tentativasPosicao = 12;

            for (int i = 0; i < cfg.tipos.Length; i++)
            {
                ConfigTipoMarVivo t = cfg.tipos[i];
                if (t.tipo == TipoMarVivo.Cardume || t.tipo == TipoMarVivo.Baleia)
                {
                    t.habilitado = true;
                    t.duracaoMinimaSegundos = 1f;
                    t.duracaoMaximaSegundos = 1f;
                }
                else t.habilitado = false;
                cfg.tipos[i] = t;
            }

            // 1) Caso que barra: jangada perto demais de uma ilha (fora de mar aberto).
            var pertoIlha = new LogicaMarVivo(cfg, 3u);
            ContextoMarVivo ctx = CriarContextoMarAberto(ato: 2, x: 0d, z: 0d);
            ctx.ilhas = new[] { new IlhaMarVivo(50d, 0d, 30f) }; // limite mar aberto = 30 + 60 = 90 m
            ctx.quantidadeIlhas = 1;
            for (int i = 0; i < 20; i++)
            {
                ctx.tempoDeJogo += 0.5d;
                pertoIlha.Atualizar(0.5f, in ctx);
            }
            Assert.AreEqual(0, pertoIlha.QuantidadeAtivos);
            Assert.AreEqual(MotivoBloqueioMarVivo.ForaDeMarAberto, pertoIlha.UltimoMotivoBloqueio);

            // 2) Caso que barra: jangada em mar aberto, mas anel de ilhas bloqueia toda a faixa de 60..90 m.
            var cercado = new LogicaMarVivo(cfg, 3u);
            ctx.ilhas = new[]
            {
                new IlhaMarVivo(0d, 100d, 60f),
                new IlhaMarVivo(100d, 0d, 60f),
                new IlhaMarVivo(0d, -100d, 60f),
                new IlhaMarVivo(-100d, 0d, 60f),
                new IlhaMarVivo(75d, 75d, 60f),
                new IlhaMarVivo(-75d, 75d, 60f),
                new IlhaMarVivo(75d, -75d, 60f),
                new IlhaMarVivo(-75d, -75d, 60f),
            };
            ctx.quantidadeIlhas = ctx.ilhas.Length;
            // Ajusta margem de mar aberto menor que 100 - 60 = 40 m para testar especificamente a rejeição do ponto de spawn.
            ConfiguracaoMarVivo cfgCercado = cfg;
            cfgCercado.margemMarAbertoIlha = 20f;
            cercado = new LogicaMarVivo(cfgCercado, 3u);
            for (int i = 0; i < 10; i++)
            {
                ctx.tempoDeJogo += 0.5d;
                cercado.Atualizar(0.5f, in ctx);
            }
            Assert.AreEqual(0, cercado.QuantidadeAtivos);
            Assert.AreEqual(MotivoBloqueioMarVivo.SemEspacoLivre, cercado.UltimoMotivoBloqueio);

            // 3) Caso que vale: 1 ilha grande à frente + jogador extra na água; tudo surge fora da ilha e longe de ambos.
            var livre = new LogicaMarVivo(cfg, 77u);
            var surgidos = new List<ElementoMarVivo>();
            livre.ElementoSurgiu += e => surgidos.Add(e);
            ctx.ilhas = new[] { new IlhaMarVivo(0d, 100d, 40f) };
            ctx.quantidadeIlhas = 1;
            ctx.jogadores = new[]
            {
                new PosicaoJogadorMarVivo(0d, 0d),
                new PosicaoJogadorMarVivo(45d, 0d)
            };
            ctx.quantidadeJogadores = 2;

            for (int i = 0; i < 60; i++)
            {
                ctx.tempoDeJogo += 0.5d;
                livre.Atualizar(0.5f, in ctx);
            }

            Assert.Greater(surgidos.Count, 3);
            for (int i = 0; i < surgidos.Count; i++)
            {
                ElementoMarVivo e = surgidos[i];
                double distIlha = Math.Sqrt(e.x * e.x + (e.z - 100d) * (e.z - 100d));
                double distJog1 = Math.Sqrt(e.x * e.x + e.z * e.z);
                double distJog2 = Math.Sqrt((e.x - 45d) * (e.x - 45d) + e.z * e.z);
                Assert.GreaterOrEqual(distIlha, 40d + 35d - 0.01d, "não pode surgir dentro ou perto da ilha");
                Assert.GreaterOrEqual(distJog1, 60d - 0.01d, "não pode surgir perto demais do jogador 1");
                Assert.GreaterOrEqual(distJog2, 60d - 0.01d, "não pode surgir perto demais do jogador 2");
            }
        }

        [Test]
        public void ElegibilidadeContextual_Amanhecer_Espantalho_Grelha_Garrafa()
        {
            ConfiguracaoMarVivo cfg = ConfiguracaoMarVivo.CriarPadrao();
            // Neblina só no amanhecer.
            for (int i = 0; i < cfg.tipos.Length; i++)
            {
                ConfigTipoMarVivo t = cfg.tipos[i];
                t.habilitado = t.tipo == TipoMarVivo.NeblinaAmanhecer;
                cfg.tipos[i] = t;
            }
            var soNeblina = new LogicaMarVivo(cfg, 1u);
            ContextoMarVivo ctx = CriarContextoMarAberto(hora: 0.50f); // meio-dia
            Assert.IsFalse(soNeblina.TentarForcar(TipoMarVivo.NeblinaAmanhecer, in ctx, out _), "neblina não pode surgir ao meio-dia");
            ctx.horaDoDia = 0.25f; // amanhecer
            Assert.IsTrue(soNeblina.TentarForcar(TipoMarVivo.NeblinaAmanhecer, in ctx, out _), "neblina deve surgir ao amanhecer");

            // Aves na horta: espantalho bloqueia antes e resolve se já estiver ativo.
            ConfiguracaoMarVivo cfgAves = ConfiguracaoMarVivo.CriarPadrao();
            var aves = new LogicaMarVivo(cfgAves, 2u);
            ctx.hortasExpostas = 0;
            Assert.IsFalse(aves.TentarForcar(TipoMarVivo.AvesHorta, in ctx, out _), "sem horta exposta (ou com espantalho), aves não atacam");
            ctx.hortasExpostas = 1;
            Assert.IsTrue(aves.TentarForcar(TipoMarVivo.AvesHorta, in ctx, out _));
            Assert.AreEqual(1, aves.QuantidadeAtivos);
            MotivoSaidaMarVivo motivoSaida = MotivoSaidaMarVivo.Concluido;
            aves.ElementoSaiu += (_, m) => motivoSaida = m;
            Assert.AreEqual(1, aves.ResolverAvesPorEspantalho());
            Assert.AreEqual(0, aves.QuantidadeAtivos);
            Assert.AreEqual(MotivoSaidaMarVivo.ResolvidoPorEspantalho, motivoSaida);

            // Ave na grelha: exige comida na grelha.
            ctx.grelhasComComida = 0;
            Assert.IsFalse(aves.TentarForcar(TipoMarVivo.AveGrelha, in ctx, out _));
            ctx.grelhasComComida = 1;
            Assert.IsTrue(aves.TentarForcar(TipoMarVivo.AveGrelha, in ctx, out _));

            // Garrafa com mensagem: só traz bilhete se houver bilhetes disponíveis.
            cfg.chanceBilheteNaGarrafa = 1f;
            var garrafa = new LogicaMarVivo(cfg, 3u);
            ctx.bilhetesDisponiveis = 0;
            Assert.IsTrue(garrafa.TentarForcar(TipoMarVivo.GarrafaMensagem, in ctx, out ElementoMarVivo gSem));
            Assert.IsFalse(gSem.trazBilhete);
            garrafa.ConcluirElemento(gSem.id);
            ctx.bilhetesDisponiveis = 2;
            Assert.IsTrue(garrafa.TentarForcar(TipoMarVivo.GarrafaMensagem, in ctx, out ElementoMarVivo gCom));
            Assert.IsTrue(gCom.trazBilhete);
        }

        [Test]
        public void OrcamentoTensao_BloqueiaDuranteEventoRespiroEMarcoGarantido_ELiberaDepois()
        {
            ConfiguracaoMarVivo cfg = ConfiguracaoMarVivo.CriarPadrao();
            cfg.primeiroEventoMinimoSegundos = 10f;
            cfg.primeiroEventoMaximoSegundos = 10f;
            cfg.adiamentoSeBloqueadoSegundos = 5f;
            cfg.margemAntesMarcoGarantidoSegundos = 30f;

            var orcamento = new OrcamentoTensao(180d);
            Assert.IsTrue(orcamento.ConfirmarInicio(EventoTensao.Navio, 0d));

            var logica = new LogicaMarVivo(cfg, 11u);
            ContextoMarVivo ctx = CriarContextoMarAberto(tempo: 0d);
            ctx.orcamento = orcamento;

            // 1) Evento grande ativo (Navio) barra o mar vivo.
            for (int i = 0; i < 20; i++)
            {
                ctx.tempoDeJogo += 1d;
                logica.Atualizar(1f, in ctx);
            }
            Assert.AreEqual(0, logica.QuantidadeAtivos);
            Assert.AreEqual(MotivoBloqueioMarVivo.EventoGrandeAtivo, logica.UltimoMotivoBloqueio);

            // 2) Encerra em 25 s -> ProximoInicioPermitido = max(25 + 180, 60) = 205 s. Durante respiro, barra.
            Assert.IsTrue(orcamento.Encerrar(EventoTensao.Navio, 25d));
            for (int i = 0; i < 170; i++)
            {
                ctx.tempoDeJogo += 1d;
                logica.Atualizar(1f, in ctx);
            }
            Assert.AreEqual(0, logica.QuantidadeAtivos, "ainda dentro do respiro do OrcamentoTensao");
            Assert.AreEqual(MotivoBloqueioMarVivo.EventoGrandeAtivo, logica.UltimoMotivoBloqueio);

            // 3) Marco garantido iminente também barra antes de liberar.
            ctx.pedidosTensao = new[]
            {
                new PedidoTensao
                {
                    evento = EventoTensao.Aviao,
                    liberado = true,
                    garantido = true,
                    agendado = 220d,
                    prazo = 220d,
                    duracaoPrevista = 60d
                }
            };
            ctx.quantidadePedidosTensao = 1;
            for (int i = 0; i < 20; i++)
            {
                ctx.tempoDeJogo += 1d;
                logica.Atualizar(1f, in ctx);
            }
            Assert.AreEqual(0, logica.QuantidadeAtivos, "marco garantido iminente deve barrar");

            // 4) Caso que vale: sem marco pendente e após o respiro, mar vivo dispara normalmente.
            ctx.quantidadePedidosTensao = 0;
            for (int i = 0; i < 20; i++)
            {
                ctx.tempoDeJogo += 1d;
                logica.Atualizar(1f, in ctx);
            }
            Assert.AreEqual(1, logica.QuantidadeAtivos);
        }

        [Test]
        public void OrigemFlutuante_RecentrarDezQuilometrosNaoMudaNada()
        {
            ConfiguracaoMarVivo cfg = ConfiguracaoMarVivo.CriarPadrao();
            var semRecentrar = new LogicaMarVivo(cfg, 88u);
            var comRecentrar = new LogicaMarVivo(cfg, 88u);

            var seqSem = new List<ElementoMarVivo>();
            var seqCom = new List<ElementoMarVivo>();
            semRecentrar.ElementoSurgiu += e => seqSem.Add(e);
            comRecentrar.ElementoSurgiu += e => seqCom.Add(e);

            var origem = new OrigemMundo();
            Vector3 jangadaLocal = Vector3.zero;
            Vector3 ilhaLocal = new Vector3(450f, 0f, 3200f);

            var ilhasSem = new[] { new IlhaMarVivo(450d, 3200d, 40f) };
            var ilhasCom = new IlhaMarVivo[1];

            const float dt = 1f / 30f;
            const double velocidade = 5d;
            for (int i = 0; i < 65000; i++) // > 10 km a 5 m/s em ~2166 s
            {
                double t = (i + 1) * (double)dt;
                double absZ = velocidade * t;

                var ctxSem = CriarContextoMarAberto(tempo: t, hora: 0.25f, ato: 3, x: 0d, z: absZ);
                ctxSem.ilhas = ilhasSem;
                ctxSem.quantidadeIlhas = 1;
                semRecentrar.Atualizar(dt, in ctxSem);

                jangadaLocal.z += (float)(velocidade * dt);
                if (jangadaLocal.sqrMagnitude > 1000f * 1000f)
                {
                    var deslocamento = new Vector3(-jangadaLocal.x, 0f, -jangadaLocal.z);
                    jangadaLocal += deslocamento;
                    ilhaLocal += deslocamento;
                    origem.Acumular(deslocamento);
                }

                origem.ParaAbsoluta(jangadaLocal, out double jx, out double jz);
                origem.ParaAbsoluta(ilhaLocal, out double ix, out double iz);
                ilhasCom[0] = new IlhaMarVivo(ix, iz, 40f);

                var ctxCom = CriarContextoMarAberto(tempo: t, hora: 0.25f, ato: 3, x: jx, z: jz);
                ctxCom.ilhas = ilhasCom;
                ctxCom.quantidadeIlhas = 1;
                comRecentrar.Atualizar(dt, in ctxCom);
            }

            Assert.GreaterOrEqual(seqSem.Count, 5);
            Assert.AreEqual(seqSem.Count, seqCom.Count);
            for (int i = 0; i < seqSem.Count; i++)
            {
                Assert.AreEqual(seqSem[i].tipo, seqCom[i].tipo);
                Assert.AreEqual(seqSem[i].x, seqCom[i].x, 0.05d);
                Assert.AreEqual(seqSem[i].z, seqCom[i].z, 0.05d);
            }
        }

        [Test]
        public void FrameRate30Vs60_ResultadoIdentico()
        {
            ConfiguracaoMarVivo cfg = ConfiguracaoMarVivo.CriarPadrao();
            var fps30 = new LogicaMarVivo(cfg, 2026u);
            var fps60 = new LogicaMarVivo(cfg, 2026u);

            var seq30 = SimularSequenciaComMovimento(fps30, 1800d, 1f / 30f);
            var seq60 = SimularSequenciaComMovimento(fps60, 1800d, 1f / 60f);

            Assert.That(seq30.Count, Is.InRange(5, 7));
            Assert.AreEqual(seq30.Count, seq60.Count);
            for (int i = 0; i < seq30.Count; i++)
            {
                Assert.AreEqual(seq30[i].tipo, seq60[i].tipo);
                Assert.AreEqual(seq30[i].x, seq60[i].x, 1e-6d);
                Assert.AreEqual(seq30[i].z, seq60[i].z, 1e-6d);
                Assert.AreEqual(seq30[i].quantidadeVisual, seq60[i].quantidadeVisual);
            }
            Assert.AreEqual(fps30.SegundosAteProximoDisparo, fps60.SegundosAteProximoDisparo, 1e-9d);
        }

        [Test]
        public void DtZeroNegativoNaNInfinitoEEnorme_EEntradasInvalidas_NaoQuebramNada()
        {
            ConfiguracaoMarVivo cfg = ConfiguracaoMarVivo.CriarPadrao();
            var logica = new LogicaMarVivo(cfg, 19u);
            ContextoMarVivo ctx = CriarContextoMarAberto(ato: 99);
            ctx.ilhas = null;
            ctx.quantidadeIlhas = 5;
            ctx.jogadores = null;
            ctx.quantidadeJogadores = 4;

            logica.Atualizar(0f, in ctx);
            logica.Atualizar(-5f, in ctx);
            logica.Atualizar(float.NaN, in ctx);
            logica.Atualizar(float.PositiveInfinity, in ctx);
            logica.Atualizar(float.NegativeInfinity, in ctx);

            double antes = logica.SegundosAteProximoDisparo;
            Assert.IsFalse(double.IsNaN(antes));

            // dt enorme não trava em loop e limita com segurança
            ctx.tempoDeJogo = 100d;
            logica.Atualizar(1e9f, in ctx);
            logica.Atualizar(float.MaxValue, in ctx);
            Assert.IsFalse(double.IsNaN(logica.SegundosAteProximoDisparo));

            // Coordenadas inválidas no contexto são rejeitadas sem alterar ativos com NaN
            ctx.jangadaX = double.NaN;
            logica.Atualizar(0.5f, in ctx);
            Assert.AreEqual(MotivoBloqueioMarVivo.DadosInvalidos, logica.UltimoMotivoBloqueio);

            // Direção nula e hora/raio NaN não propagam NaN
            ctx = CriarContextoMarAberto(tempo: 500d, hora: float.NaN, ato: -3, dirX: 0f, dirZ: 0f);
            ctx.raioJangada = float.NaN;
            ctx.ilhas = new[] { new IlhaMarVivo(1000d, 1000d, float.NaN) };
            ctx.quantidadeIlhas = 1;
            for (int i = 0; i < 400; i++)
            {
                ctx.tempoDeJogo += 0.5d;
                logica.Atualizar(0.5f, in ctx);
            }
            for (int i = 0; i < logica.QuantidadeAtivos; i++)
            {
                ElementoMarVivo e = logica.ObterAtivo(i);
                Assert.IsFalse(double.IsNaN(e.x) || double.IsInfinity(e.x));
                Assert.IsFalse(double.IsNaN(e.z) || double.IsInfinity(e.z));
            }
        }

        [Test]
        public void AtualizacaoSemAlocacao_ZeroLixoPorQuadro()
        {
            ConfiguracaoMarVivo cfg = ConfiguracaoMarVivo.CriarPadrao();
            cfg.primeiroEventoMinimoSegundos = 2f;
            cfg.primeiroEventoMaximoSegundos = 2f;
            cfg.intervaloMinimoSegundos = 4f;
            cfg.intervaloMaximoSegundos = 4f;
            cfg.distanciaDescarteAtras = 20f;
            for (int i = 0; i < cfg.tipos.Length; i++)
            {
                ConfigTipoMarVivo t = cfg.tipos[i];
                t.duracaoMinimaSegundos = 2f;
                t.duracaoMaximaSegundos = 2f;
                t.tempoMaximoVidaNoMundoSegundos = 3f;
                cfg.tipos[i] = t;
            }

            var logica = new LogicaMarVivo(cfg, 777u);
            var orcamento = new OrcamentoTensao(180d);
            var jogadores = new[] { new PosicaoJogadorMarVivo(0d, 0d) };
            var ilhas = new[] { new IlhaMarVivo(1000d, 1000d, 35f) };
            var pedidos = new[]
            {
                new PedidoTensao
                {
                    evento = EventoTensao.Navio,
                    liberado = true,
                    garantido = true,
                    agendado = 100000d,
                    prazo = 100000d,
                    duracaoPrevista = 60d
                }
            };

            int surgimentos = 0;
            int saidas = 0;
            logica.ElementoSurgiu += _ => surgimentos++;
            logica.ElementoSaiu += (e, m) => saidas++;

            ContextoMarVivo ctx = CriarContextoMarAberto(ato: 3);
            ctx.orcamento = orcamento;
            ctx.jogadores = jogadores;
            ctx.quantidadeJogadores = 1;
            ctx.ilhas = ilhas;
            ctx.quantidadeIlhas = 1;
            ctx.pedidosTensao = pedidos;
            ctx.quantidadePedidosTensao = 1;

            Action rodada = () =>
            {
                for (int i = 0; i < 600; i++)
                {
                    ctx.tempoDeJogo += 1d / 30d;
                    ctx.jangadaZ += 0.5d;
                    jogadores[0] = new PosicaoJogadorMarVivo(ctx.jangadaX, ctx.jangadaZ);
                    logica.Atualizar(1f / 30f, in ctx);
                }
            };

            // Aquece antes de medir (regra do ContadorLixo no editor)
            ContadorLixo.Alocacoes(rodada);
            surgimentos = 0;
            saidas = 0;
            int lixo = ContadorLixo.Alocacoes(rodada);
            Assert.AreEqual(0, lixo, "Atualizar do LogicaMarVivo não pode alocar memória por quadro");
            Assert.Greater(surgimentos, 0, "a medição precisa exercitar disparos reais");
            Assert.Greater(saidas, 0, "a medição precisa exercitar saídas reais");
        }

        private static List<ElementoMarVivo> SimularSequencia(LogicaMarVivo logica, int passos, float dt, int ato)
        {
            var lista = new List<ElementoMarVivo>();
            logica.ElementoSurgiu += e => lista.Add(e);
            ContextoMarVivo ctx = CriarContextoMarAberto(hora: 0.25f, ato: ato);
            for (int i = 0; i < passos; i++)
            {
                ctx.tempoDeJogo += dt;
                ctx.jangadaZ += 1.2d * dt;
                logica.Atualizar(dt, in ctx);
            }
            return lista;
        }

        private static List<ElementoMarVivo> SimularSequenciaComMovimento(LogicaMarVivo logica, double duracaoTotal, float dt)
        {
            var lista = new List<ElementoMarVivo>();
            logica.ElementoSurgiu += e => lista.Add(e);
            ContextoMarVivo ctx = CriarContextoMarAberto(hora: 0.25f, ato: 2);
            int passos = (int)Math.Round(duracaoTotal / dt);
            for (int i = 0; i < passos; i++)
            {
                double t = (i + 1) * (double)dt;
                ctx.tempoDeJogo = t;
                ctx.jangadaZ = 1.0d * t;
                logica.Atualizar(dt, in ctx);
            }
            return lista;
        }
    }
}
