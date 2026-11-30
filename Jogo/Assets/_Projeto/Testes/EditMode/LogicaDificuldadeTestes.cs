using System;
using System.Collections.Generic;
using Jogo.Core;
using Jogo.Qualidade;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    public class LogicaDificuldadeTestes
    {
        [Test]
        public void ModoPadrao_ValeUmEmTudo_EBalanceamentoFicaIdenticoCampoPorCampo()
        {
            ConfiguracaoDificuldade config = ConfiguracaoDificuldade.Padrao;
            MultiplicadoresDificuldade normal = LogicaDificuldade.ObterMultiplicadores(ModoDificuldade.Normal, in config);

            Assert.AreEqual(1f, normal.fome);
            Assert.AreEqual(1f, normal.sede);
            Assert.AreEqual(1f, normal.dano);
            Assert.AreEqual(1f, normal.calor);
            Assert.AreEqual(1f, normal.frequenciaEncontros);
            Assert.AreEqual(0f, normal.fracaoPerdaMochilaAoDesmaiar);

            Balanceamento bal = ScriptableObject.CreateInstance<Balanceamento>();
            try
            {
                float fomeBase = bal.fomePorMinuto;
                float sedeBase = bal.sedePorMinuto;
                float danoFomeSedeBase = bal.danoSemComidaOuAgua;
                float danoJogadorBase = bal.danoMordidaJogador;
                float danoJangadaBase = bal.danoMordidaJangada;
                float primeiroAtaqueBase = bal.primeiroAtaque;
                float intervaloMinBase = bal.intervaloAtaqueMinimo;
                float intervaloMaxBase = bal.intervaloAtaqueMaximo;

                BalanceamentoComDificuldade aplicado = LogicaDificuldade.CalcularBalanceamento(bal, ModoDificuldade.Normal, in config);

                Assert.AreEqual(fomeBase, aplicado.fomePorMinuto);
                Assert.AreEqual(sedeBase, aplicado.sedePorMinuto);
                Assert.AreEqual(danoFomeSedeBase, aplicado.danoSemComidaOuAgua);
                Assert.AreEqual(danoJogadorBase, aplicado.danoMordidaJogador);
                Assert.AreEqual(danoJangadaBase, aplicado.danoMordidaJangada);
                Assert.AreEqual(primeiroAtaqueBase, aplicado.primeiroAtaqueTubarao);
                Assert.AreEqual(intervaloMinBase, aplicado.intervaloAtaqueMinimoTubarao);
                Assert.AreEqual(intervaloMaxBase, aplicado.intervaloAtaqueMaximoTubarao);
                Assert.AreEqual(0f, aplicado.fracaoPerdaMochilaAoDesmaiar);

                // Calcular outros modos nunca pode alterar o ScriptableObject base.
                LogicaDificuldade.CalcularBalanceamento(bal, ModoDificuldade.Dificil, in config);
                LogicaDificuldade.CalcularBalanceamento(bal, ModoDificuldade.Tranquilo, in config);

                Assert.AreEqual(fomeBase, bal.fomePorMinuto);
                Assert.AreEqual(sedeBase, bal.sedePorMinuto);
                Assert.AreEqual(danoFomeSedeBase, bal.danoSemComidaOuAgua);
                Assert.AreEqual(danoJogadorBase, bal.danoMordidaJogador);
                Assert.AreEqual(danoJangadaBase, bal.danoMordidaJangada);
                Assert.AreEqual(primeiroAtaqueBase, bal.primeiroAtaque);
                Assert.AreEqual(intervaloMinBase, bal.intervaloAtaqueMinimo);
                Assert.AreEqual(intervaloMaxBase, bal.intervaloAtaqueMaximo);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(bal);
            }
        }

        [Test]
        public void ModosTranquiloEDificil_AplicamRegrasDaV304()
        {
            ConfiguracaoDificuldade config = ConfiguracaoDificuldade.Padrao;
            MultiplicadoresDificuldade tranquilo = LogicaDificuldade.ObterMultiplicadores(ModoDificuldade.Tranquilo, in config);
            MultiplicadoresDificuldade dificil = LogicaDificuldade.ObterMultiplicadores(ModoDificuldade.Dificil, in config);

            // Tranquilo: fome e sede 50% mais lentas, metade do dano, sem perda de itens.
            Assert.AreEqual(0.5f, tranquilo.fome);
            Assert.AreEqual(0.5f, tranquilo.sede);
            Assert.AreEqual(0.5f, tranquilo.dano);
            Assert.AreEqual(1f, tranquilo.calor);
            Assert.AreEqual(1f, tranquilo.frequenciaEncontros);
            Assert.AreEqual(0f, tranquilo.fracaoPerdaMochilaAoDesmaiar);

            // Difícil: dano +35%, calor e fome mais duros, encontros mais frequentes, perda parcial ao desmaiar.
            Assert.AreEqual(1.35f, dificil.dano);
            Assert.Greater(dificil.fome, 1f);
            Assert.Greater(dificil.calor, 1f);
            Assert.Greater(dificil.frequenciaEncontros, 1f);
            Assert.Greater(dificil.fracaoPerdaMochilaAoDesmaiar, 0f);
            Assert.Less(dificil.fracaoPerdaMochilaAoDesmaiar, 1f);

            // Calor: fora de zona quente permanece 1 mesmo no Difícil; em zona quente fica mais duro.
            Assert.AreEqual(1f, LogicaDificuldade.AjustarMultiplicadorSedeCalor(1f, dificil.calor));
            Assert.Greater(LogicaDificuldade.AjustarMultiplicadorSedeCalor(1.6f, dificil.calor), 1.6f);
            Assert.AreEqual(1.6f, LogicaDificuldade.AjustarMultiplicadorSedeCalor(1.6f, 1f));

            // Encontros: frequência maior reduz o intervalo no Difícil e mantém igual no Tranquilo/Normal.
            Assert.AreEqual(900d, LogicaDificuldade.AjustarIntervaloEncontro(900d, tranquilo.frequenciaEncontros));
            Assert.Less(LogicaDificuldade.AjustarIntervaloEncontro(900d, dificil.frequenciaEncontros), 900d);
        }

        [Test]
        public void ValorDesconhecidoNoSave_ViraOPadraoNormal()
        {
            Assert.AreEqual(ModoDificuldade.Tranquilo, LogicaDificuldade.LerDoSave("tranquilo"));
            Assert.AreEqual(ModoDificuldade.Tranquilo, LogicaDificuldade.LerDoSave("TRANQUILO"));
            Assert.AreEqual(ModoDificuldade.Normal, LogicaDificuldade.LerDoSave("normal"));
            Assert.AreEqual(ModoDificuldade.Dificil, LogicaDificuldade.LerDoSave("dificil"));
            Assert.AreEqual(ModoDificuldade.Dificil, LogicaDificuldade.LerDoSave("Dificil"));

            // Casos que precisam cair no padrão.
            Assert.AreEqual(ModoDificuldade.Normal, LogicaDificuldade.LerDoSave(null));
            Assert.AreEqual(ModoDificuldade.Normal, LogicaDificuldade.LerDoSave(""));
            Assert.AreEqual(ModoDificuldade.Normal, LogicaDificuldade.LerDoSave("   "));
            Assert.AreEqual(ModoDificuldade.Normal, LogicaDificuldade.LerDoSave("pesadelo"));
            Assert.AreEqual(ModoDificuldade.Normal, LogicaDificuldade.LerDoSave("hard"));
            Assert.AreEqual(ModoDificuldade.Normal, LogicaDificuldade.LerDoSave("99"));
            Assert.AreEqual(LogicaDificuldade.IdNormal, LogicaDificuldade.NormalizarId("invalido"));
            Assert.AreEqual(LogicaDificuldade.IdNormal, LogicaDificuldade.ParaId((ModoDificuldade)99));
            Assert.AreEqual(ModoDificuldade.Normal, LogicaDificuldade.LerDoEstado(null));

            var estadoInvalido = new EstadoJogo { dificuldade = "modo_inventado" };
            Assert.AreEqual(ModoDificuldade.Normal, LogicaDificuldade.LerDoEstado(estadoInvalido));
        }

        [Test]
        public void TrocaNoMeioDaPartida_SoPermiteTranquiloENormal_ESoMudaOQueVemDepois()
        {
            // Permitidos: Tranquilo <-> Normal (e manter o mesmo modo válido).
            Assert.IsTrue(LogicaDificuldade.PodeTrocarEmPartida(ModoDificuldade.Normal, ModoDificuldade.Tranquilo));
            Assert.IsTrue(LogicaDificuldade.PodeTrocarEmPartida(ModoDificuldade.Tranquilo, ModoDificuldade.Normal));
            Assert.IsTrue(LogicaDificuldade.PodeTrocarEmPartida(ModoDificuldade.Dificil, ModoDificuldade.Dificil));

            // Barrados: entrar ou sair do Difícil no meio do save, ou modo inválido.
            Assert.IsFalse(LogicaDificuldade.PodeTrocarEmPartida(ModoDificuldade.Normal, ModoDificuldade.Dificil));
            Assert.IsFalse(LogicaDificuldade.PodeTrocarEmPartida(ModoDificuldade.Tranquilo, ModoDificuldade.Dificil));
            Assert.IsFalse(LogicaDificuldade.PodeTrocarEmPartida(ModoDificuldade.Dificil, ModoDificuldade.Normal));
            Assert.IsFalse(LogicaDificuldade.PodeTrocarEmPartida(ModoDificuldade.Dificil, ModoDificuldade.Tranquilo));
            Assert.IsFalse(LogicaDificuldade.PodeTrocarEmPartida(ModoDificuldade.Normal, (ModoDificuldade)77));
            Assert.IsFalse(LogicaDificuldade.TentarTrocarEmPartida(null, ModoDificuldade.Tranquilo));

            var estado = new EstadoJogo
            {
                dificuldade = LogicaDificuldade.IdNormal,
                vida = 37.5f,
                fome = 41f,
                sede = 19f,
                tubaraoRenasceEm = 420d,
            };
            estado.mochila.Add(new EspacoItem("tabua", 14, 1f));
            estado.bolsaChave.Add(new PilhaItem("nucleo_farol", 1));
            estado.sobras.Add(new PilhaItem("corda", 3));
            estado.encontros.proximoAviaoEm = 250d;

            // Tentar ir para Difícil é barrado e não muda o save.
            Assert.IsFalse(LogicaDificuldade.TentarTrocarEmPartida(estado, ModoDificuldade.Dificil));
            Assert.AreEqual(LogicaDificuldade.IdNormal, estado.dificuldade);

            // Trocar Normal -> Tranquilo e depois Tranquilo -> Normal não cura, não mata e não mexe em recursos.
            Assert.IsTrue(LogicaDificuldade.TentarTrocarEmPartida(estado, ModoDificuldade.Tranquilo));
            Assert.AreEqual(LogicaDificuldade.IdTranquilo, estado.dificuldade);
            Assert.AreEqual(37.5f, estado.vida);
            Assert.AreEqual(41f, estado.fome);
            Assert.AreEqual(19f, estado.sede);
            Assert.AreEqual(420d, estado.tubaraoRenasceEm);
            Assert.AreEqual(250d, estado.encontros.proximoAviaoEm);
            Assert.AreEqual(1, estado.mochila.Count);
            Assert.AreEqual(14, estado.mochila[0].quantidade);
            Assert.AreEqual(1, estado.bolsaChave.Count);
            Assert.AreEqual(1, estado.sobras.Count);

            // Apenas o que vem depois da troca usa o modo novo.
            ConfiguracaoDificuldade config = ConfiguracaoDificuldade.Padrao;
            MultiplicadoresDificuldade multDepois = LogicaDificuldade.ObterMultiplicadores(LogicaDificuldade.LerDoEstado(estado), in config);
            float fomeDepois = LogicaDificuldade.AvancarNecessidade(estado.fome, 5f, multDepois.fome, 60f);
            Assert.AreEqual(38.5f, fomeDepois, 0.001f);
            Assert.AreEqual(5f, LogicaDificuldade.CalcularDano(10f, multDepois.dano), 0.001f);

            Assert.IsTrue(LogicaDificuldade.TentarTrocarEmPartida(estado, ModoDificuldade.Normal));
            Assert.AreEqual(LogicaDificuldade.IdNormal, estado.dificuldade);
            Assert.AreEqual(37.5f, estado.vida);

            // Em save Difícil, tentar sair para Normal ou Tranquilo é barrado.
            var estadoDificil = new EstadoJogo { dificuldade = LogicaDificuldade.IdDificil };
            Assert.IsFalse(LogicaDificuldade.TentarTrocarEmPartida(estadoDificil, ModoDificuldade.Normal));
            Assert.IsFalse(LogicaDificuldade.TentarTrocarEmPartida(estadoDificil, ModoDificuldade.Tranquilo));
            Assert.AreEqual(LogicaDificuldade.IdDificil, estadoDificil.dificuldade);
        }

        [Test]
        public void CombinarComEscalaCoop_NaoMultiplicaDuasVezes_EBarraCoopInvalido()
        {
            var escala = new EscalaCoop { doisJogadores = 1.5f, tresJogadores = 2f, quatroJogadores = 2.5f };

            // 1 jogador: preserva exatamente o multiplicador da dificuldade.
            Assert.AreEqual(1.35f, LogicaDificuldade.CombinarComEscalaCoop(1.35f, escala, 1));
            Assert.AreEqual(0.5f, LogicaDificuldade.CombinarComEscalaCoop(0.5f, escala, 0));

            // Normal (1f): preserva exatamente a EscalaCoop.
            Assert.AreEqual(1.5f, LogicaDificuldade.CombinarComEscalaCoop(1f, escala, 2));
            Assert.AreEqual(2.5f, LogicaDificuldade.CombinarComEscalaCoop(1f, escala, 4));

            // Ambos ativos: multiplica base * dif * coop uma única vez.
            Assert.AreEqual(202.5f, LogicaDificuldade.AplicarEscalaCombinada(100f, 1.35f, escala, 2), 0.001f);
            Assert.AreEqual(8, LogicaDificuldade.AplicarEscalaCombinadaInteira(4, 1.25f, escala, 2));
            Assert.AreEqual(0, LogicaDificuldade.AplicarEscalaCombinadaInteira(0, 1.25f, escala, 2));

            // EscalaCoop nula ou com zero/negativo/NaN/Infinito é sanitizada para 1f.
            var escalaEstragada = new EscalaCoop
            {
                doisJogadores = 0f,
                tresJogadores = -3f,
                quatroJogadores = float.NaN,
            };
            Assert.AreEqual(1.35f, LogicaDificuldade.CombinarComEscalaCoop(1.35f, null, 4));
            Assert.AreEqual(1.35f, LogicaDificuldade.CombinarComEscalaCoop(1.35f, escalaEstragada, 2));
            Assert.AreEqual(1.35f, LogicaDificuldade.CombinarComEscalaCoop(1.35f, escalaEstragada, 3));
            Assert.AreEqual(1.35f, LogicaDificuldade.CombinarComEscalaCoop(1.35f, escalaEstragada, 4));
        }

        [Test]
        public void MultiplicadorZeroNegativoNaNOuInfinito_EhBarradoESubstituidoPorPadraoValido()
        {
            var estragada = new ConfiguracaoDificuldade
            {
                tranquilo = new MultiplicadoresDificuldade
                {
                    fome = 0f,
                    sede = -1f,
                    dano = float.NaN,
                    calor = float.PositiveInfinity,
                    frequenciaEncontros = float.NegativeInfinity,
                    fracaoPerdaMochilaAoDesmaiar = -0.5f,
                },
                normal = new MultiplicadoresDificuldade
                {
                    fome = float.NaN,
                    sede = 0f,
                    dano = -5f,
                    calor = float.NegativeInfinity,
                    frequenciaEncontros = float.PositiveInfinity,
                    fracaoPerdaMochilaAoDesmaiar = float.NaN,
                },
                dificil = new MultiplicadoresDificuldade
                {
                    fome = -0.1f,
                    sede = 0f,
                    dano = float.PositiveInfinity,
                    calor = float.NaN,
                    frequenciaEncontros = 0f,
                    fracaoPerdaMochilaAoDesmaiar = 4f,
                },
            };

            foreach (ModoDificuldade modo in new[] { ModoDificuldade.Tranquilo, ModoDificuldade.Normal, ModoDificuldade.Dificil })
            {
                MultiplicadoresDificuldade m = LogicaDificuldade.ObterMultiplicadores(modo, in estragada);
                AssertValid(m.fome);
                AssertValid(m.sede);
                AssertValid(m.dano);
                AssertValid(m.calor);
                AssertValid(m.frequenciaEncontros);
                Assert.IsFalse(float.IsNaN(m.fracaoPerdaMochilaAoDesmaiar));
                Assert.IsFalse(float.IsInfinity(m.fracaoPerdaMochilaAoDesmaiar));
                Assert.That(m.fracaoPerdaMochilaAoDesmaiar, Is.InRange(0f, 1f));
            }

            Assert.AreEqual(1f, LogicaDificuldade.SanitizarMultiplicador(0f, -2f));
            Assert.AreEqual(1f, LogicaDificuldade.SanitizarMultiplicador(float.NaN, float.PositiveInfinity));
        }

        private static void AssertValid(float multiplicador)
        {
            Assert.IsFalse(float.IsNaN(multiplicador));
            Assert.IsFalse(float.IsInfinity(multiplicador));
            Assert.Greater(multiplicador, 0f);
        }

        [Test]
        public void AvancoEm30e60Fps_DaMesmoResultado()
        {
            ConfiguracaoDificuldade config = ConfiguracaoDificuldade.Padrao;
            foreach (ModoDificuldade modo in new[] { ModoDificuldade.Tranquilo, ModoDificuldade.Normal, ModoDificuldade.Dificil })
            {
                MultiplicadoresDificuldade m = LogicaDificuldade.ObterMultiplicadores(modo, in config);
                float multSedeCalor = LogicaDificuldade.AjustarMultiplicadorSedeCalor(1.6f, m.calor);

                float fome30 = 100f, sede30 = 100f, dano30 = 0f;
                for (int i = 0; i < 30 * 60; i++)
                {
                    float dt = 1f / 30f;
                    fome30 = LogicaDificuldade.AvancarNecessidade(fome30, 5f, m.fome, dt);
                    sede30 = LogicaDificuldade.AvancarNecessidade(sede30, 7f, m.sede, dt, 100f, multSedeCalor);
                    dano30 += LogicaDificuldade.CalcularDanoContinuo(2f, m.dano, dt, m.calor);
                }

                float fome60 = 100f, sede60 = 100f, dano60 = 0f;
                for (int i = 0; i < 60 * 60; i++)
                {
                    float dt = 1f / 60f;
                    fome60 = LogicaDificuldade.AvancarNecessidade(fome60, 5f, m.fome, dt);
                    sede60 = LogicaDificuldade.AvancarNecessidade(sede60, 7f, m.sede, dt, 100f, multSedeCalor);
                    dano60 += LogicaDificuldade.CalcularDanoContinuo(2f, m.dano, dt, m.calor);
                }

                Assert.AreEqual(fome60, fome30, 0.01f, $"fome divergiu em {modo}");
                Assert.AreEqual(sede60, sede30, 0.01f, $"sede divergiu em {modo}");
                Assert.AreEqual(dano60, dano30, 0.01f, $"dano divergiu em {modo}");
            }
        }

        [Test]
        public void DtZeroNegativoNaNInfinitoOuEnorme_NaoQuebraNada()
        {
            foreach (float dtInvalido in new[] { 0f, -0.016f, -999f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                Assert.AreEqual(80f, LogicaDificuldade.AvancarNecessidade(80f, 5f, 1.25f, dtInvalido));
                Assert.AreEqual(0f, LogicaDificuldade.CalcularDanoContinuo(2f, 1.35f, dtInvalido));
            }

            foreach (float dtEnorme in new[] { 100000f, 1e38f, float.MaxValue })
            {
                float fome = LogicaDificuldade.AvancarNecessidade(80f, 5f, 1.25f, dtEnorme);
                Assert.AreEqual(0f, fome);
                Assert.IsFalse(float.IsNaN(fome));

                float dano = LogicaDificuldade.CalcularDanoContinuo(2f, 1.35f, dtEnorme, 1.25f);
                Assert.IsFalse(float.IsNaN(dano));
                Assert.IsFalse(float.IsInfinity(dano));
                Assert.Greater(dano, 0f);
            }

            Assert.AreEqual(0d, LogicaDificuldade.AjustarIntervaloEncontro(-10d, 1.3f));
            Assert.AreEqual(0d, LogicaDificuldade.AjustarIntervaloEncontro(double.NaN, 1.3f));
            Assert.AreEqual(0d, LogicaDificuldade.AjustarIntervaloEncontro(double.PositiveInfinity, 1.3f));
        }

        [Test]
        public void PerdaMochilaAoDesmaiar_TranquiloENormalNaoPerdem_DificilPerdeParcialSemMexerNaBarra()
        {
            ConfiguracaoDificuldade config = ConfiguracaoDificuldade.Padrao;
            List<EspacoItem> espacos = CriarMochilaDeTeste();

            int perdidoTranquilo = LogicaDificuldade.AplicarPerdaMochilaAoDesmaiar(
                espacos, 8, LogicaDificuldade.ObterMultiplicadores(ModoDificuldade.Tranquilo, in config).fracaoPerdaMochilaAoDesmaiar, 123u);
            Assert.AreEqual(0, perdidoTranquilo);
            Assert.AreEqual(20, espacos[8].quantidade);

            int perdidoNormal = LogicaDificuldade.AplicarPerdaMochilaAoDesmaiar(
                espacos, 8, LogicaDificuldade.ObterMultiplicadores(ModoDificuldade.Normal, in config).fracaoPerdaMochilaAoDesmaiar, 123u);
            Assert.AreEqual(0, perdidoNormal);
            Assert.AreEqual(20, espacos[8].quantidade);

            int totalAntesMochila = Contar(espacos, 8);
            int perdidoDificil = LogicaDificuldade.AplicarPerdaMochilaAoDesmaiar(
                espacos, 8, LogicaDificuldade.ObterMultiplicadores(ModoDificuldade.Dificil, in config).fracaoPerdaMochilaAoDesmaiar, 123u);

            Assert.Greater(perdidoDificil, 0);
            Assert.Less(perdidoDificil, totalAntesMochila);
            Assert.AreEqual(totalAntesMochila - perdidoDificil, Contar(espacos, 8));
            // Barra (0..7) protegida.
            Assert.AreEqual(1, espacos[0].quantidade);
            Assert.AreEqual("lanca", espacos[0].id);
            Assert.AreEqual(5, espacos[7].quantidade);
        }

        [Test]
        public void CaminhosDeQuadro_ZeroAlocacao()
        {
            ConfiguracaoDificuldade config = ConfiguracaoDificuldade.Padrao;
            var escala = new EscalaCoop { doisJogadores = 1.5f, tresJogadores = 2f, quatroJogadores = 2.5f };
            Balanceamento bal = ScriptableObject.CreateInstance<Balanceamento>();
            try
            {
                float soma = 0f;
                Action passo = () =>
                {
                    for (int i = 0; i < 1000; i++)
                    {
                        ModoDificuldade modo = LogicaDificuldade.LerDoSave("dificil");
                        MultiplicadoresDificuldade m = LogicaDificuldade.ObterMultiplicadores(modo, in config);
                        BalanceamentoComDificuldade b = LogicaDificuldade.CalcularBalanceamento(bal, modo, in config);
                        float fome = LogicaDificuldade.AvancarNecessidade(90f, b.fomePorMinuto, 1f, 0.016f);
                        float sedeCalor = LogicaDificuldade.AjustarMultiplicadorSedeCalor(1.6f, m.calor);
                        float dano = LogicaDificuldade.CalcularDanoContinuo(2f, m.dano, 0.016f, m.calor);
                        float fatorCoop = LogicaDificuldade.CombinarComEscalaCoop(m.dano, escala, 2);
                        double prox = LogicaDificuldade.AjustarIntervaloEncontro(900d, m.frequenciaEncontros);
                        soma += fome + sedeCalor + dano + fatorCoop + (float)prox;
                    }
                };

                // Aquece com a mesma ação antes de medir.
                ContadorLixo.Alocacoes(passo);
                int alocacoes = ContadorLixo.Alocacoes(passo);
                Assert.AreEqual(0, alocacoes);
                Assert.Greater(soma, 0f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(bal);
            }
        }

        [Test]
        public void PerdaMochilaAoDesmaiar_ZeroAlocacao()
        {
            List<EspacoItem> espacos = CriarMochilaDeTeste();
            int total = 0;
            Action aplicar = () =>
            {
                espacos[8] = new EspacoItem("tabua", 20, 1f);
                espacos[9] = new EspacoItem("plastico", 20, 1f);
                total += LogicaDificuldade.AplicarPerdaMochilaAoDesmaiar(espacos, 8, 0.25f, 42u);
            };

            ContadorLixo.Alocacoes(aplicar);
            int alocacoes = ContadorLixo.Alocacoes(aplicar);
            Assert.AreEqual(0, alocacoes);
            Assert.Greater(total, 0);
        }

        private static List<EspacoItem> CriarMochilaDeTeste()
        {
            var espacos = new List<EspacoItem>(12);
            espacos.Add(new EspacoItem("lanca", 1, 0.9f));
            for (int i = 1; i < 7; i++) espacos.Add(default);
            espacos.Add(new EspacoItem("copo_agua", 5, 1f));
            espacos.Add(new EspacoItem("tabua", 20, 1f));
            espacos.Add(new EspacoItem("plastico", 20, 1f));
            espacos.Add(new EspacoItem("folha", 12, 1f));
            espacos.Add(new EspacoItem("pedra", 8, 1f));
            return espacos;
        }

        private static int Contar(List<EspacoItem> espacos, int inicio)
        {
            int soma = 0;
            for (int i = inicio; i < espacos.Count; i++)
                if (!espacos[i].Vazio) soma += espacos[i].quantidade;
            return soma;
        }
    }
}
