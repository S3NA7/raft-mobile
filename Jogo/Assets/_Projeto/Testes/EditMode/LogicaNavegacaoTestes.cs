using System;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Qualidade;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    public sealed class LogicaNavegacaoTestes
    {
        private ConfiguracaoNavegacao config;
        private RegrasNavegacao regras;

        // Campos pré-alocados usados no teste de 0 alocação.
        private LogicaNavegacao logicaLixo;
        private EntradaNavegacao entradaLixo;
        private float tempoAfastandoLixo;

        [SetUp]
        public void Preparar()
        {
            config = ConfiguracaoNavegacao.CriarPadrao();
            regras = config.ParaRegras();
        }

        [TearDown]
        public void Limpar()
        {
            if (config != null) UnityEngine.Object.DestroyImmediate(config);
            config = null;
        }

        [Test]
        public void ConfiguracaoPadrao_ValoresCoerentesEConversaoParaRegras()
        {
            Assert.That(regras.distanciaIlhaMinima, Is.EqualTo(250f));
            Assert.That(regras.distanciaIlhaMaxima, Is.EqualTo(400f));
            Assert.That(regras.velocidadeMotor, Is.GreaterThan(0f));
            Assert.That(regras.fatorMarchaLento, Is.InRange(0.01f, 0.99f));
            Assert.That(regras.fatorMarchaRapido, Is.GreaterThan(regras.fatorMarchaLento));
            Assert.That(regras.consumoCombustivelPorSegundo, Is.GreaterThan(0f));
            Assert.That(regras.velocidadeGiroGrausPorSegundo, Is.GreaterThan(0f));
            Assert.That(regras.distanciaReposicionarIlha, Is.GreaterThanOrEqualTo(regras.distanciaIlhaMaxima));
        }

        [Test]
        public void Leme_ViraPeloLadoMaisCurtoEAosPoucos_EBarraSemComando()
        {
            // 350° -> 10° deve cruzar 0° (+20°), nunca dar a volta por 180° (-340°).
            var nav = new LogicaNavegacao(in regras, rumo: 350f);
            float dt = 0.2f; // a 35°/s, vira 7° por passo
            var entrada = new EntradaNavegacao { temRumoAlvo = true, rumoAlvo = 10f };

            nav.Atualizar(dt, in entrada);
            Assert.That(nav.Rumo, Is.EqualTo(357f).Within(1e-3f), "Deve virar aos poucos no sentido positivo.");

            nav.Atualizar(dt, in entrada);
            Assert.That(nav.Rumo, Is.EqualTo(4f).Within(1e-3f), "Deve cruzar 0° pelo caminho mais curto.");

            nav.Atualizar(dt, in entrada);
            Assert.That(nav.Rumo, Is.EqualTo(10f).Within(1e-3f), "Deve parar no rumo-alvo sem passar.");

            // 10° -> 350° deve virar no sentido negativo, cruzando 0°.
            nav.Atualizar(dt, new EntradaNavegacao { temRumoAlvo = true, rumoAlvo = 350f });
            Assert.That(nav.Rumo, Is.EqualTo(3f).Within(1e-3f));

            // Caso que barra: comando neutro não muda o rumo.
            float antes = nav.Rumo;
            nav.Atualizar(1f, new EntradaNavegacao { comandoLeme = 0f, temRumoAlvo = false });
            Assert.That(nav.Rumo, Is.EqualTo(antes));
        }

        [Test]
        public void Marchas_ParadoLentoRapido_EBarraSemMotor()
        {
            RegrasNavegacao semDeriva = regras;
            semDeriva.velocidadeDeriva = 0f;

            // Parado: não anda e não gasta combustível.
            var navParado = new LogicaNavegacao(in semDeriva, combustivel: 50f);
            var entradaParado = new EntradaNavegacao { temMotor = true, marcha = MarchaNavegacao.Parado };
            SimularSegundos(navParado, in entradaParado, 5f, 1f / 60f);
            Assert.That(navParado.VelocidadeEscalar, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(navParado.Combustivel, Is.EqualTo(50f).Within(1e-4f));

            // Lento vs Rápido: Lento é mais devagar e consome menos combustível.
            var navLento = new LogicaNavegacao(in semDeriva, combustivel: 50f);
            var entradaLento = new EntradaNavegacao { temMotor = true, marcha = MarchaNavegacao.Lento };
            SimularSegundos(navLento, in entradaLento, 8f, 1f / 60f);

            var navRapido = new LogicaNavegacao(in semDeriva, combustivel: 50f);
            var entradaRapido = new EntradaNavegacao { temMotor = true, marcha = MarchaNavegacao.Rapido };
            SimularSegundos(navRapido, in entradaRapido, 8f, 1f / 60f);

            float velEsperadaLento = semDeriva.velocidadeMotor * semDeriva.fatorMarchaLento;
            float velEsperadaRapido = semDeriva.velocidadeMotor * semDeriva.fatorMarchaRapido;
            Assert.That(navLento.VelocidadeEscalar, Is.EqualTo(velEsperadaLento).Within(0.01f));
            Assert.That(navRapido.VelocidadeEscalar, Is.EqualTo(velEsperadaRapido).Within(0.01f));
            Assert.That(navLento.Combustivel, Is.GreaterThan(navRapido.Combustivel));

            // Caso que barra: sem motor construído, marcha Rápido não empurra nem gasta combustível.
            var navSemMotor = new LogicaNavegacao(in semDeriva, combustivel: 50f);
            var entradaSemMotor = new EntradaNavegacao { temMotor = false, marcha = MarchaNavegacao.Rapido };
            SimularSegundos(navSemMotor, in entradaSemMotor, 5f, 1f / 60f);
            Assert.That(navSemMotor.VelocidadeEscalar, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(navSemMotor.Combustivel, Is.EqualTo(50f).Within(1e-4f));
            Assert.That(navSemMotor.MotorAtivoNoUltimoPasso, Is.False);
        }

        [Test]
        public void Velocidade_SobeEDesceDeFormaSuave()
        {
            RegrasNavegacao semDeriva = regras;
            semDeriva.velocidadeDeriva = 0f;
            var nav = new LogicaNavegacao(in semDeriva, combustivel: 100f);

            var acelerar = new EntradaNavegacao { temMotor = true, marcha = MarchaNavegacao.Rapido };
            nav.Atualizar(0.05f, in acelerar);
            float v1 = nav.VelocidadeEscalar;
            Assert.That(v1, Is.GreaterThan(0f));
            Assert.That(v1, Is.LessThan(semDeriva.velocidadeMotor * 0.5f), "A velocidade deve subir aos poucos, sem salto.");

            SimularSegundos(nav, in acelerar, 5f, 0.05f);
            float vCheia = nav.VelocidadeEscalar;
            Assert.That(vCheia, Is.EqualTo(semDeriva.velocidadeMotor).Within(0.02f));

            var desacelerar = new EntradaNavegacao { temMotor = true, marcha = MarchaNavegacao.Parado };
            nav.Atualizar(0.05f, in desacelerar);
            float vDepois1 = nav.VelocidadeEscalar;
            Assert.That(vDepois1, Is.LessThan(vCheia));
            Assert.That(vDepois1, Is.GreaterThan(vCheia * 0.5f), "Ao parar o motor, a velocidade deve cair suavemente.");
        }

        [Test]
        public void Motor_Percorre300MetrosEmAte3Minutos()
        {
            RegrasNavegacao semDeriva = regras;
            semDeriva.velocidadeDeriva = 0f;
            var nav = new LogicaNavegacao(in semDeriva, rumo: 90f, combustivel: semDeriva.capacidadeTanque);
            var entrada = new EntradaNavegacao { temMotor = true, marcha = MarchaNavegacao.Rapido };

            float tempoPara300 = -1f;
            float dt = 1f / 60f;
            for (int i = 1; i <= 180 * 60; i++)
            {
                nav.Atualizar(dt, in entrada);
                if (nav.PosicaoX >= 300d)
                {
                    tempoPara300 = i * dt;
                    break;
                }
            }

            Assert.That(tempoPara300, Is.GreaterThan(0f), "Não alcançou 300 m dentro de 3 minutos.");
            Assert.That(tempoPara300, Is.LessThanOrEqualTo(180f));
            Assert.That(nav.Combustivel, Is.GreaterThan(0f), "Um tanque cheio deve bastar para a viagem de 300 m.");
        }

        [Test]
        public void Combustivel_AcabaNoMeioDoCaminho_DesaceleraSemTrancoEBarraExcesso()
        {
            RegrasNavegacao semDeriva = regras;
            semDeriva.velocidadeDeriva = 0f;

            // Combustível exato para 5,0 segundos no Rápido.
            float combustivelInicial = semDeriva.consumoCombustivelPorSegundo * 5f;
            var nav = new LogicaNavegacao(in semDeriva, combustivel: combustivelInicial);
            var entrada = new EntradaNavegacao { temMotor = true, marcha = MarchaNavegacao.Rapido };

            // Primeiros 4,5 s: motor ativo o tempo todo e acelerado perto da velocidade constante.
            SimularSegundos(nav, in entrada, 4.5f, 1f / 60f);
            Assert.That(nav.MotorAtivoNoUltimoPasso, Is.True);
            Assert.That(nav.Combustivel, Is.GreaterThan(0f));
            float velAntesDeAcabar = nav.VelocidadeEscalar;

            // Mais 1,0 s: combustível acaba exatamente aos 5,0 s e já começa a desacelerar suavemente sem tranco.
            float maiorQuedaPorQuadro = 0f;
            float velAnterior = velAntesDeAcabar;
            for (int i = 0; i < 60; i++)
            {
                nav.Atualizar(1f / 60f, in entrada);
                float queda = velAnterior - nav.VelocidadeEscalar;
                if (queda > maiorQuedaPorQuadro) maiorQuedaPorQuadro = queda;
                velAnterior = nav.VelocidadeEscalar;
            }

            Assert.That(nav.Combustivel, Is.EqualTo(0f));
            Assert.That(nav.MotorAtivoNoUltimoPasso, Is.False);
            Assert.That(nav.VelocidadeEscalar, Is.LessThan(velAntesDeAcabar));
            Assert.That(nav.VelocidadeEscalar, Is.GreaterThan(1f), "Logo após acabar o combustível não pode cair para zero de golpe.");
            Assert.That(maiorQuedaPorQuadro, Is.LessThan(0.25f), "Desaceleração não deve dar tranco.");

            // Continua desacelerando suavemente até quase parar.
            SimularSegundos(nav, in entrada, 8f, 1f / 60f);
            Assert.That(nav.VelocidadeEscalar, Is.LessThan(0.01f));

            // Abastecimento: barra valores inválidos e não ultrapassa capacidade do tanque.
            Assert.That(nav.AbastecerCombustivel(0f), Is.EqualTo(0f));
            Assert.That(nav.AbastecerCombustivel(-10f), Is.EqualTo(0f));
            Assert.That(nav.AbastecerCombustivel(float.NaN), Is.EqualTo(0f));
            Assert.That(nav.AbastecerOleo(0), Is.EqualTo(0));
            int usados = nav.AbastecerOleo(99);
            Assert.That(nav.Combustivel, Is.EqualTo(semDeriva.capacidadeTanque).Within(1e-4f));
            Assert.That(usados, Is.EqualTo(Mathf.CeilToInt(semDeriva.capacidadeTanque / semDeriva.combustivelPorOleo)));
            Assert.That(nav.AbastecerOleo(1), Is.EqualTo(0), "Tanque cheio não deve consumir mais óleo.");
        }

        [Test]
        public void Vela_DependeDoVento_AFavorVsContraEBarraDesligada()
        {
            RegrasNavegacao semDeriva = regras;
            semDeriva.velocidadeDeriva = 0f;

            // Vento a favor (+Z, rumo 0°).
            var navFavor = new LogicaNavegacao(in semDeriva);
            var entradaFavor = new EntradaNavegacao
            {
                velaAtiva = true,
                anguloVela = 0f,
                ventoX = 0f,
                ventoZ = 1f,
                forcaVento = 1f,
            };
            SimularSegundos(navFavor, in entradaFavor, 6f, 1f / 60f);

            // Vento contra (-Z para vela apontando +Z).
            var navContra = new LogicaNavegacao(in semDeriva);
            var entradaContra = new EntradaNavegacao
            {
                velaAtiva = true,
                anguloVela = 0f,
                ventoX = 0f,
                ventoZ = -1f,
                forcaVento = 1f,
            };
            SimularSegundos(navContra, in entradaContra, 6f, 1f / 60f);

            Assert.That(navFavor.VelocidadeEscalar, Is.EqualTo(semDeriva.velocidadeVela).Within(0.02f));
            Assert.That(navContra.VelocidadeEscalar, Is.EqualTo(semDeriva.velocidadeVela * semDeriva.aproveitamentoMinimoVela).Within(0.02f));
            Assert.That(navFavor.PosicaoZ, Is.GreaterThan(navContra.PosicaoZ * 4d));

            // Casos que barram: vela recolhida ou sem vento não geram impulso.
            var navDesligada = new LogicaNavegacao(in semDeriva);
            SimularSegundos(navDesligada, new EntradaNavegacao
            {
                velaAtiva = false,
                anguloVela = 0f,
                ventoX = 0f,
                ventoZ = 1f,
                forcaVento = 1f,
            }, 4f, 1f / 60f);
            Assert.That(navDesligada.VelocidadeEscalar, Is.EqualTo(0f).Within(1e-4f));

            var navSemVento = new LogicaNavegacao(in semDeriva);
            SimularSegundos(navSemVento, new EntradaNavegacao
            {
                velaAtiva = true,
                anguloVela = 0f,
                ventoX = 0f,
                ventoZ = 1f,
                forcaVento = 0f,
            }, 4f, 1f / 60f);
            Assert.That(navSemVento.VelocidadeEscalar, Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void Ancora_ParaAJangadaEImpedePropulsaoEConsumo()
        {
            var nav = new LogicaNavegacao(in regras, combustivel: 60f);
            var andando = new EntradaNavegacao
            {
                temMotor = true,
                marcha = MarchaNavegacao.Rapido,
                velaAtiva = true,
                ventoZ = 1f,
                forcaVento = 1f,
                derivaX = 1f,
                derivaZ = 0.5f,
            };
            SimularSegundos(nav, in andando, 4f, 1f / 60f);
            Assert.That(nav.VelocidadeEscalar, Is.GreaterThan(3f));

            // Baixa âncora: desacelera até parar e não gasta combustível.
            float combustivelAoAncorar = nav.Combustivel;
            var ancorada = andando;
            ancorada.ancorada = true;
            SimularSegundos(nav, in ancorada, 5f, 1f / 60f);

            Assert.That(nav.Ancorada, Is.True);
            Assert.That(nav.VelocidadeEscalar, Is.LessThan(0.01f));
            Assert.That(nav.Combustivel, Is.EqualTo(combustivelAoAncorar).Within(1e-4f));
            Assert.That(nav.MotorAtivoNoUltimoPasso, Is.False);

            // Caso que barra: já parada e ancorada, não sai do lugar.
            var navParada = new LogicaNavegacao(in regras, posicaoX: 12d, posicaoZ: -8d, combustivel: 40f);
            SimularSegundos(navParada, in ancorada, 3f, 1f / 60f);
            Assert.That(navParada.PosicaoX, Is.EqualTo(12d));
            Assert.That(navParada.PosicaoZ, Is.EqualTo(-8d));
            Assert.That(navParada.Combustivel, Is.EqualTo(40f));
        }

        [Test]
        public void RecentrarOrigem_PreservaVelocidadeERumo()
        {
            var nav = new LogicaNavegacao(in regras, posicaoX: 1005d, posicaoZ: 250d, rumo: 42f, combustivel: 80f);
            var entrada = new EntradaNavegacao { temMotor = true, marcha = MarchaNavegacao.Rapido };
            SimularSegundos(nav, in entrada, 3f, 1f / 60f);

            double posXAntes = nav.PosicaoX;
            double posZAntes = nav.PosicaoZ;
            float velXAntes = nav.VelocidadeX;
            float velZAntes = nav.VelocidadeZ;
            float rumoAntes = nav.Rumo;
            float combAntes = nav.Combustivel;

            nav.Recentrar(new Vector3(-1000f, 0f, -250f));

            Assert.That(nav.PosicaoX, Is.EqualTo(posXAntes - 1000d).Within(1e-6));
            Assert.That(nav.PosicaoZ, Is.EqualTo(posZAntes - 250d).Within(1e-6));
            Assert.That(nav.VelocidadeX, Is.EqualTo(velXAntes));
            Assert.That(nav.VelocidadeZ, Is.EqualTo(velZAntes));
            Assert.That(nav.Rumo, Is.EqualTo(rumoAntes));
            Assert.That(nav.Combustivel, Is.EqualTo(combAntes));
        }

        [Test]
        public void IlhaAlvo_Entre250E400MetrosAFrente_EReapareceNoRumoAtual()
        {
            float rumo = 310f;
            float[] fatoresDist = { 0f, 0.5f, 1f, -5f, 10f, float.NaN };
            float[] fatoresAng = { -1f, 0f, 1f, -99f, 99f, float.NaN };

            for (int i = 0; i < fatoresDist.Length; i++)
            {
                LogicaNavegacao.CalcularPosicaoIlhaAlvo(
                    500d, -300d, rumo, in regras, fatoresDist[i], fatoresAng[i],
                    out double ix, out double iz);

                double dist = LogicaIlhas.Distancia(500d, -300d, ix, iz);
                Assert.That(dist, Is.InRange(250d - 1e-3, 400d + 1e-3), "Distância fora de 250..400 m.");

                LogicaNavegacao.DirecaoDoRumo(rumo, out float dirX, out float dirZ);
                double dot = ((ix - 500d) * dirX + (iz + 300d) * dirZ) / dist;
                double cossenoMax = Math.Cos(regras.anguloMaximoIlhaAFrente * Math.PI / 180d) - 1e-4;
                Assert.That(dot, Is.GreaterThanOrEqualTo(cossenoMax), "Ilha precisa surgir num ângulo à frente.");
            }

            // Casos que barram o reaparecimento.
            LogicaNavegacao.CalcularPosicaoIlhaAlvo(0d, 0d, 0f, in regras, 0.5f, 0f, out double ilhaX, out double ilhaZ);

            // 1) Perto (325 m) e apontando para ela: não reposiciona.
            Assert.That(LogicaNavegacao.DeveReposicionarIlhaAlvo(0d, 0d, ilhaX, ilhaZ, 0f, false, false, 0f, 1f, in regras, out _), Is.False);

            // 2) Jogador na ilha, mesmo longe nos parâmetros: não reposiciona.
            Assert.That(LogicaNavegacao.DeveReposicionarIlhaAlvo(0d, -800d, ilhaX, ilhaZ, 180f, true, false, 120f, 1f, in regras, out _), Is.False);

            // 3) Ilha já visitada: não reposiciona pela rede de segurança de ilha-alvo não visitada.
            Assert.That(LogicaNavegacao.DeveReposicionarIlhaAlvo(0d, -800d, ilhaX, ilhaZ, 180f, false, true, 120f, 1f, in regras, out _), Is.False);

            // Caso que aciona por tempo se afastando além da distância máxima (> 400 m e de costas para a ilha).
            float tempoAfastando = 0f;
            bool reposicionouPorTempo = false;
            for (int i = 0; i < 65; i++)
            {
                if (LogicaNavegacao.DeveReposicionarIlhaAlvo(0d, -120d, ilhaX, ilhaZ, 180f, false, false, tempoAfastando, 1f, in regras, out tempoAfastando))
                {
                    reposicionouPorTempo = true;
                    break;
                }
            }
            Assert.That(reposicionouPorTempo, Is.True, "Afastando-se por muito tempo além de 400 m deve reaparecer.");

            // Caso que aciona imediatamente por distância limite (>= 600 m).
            Assert.That(LogicaNavegacao.DeveReposicionarIlhaAlvo(0d, -300d, ilhaX, ilhaZ, 180f, false, false, 0f, 0.016f, in regras, out _), Is.True);

            // Quando reaparece, fica no rumo atual (desvio 0°) entre 250 e 400 m.
            float rumoAtual = 125f;
            LogicaNavegacao.ReposicionarIlhaNoRumoAtual(10d, 20d, rumoAtual, in regras, 0.4f, out double novaX, out double novaZ);
            double novaDist = LogicaIlhas.Distancia(10d, 20d, novaX, novaZ);
            Assert.That(novaDist, Is.InRange(250d - 1e-3, 400d + 1e-3));
            LogicaNavegacao.DirecaoDoRumo(rumoAtual, out float rx, out float rz);
            double dotRumo = ((novaX - 10d) * rx + (novaZ - 20d) * rz) / novaDist;
            Assert.That(dotRumo, Is.EqualTo(1d).Within(1e-5), "Ao reaparecer, a ilha deve ficar alinhada ao rumo atual.");
        }

        [Test]
        public void Consistencia_30FpsVs60Fps_ResultadoIgualComFolgaPequena()
        {
            // Combustível suficiente para 6 s no Rápido; simulamos 10 s (acelera + curva + acaba combustível + ancora).
            float combustivelInicial = regras.consumoCombustivelPorSegundo * 6f;
            var nav30 = new LogicaNavegacao(in regras, rumo: 350f, combustivel: combustivelInicial);
            var nav60 = new LogicaNavegacao(in regras, rumo: 350f, combustivel: combustivelInicial);

            SimularCenarioTaxaFixa(nav30, 30);
            SimularCenarioTaxaFixa(nav60, 60);

            Assert.That(nav30.Rumo, Is.EqualTo(nav60.Rumo).Within(0.05f));
            Assert.That(nav30.Combustivel, Is.EqualTo(nav60.Combustivel).Within(1e-4f));
            Assert.That(nav30.VelocidadeX, Is.EqualTo(nav60.VelocidadeX).Within(0.02f));
            Assert.That(nav30.VelocidadeZ, Is.EqualTo(nav60.VelocidadeZ).Within(0.02f));
            Assert.That(nav30.PosicaoX, Is.EqualTo(nav60.PosicaoX).Within(0.08d));
            Assert.That(nav30.PosicaoZ, Is.EqualTo(nav60.PosicaoZ).Within(0.08d));
        }

        [Test]
        public void DtZeroNegativoNaNOuEnorme_NaoQuebraNemGeraNaN()
        {
            var nav = new LogicaNavegacao(in regras, rumo: 20f, combustivel: 40f);
            var entrada = new EntradaNavegacao
            {
                temMotor = true,
                marcha = MarchaNavegacao.Rapido,
                comandoLeme = 0.5f,
                ventoX = 1f,
                ventoZ = 0f,
                forcaVento = 1f,
            };

            // dt zero, negativo, NaN e infinito não alteram nada.
            double x0 = nav.PosicaoX, z0 = nav.PosicaoZ;
            float r0 = nav.Rumo, c0 = nav.Combustivel;
            float[] invalidos = { 0f, -0.016f, -10f, float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            for (int i = 0; i < invalidos.Length; i++)
            {
                nav.Atualizar(invalidos[i], in entrada);
                Assert.That(nav.PosicaoX, Is.EqualTo(x0));
                Assert.That(nav.PosicaoZ, Is.EqualTo(z0));
                Assert.That(nav.Rumo, Is.EqualTo(r0));
                Assert.That(nav.Combustivel, Is.EqualTo(c0));
            }

            // Entradas com NaN / Infinito não contaminam o estado.
            var entradaRuim = new EntradaNavegacao
            {
                comandoLeme = float.NaN,
                temRumoAlvo = true,
                rumoAlvo = float.PositiveInfinity,
                temMotor = true,
                marcha = MarchaNavegacao.Rapido,
                velaAtiva = true,
                anguloVela = float.NaN,
                ventoX = float.NaN,
                ventoZ = float.PositiveInfinity,
                forcaVento = float.NaN,
                derivaX = float.NaN,
                derivaZ = float.NegativeInfinity,
            };
            nav.Atualizar(0.1f, in entradaRuim);
            AssertEstadoFinito(nav);

            // dt enorme não gera NaN/Infinity nem combustível negativo.
            nav.Atualizar(10000f, in entrada);
            AssertEstadoFinito(nav);
            nav.Atualizar(float.MaxValue, in entrada);
            AssertEstadoFinito(nav);
            Assert.That(nav.Combustivel, Is.GreaterThanOrEqualTo(0f));
            Assert.That(nav.Rumo, Is.InRange(0f, 360f));
            Assert.That(nav.Rumo, Is.LessThan(360f));
        }

        [Test]
        public void PassoPorQuadro_ZeroAlocacaoDepoisDeAquecer()
        {
            logicaLixo = new LogicaNavegacao(in regras, rumo: 15f, combustivel: 80f);
            entradaLixo = new EntradaNavegacao
            {
                temRumoAlvo = true,
                rumoAlvo = 75f,
                temMotor = true,
                marcha = MarchaNavegacao.Rapido,
                velaAtiva = true,
                anguloVela = 20f,
                ventoX = 0.6f,
                ventoZ = 0.8f,
                forcaVento = 1f,
                derivaX = 1f,
                derivaZ = 0.5f,
            };
            tempoAfastandoLixo = 0f;

            // Aquece com a MESMA ação antes de medir.
            ExecutarPassoParaLixo();
            int lixo = ContadorLixo.Alocacoes(ExecutarPassoParaLixo);
            Assert.That(lixo, Is.Zero, "LogicaNavegacao não pode alocar memória por quadro.");
        }

        private void ExecutarPassoParaLixo()
        {
            for (int i = 0; i < 60; i++)
            {
                logicaLixo.Atualizar(1f / 60f, in entradaLixo);
                logicaLixo.PosicionarIlhaAlvoAFrente(0.5f, 0.25f, out double ix, out double iz);
                LogicaNavegacao.DeveReposicionarIlhaAlvo(
                    logicaLixo.PosicaoX, logicaLixo.PosicaoZ, ix, iz, logicaLixo.Rumo,
                    false, false, tempoAfastandoLixo, 1f / 60f, in regras, out tempoAfastandoLixo);
            }
            logicaLixo.Recentrar(new Vector3(-10f, 0f, -10f));
        }

        private void SimularCenarioTaxaFixa(LogicaNavegacao nav, int fps)
        {
            float dt = 1f / fps;
            var entrada = new EntradaNavegacao
            {
                temRumoAlvo = true,
                rumoAlvo = 40f,
                temMotor = true,
                marcha = MarchaNavegacao.Rapido,
                velaAtiva = true,
                anguloVela = 30f,
                ventoX = 0.5f,
                ventoZ = 0.8660254f,
                forcaVento = 1f,
                derivaX = 1f,
                derivaZ = 0.5f,
            };

            // 8 segundos com motor (acaba em 6 s e desacelera de 6 a 8 s).
            for (int i = 0; i < 8 * fps; i++)
            {
                nav.Atualizar(dt, in entrada);
            }

            // Mais 2 segundos ancorada.
            entrada.ancorada = true;
            for (int i = 0; i < 2 * fps; i++)
            {
                nav.Atualizar(dt, in entrada);
            }
        }

        private static void SimularSegundos(LogicaNavegacao nav, in EntradaNavegacao entrada, float segundos, float dt)
        {
            int passos = Mathf.RoundToInt(segundos / dt);
            for (int i = 0; i < passos; i++)
            {
                nav.Atualizar(dt, in entrada);
            }
        }

        private static void AssertEstadoFinito(LogicaNavegacao nav)
        {
            Assert.That(double.IsNaN(nav.PosicaoX) || double.IsInfinity(nav.PosicaoX), Is.False);
            Assert.That(double.IsNaN(nav.PosicaoZ) || double.IsInfinity(nav.PosicaoZ), Is.False);
            Assert.That(float.IsNaN(nav.Rumo) || float.IsInfinity(nav.Rumo), Is.False);
            Assert.That(float.IsNaN(nav.VelocidadeX) || float.IsInfinity(nav.VelocidadeX), Is.False);
            Assert.That(float.IsNaN(nav.VelocidadeZ) || float.IsInfinity(nav.VelocidadeZ), Is.False);
            Assert.That(float.IsNaN(nav.Combustivel) || float.IsInfinity(nav.Combustivel), Is.False);
        }
    }
}
