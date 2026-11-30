using System;
using Jogo.Core;
using Jogo.Qualidade;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>V3-01: prioridade, permanência mínima, crossfade de potência constante, silêncio, pausa, volume e 0 lixo.</summary>
    public class LogicaMusicaTestes
    {
        private static ConfigMusica ConfigTeste(
            float crossfade = 2.5f,
            float permanencia = 8f,
            float silencioMin = 120f,
            float silencioMax = 180f,
            float escala = 0.55f,
            float fadeUrgente = 0.4f,
            float fadeCalmo = 0f)
        {
            return new ConfigMusica
            {
                duracaoCrossfade = crossfade,
                permanenciaMinima = permanencia,
                silencioCalmoMinimo = silencioMin,
                silencioCalmoMaximo = silencioMax,
                escalaVolume = escala,
                fadeEntradaUrgente = fadeUrgente,
                fadeEntradaCalmo = fadeCalmo,
            };
        }

        private static void Avancar(
            LogicaMusica logica,
            in ContextoMusica ctx,
            float segundos,
            int fps = 60,
            bool pausado = false,
            float volumeMusica = 1f,
            bool mudo = false)
        {
            int passos = Mathf.Max(1, Mathf.RoundToInt(segundos * fps));
            float dt = segundos / passos;
            for (int i = 0; i < passos; i++)
                logica.Atualizar(dt, in ctx, pausado, volumeMusica, mudo);
        }

        // ---------- 1. Estados e prioridades ----------

        [Test]
        public void Prioridades_FinalEChefeVencemPerigoQueVenceIlhaQueVenceCalmo()
        {
            var calmoDia = new ContextoMusica();
            var calmoNoite = new ContextoMusica { ehNoite = true };
            var ilhaNoite = new ContextoMusica { ehNoite = true, emIlha = true };
            var perigoNaIlha = new ContextoMusica { ehNoite = true, emIlha = true, emPerigo = true };
            var chefeEmPerigo = new ContextoMusica { ehNoite = true, emIlha = true, emPerigo = true, emChefe = true };
            var finalComTudo = new ContextoMusica { ehNoite = true, emIlha = true, emPerigo = true, emChefe = true, emFinal = true };

            Assert.AreEqual(EstadoMusica.CalmoDia, LogicaMusica.ResolverEstado(in calmoDia));
            Assert.AreEqual(EstadoMusica.CalmoNoite, LogicaMusica.ResolverEstado(in calmoNoite));
            Assert.AreEqual(EstadoMusica.Ilha, LogicaMusica.ResolverEstado(in ilhaNoite));
            Assert.AreEqual(EstadoMusica.Perigo, LogicaMusica.ResolverEstado(in perigoNaIlha));
            Assert.AreEqual(EstadoMusica.Chefe, LogicaMusica.ResolverEstado(in chefeEmPerigo));
            Assert.AreEqual(EstadoMusica.Final, LogicaMusica.ResolverEstado(in finalComTudo));

            // Caso que barra: noite ou ilha não rebaixam Perigo nem Chefe.
            Assert.AreNotEqual(EstadoMusica.Ilha, LogicaMusica.ResolverEstado(in perigoNaIlha));
            Assert.AreNotEqual(EstadoMusica.Perigo, LogicaMusica.ResolverEstado(in chefeEmPerigo));
            Assert.Greater(LogicaMusica.Prioridade(EstadoMusica.Final), LogicaMusica.Prioridade(EstadoMusica.Perigo));
            Assert.Greater(LogicaMusica.Prioridade(EstadoMusica.Chefe), LogicaMusica.Prioridade(EstadoMusica.Perigo));
            Assert.Greater(LogicaMusica.Prioridade(EstadoMusica.Perigo), LogicaMusica.Prioridade(EstadoMusica.Ilha));
            Assert.Greater(LogicaMusica.Prioridade(EstadoMusica.Ilha), LogicaMusica.Prioridade(EstadoMusica.CalmoNoite));
            Assert.AreEqual(LogicaMusica.Prioridade(EstadoMusica.CalmoDia), LogicaMusica.Prioridade(EstadoMusica.CalmoNoite));
        }

        // ---------- 2. Permanência mínima ----------

        [Test]
        public void PermanenciaMinima_BarraTrocaRapida_ELiberaQuandoCompleta()
        {
            var logica = new LogicaMusica(ConfigTeste(crossfade: 2f, permanencia: 8f, fadeCalmo: 0f));
            var dia = new ContextoMusica();
            var noite = new ContextoMusica { ehNoite = true };
            var ilha = new ContextoMusica { emIlha = true };

            logica.Atualizar(0.016f, in dia, false, 1f, false);
            Assert.AreEqual(EstadoMusica.CalmoDia, logica.EstadoAtual);

            // Antes de 8 s, tentar mudar para CalmoNoite ou Ilha deve ser barrado.
            Avancar(logica, in noite, 5f);
            Assert.AreEqual(EstadoMusica.CalmoDia, logica.EstadoAtual, "noite não fura permanência mínima");
            Assert.IsFalse(logica.EmCrossfade);

            Avancar(logica, in ilha, 2.5f); // acumulado ~7.516 s (< 8 s)
            Assert.AreEqual(EstadoMusica.CalmoDia, logica.EstadoAtual, "ilha ainda deve aguardar completar 8 s");

            // Ao completar os 8 s, a troca para Ilha acontece.
            Avancar(logica, in ilha, 1f);
            Assert.AreEqual(EstadoMusica.Ilha, logica.EstadoAtual);
            Assert.IsTrue(logica.EmCrossfade);
        }

        [Test]
        public void PermanenciaMinima_UrgenteFuraNaHora_ESaidaDePerigoRespeitaPermanencia()
        {
            var logica = new LogicaMusica(ConfigTeste(crossfade: 2f, permanencia: 8f, fadeCalmo: 0f));
            var dia = new ContextoMusica();
            var perigo = new ContextoMusica { emPerigo = true };
            var chefe = new ContextoMusica { emPerigo = true, emChefe = true };

            logica.Atualizar(0.016f, in dia, false, 1f, false);
            Assert.AreEqual(EstadoMusica.CalmoDia, logica.EstadoAtual);

            // 1 s depois (muito antes dos 8 s), entra Perigo: precisa furar na hora.
            Avancar(logica, in dia, 1f);
            logica.Atualizar(0.016f, in perigo, false, 1f, false);
            Assert.AreEqual(EstadoMusica.Perigo, logica.EstadoAtual, "Perigo deve entrar na hora");

            // Logo depois o perigo cessa antes dos 8 s: saída para CalmoDia é barrada para evitar flicker.
            Avancar(logica, in dia, 4f);
            Assert.AreEqual(EstadoMusica.Perigo, logica.EstadoAtual, "não deve sair de Perigo antes da permanência mínima");

            // Chefe tem prioridade maior que Perigo e fura imediatamente.
            logica.Atualizar(0.016f, in chefe, false, 1f, false);
            Assert.AreEqual(EstadoMusica.Chefe, logica.EstadoAtual, "Chefe vence Perigo na hora");

            // Mesmo voltando para CalmoDia, Chefe segura até completar permanência mínima.
            Avancar(logica, in dia, 5f);
            Assert.AreEqual(EstadoMusica.Chefe, logica.EstadoAtual);
            Avancar(logica, in dia, 3.5f);
            Assert.AreEqual(EstadoMusica.CalmoDia, logica.EstadoAtual);
        }

        // ---------- 3. Crossfade de potência constante e máximo 2 fontes ----------

        [Test]
        public void Crossfade_MantemPotenciaConstanteENoMaximoDuasFontes()
        {
            var logica = new LogicaMusica(ConfigTeste(crossfade: 2.5f, permanencia: 0f, fadeCalmo: 0f));
            var dia = new ContextoMusica();
            var ilha = new ContextoMusica { emIlha = true };

            logica.Atualizar(0.016f, in dia, false, 1f, false);
            Assert.AreEqual(1, logica.FontesTocando);

            int passos = 150; // 2.5 s a 60 fps
            float dt = 2.5f / passos;
            bool passouPeloMeio = false;

            for (int i = 0; i < passos; i++)
            {
                logica.Atualizar(dt, in ilha, false, 1f, false);
                Assert.LessOrEqual(logica.FontesAtivas, LogicaMusica.MaximoFontes);
                Assert.LessOrEqual(logica.FontesTocando, LogicaMusica.MaximoFontes);

                float g0 = logica.Fonte(0).ganho;
                float g1 = logica.Fonte(1).ganho;
                float somaPotencia = g0 * g0 + g1 * g1;
                Assert.AreEqual(1f, somaPotencia, 1e-4f, $"soma de potência deve ser 1 no passo {i}");

                if (i == passos / 2)
                {
                    passouPeloMeio = true;
                    Assert.IsTrue(logica.EmCrossfade, "antes do fim dos 2,5 s ainda está em crossfade");
                    Assert.AreEqual(0.7071f, g0, 0.02f);
                    Assert.AreEqual(0.7071f, g1, 0.02f);
                }
            }

            Assert.IsTrue(passouPeloMeio);
            Assert.IsFalse(logica.EmCrossfade);
            Assert.AreEqual(1, logica.FontesAtivas);
            Assert.AreEqual(1, logica.FontesTocando);
            Assert.IsFalse(logica.Fonte(0).ativa);
            Assert.AreEqual(0f, logica.Fonte(0).ganho, 1e-5f);
            Assert.IsTrue(logica.Fonte(1).ativa);
            Assert.AreEqual(EstadoMusica.Ilha, logica.Fonte(1).estado);
            Assert.AreEqual(1f, logica.Fonte(1).ganho, 1e-5f);
        }

        // ---------- 4. Mudança no meio do crossfade sem pulo de volume ----------

        [Test]
        public void MudancaNoMeioDoCrossfade_VoltandoParaFonteSaindo_NaoDaPulo()
        {
            var logica = new LogicaMusica(ConfigTeste(crossfade: 2.5f, permanencia: 0f, fadeCalmo: 0f));
            var dia = new ContextoMusica();
            var ilha = new ContextoMusica { emIlha = true };

            logica.Atualizar(0.016f, in dia, false, 1f, false);
            int geracaoDiaInicial = logica.Fonte(0).geracao;

            float dt = 1f / 60f;
            float g0Anterior = logica.Fonte(0).ganho;
            float g1Anterior = logica.Fonte(1).ganho;
            float maxDeltaPermitido = (Mathf.PI * 0.5f) * (dt / 2.5f) + 1e-4f;

            // Avança 40% do crossfade (1.0 s).
            for (int i = 0; i < 60; i++)
            {
                logica.Atualizar(dt, in ilha, false, 1f, false);
                Assert.AreEqual(1f, SqrMag(logica), 1e-4f);
                Assert.LessOrEqual(Mathf.Abs(logica.Fonte(0).ganho - g0Anterior), maxDeltaPermitido);
                Assert.LessOrEqual(Mathf.Abs(logica.Fonte(1).ganho - g1Anterior), maxDeltaPermitido);
                g0Anterior = logica.Fonte(0).ganho;
                g1Anterior = logica.Fonte(1).ganho;
            }

            // No meio da troca, volta para CalmoDia.
            for (int i = 0; i < 120; i++)
            {
                logica.Atualizar(dt, in dia, false, 1f, false);
                Assert.LessOrEqual(logica.FontesAtivas, 2);
                Assert.AreEqual(1f, SqrMag(logica), 1e-4f);
                Assert.LessOrEqual(Mathf.Abs(logica.Fonte(0).ganho - g0Anterior), maxDeltaPermitido, "sem pulo na fonte 0");
                Assert.LessOrEqual(Mathf.Abs(logica.Fonte(1).ganho - g1Anterior), maxDeltaPermitido, "sem pulo na fonte 1");
                g0Anterior = logica.Fonte(0).ganho;
                g1Anterior = logica.Fonte(1).ganho;
            }

            Assert.IsFalse(logica.EmCrossfade);
            Assert.AreEqual(EstadoMusica.CalmoDia, logica.EstadoAtual);
            Assert.AreEqual(1f, logica.Fonte(0).ganho, 1e-4f);
            Assert.AreEqual(0f, logica.Fonte(1).ganho, 1e-4f);
            Assert.AreEqual(geracaoDiaInicial, logica.Fonte(0).geracao, "não reinicia a faixa que ainda tocava");
        }

        [TestCase(0.35f, Description = "Antes da metade: libera a fonte que entrava primeiro")]
        [TestCase(0.65f, Description = "Depois da metade: conclui a fonte que saía e troca para o 3o estado")]
        public void MudancaNoMeioDoCrossfade_ParaTerceiroEstado_NaoDaPuloEMantemPotencia(float fracaoAntesDaTroca)
        {
            const float duracao = 2.5f;
            var logica = new LogicaMusica(ConfigTeste(crossfade: duracao, permanencia: 8f, fadeCalmo: 0f));
            var dia = new ContextoMusica();
            var ilha = new ContextoMusica { emIlha = true };
            var perigo = new ContextoMusica { emPerigo = true };

            logica.Atualizar(0.016f, in dia, false, 1f, false);
            Avancar(logica, in dia, 9f); // garante permanência mínima para entrar em Ilha

            float dt = 1f / 60f;
            float maxDeltaPermitido = (Mathf.PI * 0.5f) * (dt / duracao) + 1e-4f;
            float g0Anterior = logica.Fonte(0).ganho;
            float g1Anterior = logica.Fonte(1).ganho;

            int passosAteTroca = Mathf.RoundToInt((duracao * fracaoAntesDaTroca) / dt);
            for (int i = 0; i < passosAteTroca; i++)
            {
                logica.Atualizar(dt, in ilha, false, 1f, false);
                g0Anterior = logica.Fonte(0).ganho;
                g1Anterior = logica.Fonte(1).ganho;
            }

            // Entra o 3º estado (Perigo) no meio do crossfade CalmoDia -> Ilha.
            int passosTotais = Mathf.CeilToInt((duracao * 2.2f) / dt);
            for (int i = 0; i < passosTotais; i++)
            {
                logica.Atualizar(dt, in perigo, false, 1f, false);
                Assert.LessOrEqual(logica.FontesAtivas, 2);
                Assert.LessOrEqual(logica.FontesTocando, 2);
                Assert.AreEqual(1f, SqrMag(logica), 1e-4f, $"potência constante no passo {i}");
                Assert.LessOrEqual(Mathf.Abs(logica.Fonte(0).ganho - g0Anterior), maxDeltaPermitido, $"sem pulo na fonte 0 (passo {i})");
                Assert.LessOrEqual(Mathf.Abs(logica.Fonte(1).ganho - g1Anterior), maxDeltaPermitido, $"sem pulo na fonte 1 (passo {i})");
                g0Anterior = logica.Fonte(0).ganho;
                g1Anterior = logica.Fonte(1).ganho;
            }

            Assert.IsFalse(logica.EmCrossfade);
            Assert.AreEqual(EstadoMusica.Perigo, logica.EstadoAtual);
            Assert.AreEqual(1, logica.FontesTocando);
            EstadoFonteMusica ativa = logica.Fonte(0).ativa ? logica.Fonte(0) : logica.Fonte(1);
            Assert.AreEqual(EstadoMusica.Perigo, ativa.estado);
            Assert.AreEqual(1f, ativa.ganho, 1e-4f);
        }

        // ---------- 5. Silêncio no mar calmo e interrupção imediata ----------

        [Test]
        public void SilencioNoMarCalmo_DuraEntre2E3Minutos_ESoValeParaMarCalmo()
        {
            var logica = new LogicaMusica(ConfigTeste(crossfade: 2f, permanencia: 8f, silencioMin: 120f, silencioMax: 180f, fadeCalmo: 0f));
            var dia = new ContextoMusica();
            var noite = new ContextoMusica { ehNoite = true };

            logica.Atualizar(0.016f, in dia, false, 1f, false);
            int geracaoInicial = logica.Fonte(0).geracao;
            Assert.IsFalse(logica.Fonte(0).emLoop, "faixa de mar calmo não entra em loop");

            // Fim da faixa de CalmoDia -> entra em silêncio entre 120 e 180 s.
            logica.Atualizar(0.016f, in dia, false, 1f, false, faixaPrincipalTerminou: true);
            Assert.IsTrue(logica.EmSilencio);
            Assert.AreEqual(0, logica.FontesTocando);
            Assert.AreEqual(0, logica.FontesAtivas);
            Assert.GreaterOrEqual(logica.SilencioRestante, 120d);
            Assert.LessOrEqual(logica.SilencioRestante, 180d);

            // Caso que barra: durante o silêncio, virar noite NÃO interrompe o silêncio.
            double duracaoSorteada = logica.SilencioRestante;
            Avancar(logica, in noite, (float)duracaoSorteada - 1f, fps: 10);
            Assert.IsTrue(logica.EmSilencio, "mudar de dia para noite não quebra o silêncio");
            Assert.AreEqual(0, logica.FontesTocando);
            Assert.AreEqual(EstadoMusica.CalmoNoite, logica.EstadoAtual, "prepara CalmoNoite para quando voltar");

            // Ao terminar o tempo de silêncio, volta a tocar na nova geração.
            Avancar(logica, in noite, 1.5f, fps: 10);
            Assert.IsFalse(logica.EmSilencio);
            Assert.AreEqual(1, logica.FontesTocando);
            Assert.AreEqual(EstadoMusica.CalmoNoite, logica.Fonte(0).estado);
            Assert.Greater(logica.Fonte(0).geracao, geracaoInicial);
        }

        [TestCase(true, false, Description = "Perigo interrompe silêncio na hora")]
        [TestCase(false, true, Description = "Chefe interrompe silêncio na hora")]
        public void SilencioNoMarCalmo_EInterrompidoNaHoraPorPerigoOuChefe(bool usarPerigo, bool usarChefe)
        {
            var logica = new LogicaMusica(ConfigTeste(crossfade: 2f, permanencia: 8f, silencioMin: 120f, silencioMax: 180f, fadeUrgente: 0.4f, fadeCalmo: 0f));
            var dia = new ContextoMusica();

            logica.Atualizar(0.016f, in dia, false, 1f, false);
            logica.Atualizar(0.016f, in dia, false, 1f, false, faixaPrincipalTerminou: true);
            Assert.IsTrue(logica.EmSilencio);

            // Avança só 10 s dos >= 120 s de silêncio.
            Avancar(logica, in dia, 10f, fps: 10);
            Assert.IsTrue(logica.EmSilencio);

            var ameaca = new ContextoMusica { emPerigo = usarPerigo, emChefe = usarChefe };
            logica.Atualizar(1f / 60f, in ameaca, false, 1f, false);

            Assert.IsFalse(logica.EmSilencio, "ameaça deve cancelar o silêncio imediatamente");
            Assert.AreEqual(usarChefe ? EstadoMusica.Chefe : EstadoMusica.Perigo, logica.EstadoAtual);
            Assert.AreEqual(1, logica.FontesTocando);
            Assert.Greater(logica.Fonte(0).volume, 0f);
            Assert.IsTrue(logica.Fonte(0).emLoop);
        }

        [Test]
        public void EstadosNaoCalmos_UsamLoopENaoEntramEmSilencio()
        {
            var logica = new LogicaMusica(ConfigTeste(crossfade: 0f, permanencia: 0f));
            var ilha = new ContextoMusica { emIlha = true };
            logica.Atualizar(0.016f, in ilha, false, 1f, false);
            Assert.IsTrue(logica.Fonte(0).emLoop);

            logica.Atualizar(0.016f, in ilha, false, 1f, false, faixaPrincipalTerminou: true);
            Assert.IsFalse(logica.EmSilencio, "Ilha/Perigo/Chefe/Final não entram no silêncio do mar calmo");
            Assert.AreEqual(1, logica.FontesTocando);
        }

        // ---------- 6. Pausa do jogo ----------

        [Test]
        public void Pausa_CongelaTempoCrossfadeESilencio_ERetomaDeOndeParou()
        {
            var logica = new LogicaMusica(ConfigTeste(crossfade: 2.5f, permanencia: 0f, fadeCalmo: 0f));
            var dia = new ContextoMusica();
            var ilha = new ContextoMusica { emIlha = true };

            logica.Atualizar(0.016f, in dia, false, 1f, false);
            Avancar(logica, in ilha, 1.25f); // metade do crossfade
            float ganho0Antes = logica.Fonte(0).ganho;
            float ganho1Antes = logica.Fonte(1).ganho;

            // Pausa por 30 s: nada pode avançar, nem trocar estado nem contar tempo.
            var perigo = new ContextoMusica { emPerigo = true };
            Avancar(logica, in perigo, 30f, fps: 30, pausado: true);
            Assert.IsTrue(logica.Pausado);
            Assert.AreEqual(EstadoMusica.Ilha, logica.EstadoAtual, "pausa não processa troca");
            Assert.AreEqual(0, logica.FontesTocando);
            Assert.IsTrue(logica.Fonte(0).pausada);
            Assert.IsTrue(logica.Fonte(1).pausada);
            Assert.AreEqual(ganho0Antes, logica.Fonte(0).ganho, 1e-6f);
            Assert.AreEqual(ganho1Antes, logica.Fonte(1).ganho, 1e-6f);

            // Também congela silêncio quando pausado.
            var logicaSilencio = new LogicaMusica(ConfigTeste(silencioMin: 120f, silencioMax: 120f, fadeCalmo: 0f));
            logicaSilencio.Atualizar(0.016f, in dia, false, 1f, false);
            logicaSilencio.Atualizar(0.016f, in dia, false, 1f, false, faixaPrincipalTerminou: true);
            double silencioAntes = logicaSilencio.SilencioRestante;
            Avancar(logicaSilencio, in dia, 60f, fps: 10, pausado: true);
            Assert.AreEqual(silencioAntes, logicaSilencio.SilencioRestante, 1e-6d);

            // Ao despausar no contexto anterior, termina exatamente o restante do crossfade.
            Avancar(logica, in ilha, 1.25f, fps: 60, pausado: false);
            Assert.IsFalse(logica.Pausado);
            Assert.IsFalse(logica.EmCrossfade);
            Assert.AreEqual(1f, logica.Fonte(1).ganho, 1e-4f);
        }

        // ---------- 7. Volume separado e limites ----------

        [Test]
        public void VolumeMusica_SeparadoEscalaELimites()
        {
            var logica = new LogicaMusica(ConfigTeste(escala: 0.55f, fadeCalmo: 0f));
            var dia = new ContextoMusica();

            logica.Atualizar(0.016f, in dia, false, 1f, false);
            Assert.AreEqual(0.55f, logica.Fonte(0).volume, 1e-5f, "100% da música = ~55% dos efeitos");

            logica.Atualizar(0.016f, in dia, false, 0.5f, false);
            Assert.AreEqual(0.275f, logica.Fonte(0).volume, 1e-5f);

            // Caso que barra: mudo zera o volume mesmo com volumeMusica = 1f (inclusive pausado).
            logica.Atualizar(0.016f, in dia, true, 1f, true);
            Assert.AreEqual(0f, logica.Fonte(0).volume, 1e-6f);

            // Limites e NaN.
            logica.Atualizar(0.016f, in dia, false, -3f, false);
            Assert.AreEqual(0f, logica.Fonte(0).volume, 1e-6f);

            logica.Atualizar(0.016f, in dia, false, 99f, false);
            Assert.AreEqual(0.55f, logica.Fonte(0).volume, 1e-5f);

            logica.Atualizar(0.016f, in dia, false, float.NaN, false);
            Assert.IsFalse(float.IsNaN(logica.Fonte(0).volume));
        }

        // ---------- 8. Equivalência 30 fps vs 60 fps ----------

        [Test]
        public void Simulacao_MesmoResultadoA30EA60Fps()
        {
            ConfigMusica cfg = ConfigTeste(crossfade: 2.5f, permanencia: 8f, silencioMin: 120f, silencioMax: 180f, fadeUrgente: 0.4f, fadeCalmo: 2.5f);
            var a30 = new LogicaMusica(cfg, semente: 42u);
            var a60 = new LogicaMusica(cfg, semente: 42u);

            var dia = new ContextoMusica();
            var ilha = new ContextoMusica { emIlha = true };
            var perigo = new ContextoMusica { emPerigo = true };

            // 1) Fade-in inicial parcial (1 s)
            Avancar(a30, in dia, 1f, 30);
            Avancar(a60, in dia, 1f, 60);
            CompararEstado("após 1 s inicial", a30, a60);

            // 2) Completa fade-in e passa permanência (9 s)
            Avancar(a30, in dia, 9f, 30);
            Avancar(a60, in dia, 9f, 60);
            CompararEstado("após 10 s calmo", a30, a60);

            // 3) Crossfade parcial para Ilha (1.25 s)
            Avancar(a30, in ilha, 1.25f, 30);
            Avancar(a60, in ilha, 1.25f, 60);
            CompararEstado("meio do crossfade Calmo->Ilha", a30, a60);

            // 4) Entra Perigo e estabiliza (10 s)
            Avancar(a30, in perigo, 10f, 30);
            Avancar(a60, in perigo, 10f, 60);
            CompararEstado("Perigo estabilizado", a30, a60);

            // 5) Volta para CalmoDia e estabiliza (4 s)
            Avancar(a30, in dia, 4f, 30);
            Avancar(a60, in dia, 4f, 60);
            CompararEstado("retorno ao CalmoDia", a30, a60);

            // 6) Entra em silêncio e avança 100 s
            a30.Atualizar(1f / 30f, in dia, false, 1f, false, faixaPrincipalTerminou: true);
            a60.Atualizar(1f / 60f, in dia, false, 1f, false, faixaPrincipalTerminou: true);
            Avancar(a30, in dia, 100f, 30);
            Avancar(a60, in dia, 100f, 60);
            CompararEstado("durante silêncio", a30, a60);
            Assert.AreEqual(a30.SilencioRestante, a60.SilencioRestante, 0.05d);
        }

        // ---------- 9. Robustez a dt e config inválidos ----------

        [Test]
        public void DtZeroNegativoNaNOuEnorme_NaoQuebraNemGeraNaN()
        {
            var logica = new LogicaMusica(new ConfigMusica
            {
                duracaoCrossfade = float.NaN,
                permanenciaMinima = -5f,
                silencioCalmoMinimo = 150f,
                silencioCalmoMaximo = 100f, // invertido -> deve igualar ao mínimo
                escalaVolume = float.PositiveInfinity,
                fadeEntradaUrgente = -1f,
                fadeEntradaCalmo = float.NegativeInfinity,
            });
            Assert.GreaterOrEqual(logica.Config.silencioCalmoMaximo, logica.Config.silencioCalmoMinimo);

            var dia = new ContextoMusica();
            var ilha = new ContextoMusica { emIlha = true };

            logica.Atualizar(0f, in dia, false, 1f, false);
            logica.Atualizar(-10f, in dia, false, 1f, false);
            logica.Atualizar(float.NaN, in dia, false, 1f, false);
            logica.Atualizar(float.PositiveInfinity, in dia, false, 1f, false);
            logica.Atualizar(float.NegativeInfinity, in dia, false, 1f, false);

            // Tempo enorme fecha o fade-in e passa permanência sem virar NaN/Infinity.
            logica.Atualizar(100000f, in dia, false, 1f, false);
            Assert.IsFalse(logica.EmCrossfade);
            Assert.AreEqual(1f, logica.Fonte(0).ganho, 1e-5f);

            // dt zero/negativo/NaN durante crossfade não avança o crossfade.
            logica.Atualizar(0f, in ilha, false, 1f, false);
            float g0 = logica.Fonte(0).ganho;
            logica.Atualizar(-2f, in ilha, false, 1f, false);
            logica.Atualizar(float.NaN, in ilha, false, 1f, false);
            Assert.AreEqual(g0, logica.Fonte(0).ganho, 1e-6f);

            // dt enorme fecha o crossfade limpamente.
            logica.Atualizar(float.MaxValue * 0.25f, in ilha, false, 1f, false);
            Assert.IsFalse(logica.EmCrossfade);
            Assert.AreEqual(EstadoMusica.Ilha, logica.EstadoAtual);
            Assert.IsFalse(float.IsNaN(logica.Fonte(1).volume));
            Assert.AreEqual(1f, logica.Fonte(1).ganho, 1e-5f);
        }

        // ---------- 10. Zero alocação por quadro ----------

        [Test]
        public void Atualizar_NaoCriaLixoDeMemoriaPorQuadro()
        {
            var logica = new LogicaMusica(ConfigTeste(crossfade: 2.5f, permanencia: 1f, silencioMin: 2f, silencioMax: 2f, fadeCalmo: 1f));
            var dia = new ContextoMusica();
            var ilha = new ContextoMusica { emIlha = true };
            var perigo = new ContextoMusica { emPerigo = true };

            Action ciclo = () =>
            {
                for (int i = 0; i < 60; i++) logica.Atualizar(1f / 60f, in dia, false, 1f, false);
                for (int i = 0; i < 30; i++) logica.Atualizar(1f / 60f, in ilha, false, 0.8f, false);
                for (int i = 0; i < 90; i++) logica.Atualizar(1f / 60f, in perigo, false, 0.8f, false);
                logica.Atualizar(1f / 60f, in perigo, true, 0.8f, false);
                for (int i = 0; i < 120; i++) logica.Atualizar(1f / 60f, in dia, false, 1f, false);
                logica.Atualizar(1f / 60f, in dia, false, 1f, false, faixaPrincipalTerminou: true);
                for (int i = 0; i < 130; i++) logica.Atualizar(1f / 60f, in dia, false, 1f, false);
            };

            ciclo(); // aquece JIT e caminhos de código
            int alocacoes = ContadorLixo.Alocacoes(ciclo);
            Assert.AreEqual(0, alocacoes, "Atualizar precisa ter 0 alocação por quadro");
        }

        private static float SqrMag(LogicaMusica logica)
        {
            float g0 = logica.Fonte(0).ganho;
            float g1 = logica.Fonte(1).ganho;
            return g0 * g0 + g1 * g1;
        }

        private static void CompararEstado(string momento, LogicaMusica a30, LogicaMusica a60)
        {
            Assert.AreEqual(a30.EstadoAtual, a60.EstadoAtual, momento + ": EstadoAtual");
            Assert.AreEqual(a30.EmSilencio, a60.EmSilencio, momento + ": EmSilencio");
            Assert.AreEqual(a30.EmCrossfade, a60.EmCrossfade, momento + ": EmCrossfade");
            Assert.AreEqual(a30.Fonte(0).ganho, a60.Fonte(0).ganho, 1e-3f, momento + ": ganho fonte 0");
            Assert.AreEqual(a30.Fonte(1).ganho, a60.Fonte(1).ganho, 1e-3f, momento + ": ganho fonte 1");
            Assert.AreEqual(a30.Fonte(0).volume, a60.Fonte(0).volume, 1e-3f, momento + ": volume fonte 0");
            Assert.AreEqual(a30.Fonte(1).volume, a60.Fonte(1).volume, 1e-3f, momento + ": volume fonte 1");
        }
    }
}
