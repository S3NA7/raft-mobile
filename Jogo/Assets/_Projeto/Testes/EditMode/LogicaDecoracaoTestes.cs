using System;
using System.Collections.Generic;
using System.Diagnostics;
using Jogo.Core;
using Jogo.Qualidade;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    public sealed class LogicaDecoracaoTestes
    {
        private const string DecoPadrao = "deco_padrao";
        private const string DecoLarga = "deco_larga";
        private const string DecoQuina = "deco_quina";
        private const string DecoAltaCabe = "deco_alta_cabe";
        private const string DecoAltaNao = "deco_alta_nao";
        private const string DecoInclinado = "deco_inclinado";
        private const string DecoNan = "deco_nan";

        private static readonly Func<string, MedidaDecoracao> Medidas = MedidaTeste;

        private MapaConstrucao mapa;

        private static MedidaDecoracao MedidaTeste(string tipo)
        {
            if (tipo == DecoPadrao) return new MedidaDecoracao(0.25f, 0.5f);
            if (tipo == DecoLarga) return new MedidaDecoracao(0.5f, 0.8f);
            if (tipo == DecoQuina) return new MedidaDecoracao(0.4f, 0.5f);
            if (tipo == DecoAltaCabe) return new MedidaDecoracao(0.25f, 2.2f);
            if (tipo == DecoAltaNao) return new MedidaDecoracao(0.25f, 2.22f);
            if (tipo == DecoInclinado) return new MedidaDecoracao(0.25f, 2.6f);
            if (tipo == DecoNan) return new MedidaDecoracao(float.NaN, 0.5f);
            return new MedidaDecoracao(0.3f, 0.5f);
        }

        [SetUp]
        public void Preparar()
        {
            mapa = new MapaConstrucao(new DadosJangada());
            Fundacao(0, 0);
        }

        private void Fundacao(int x, int z)
        {
            mapa.Dados.celulas.Add(new CelulaJangada(x, z, "fundacao"));
            mapa.AvisarFundacao(x, z, true);
        }

        private PecaConstruida Por(string tipo, int x = 0, int a = 0, int z = 0, int lado = 0, int giro = 0)
        {
            var lugar = new LugarPeca(tipo, x, a, z, lado, giro);
            Assert.That(LogicaConstrucao3D.Validar(mapa, lugar), Is.EqualTo(MotivoConstrucao.Pode),
                "Peça inválida na montagem: " + tipo + " (" + x + ", " + a + ", " + z + ", " + lado + ")");
            return mapa.Adicionar(lugar);
        }

        private DecoracaoLivre AdicionarDeco(string tipo, float x, int andar, float z)
        {
            var d = new DecoracaoLivre
            {
                id = mapa.Dados.NovoId(),
                tipo = tipo,
                andar = andar,
                x = x,
                z = z,
                giro = 0f
            };
            mapa.Dados.decoracoes.Add(d);
            return d;
        }

        [TestCase(0f, 0f)]
        [TestCase(0.12f, 0f)]
        [TestCase(0.13f, 0.25f)]
        [TestCase(0.75f, 0.75f)]
        [TestCase(1.62f, 1.5f)]
        [TestCase(-0.12f, 0f)]
        [TestCase(-0.13f, -0.25f)]
        [TestCase(-0.37f, -0.25f)]
        [TestCase(-0.38f, -0.5f)]
        [TestCase(-1.63f, -1.75f)]
        public void EncaixarArredondaParaMultiploDeVinteECincoCentimetros(float entrada, float esperado)
        {
            float resultado = LogicaDecoracao.Encaixar(entrada);
            Assert.That(resultado, Is.EqualTo(esperado).Within(0.0001f));
            if (esperado == 0f) Assert.That(BitConverter.DoubleToInt64Bits(resultado), Is.Zero);
        }

        [Test]
        public void EncaixarTrataNanEInfinitoSemQuebrar()
        {
            Assert.That(LogicaDecoracao.Encaixar(float.NaN), Is.Zero);
            Assert.That(LogicaDecoracao.Encaixar(float.PositiveInfinity), Is.Zero);
            Assert.That(LogicaDecoracao.Encaixar(float.NegativeInfinity), Is.Zero);
        }

        [TestCase(0, 0f)]
        [TestCase(1, 15f)]
        [TestCase(6, 90f)]
        [TestCase(23, 345f)]
        [TestCase(24, 0f)]
        [TestCase(25, 15f)]
        [TestCase(48, 0f)]
        [TestCase(-1, 345f)]
        [TestCase(-2, 330f)]
        [TestCase(-24, 0f)]
        [TestCase(-25, 345f)]
        [TestCase(-48, 0f)]
        public void GiroMantemFaixaDeZeroATrezentosESessenta(int passos, float esperado)
        {
            float angulo = LogicaDecoracao.Giro(passos);
            Assert.That(angulo, Is.EqualTo(esperado).Within(0.0001f));
            Assert.That(angulo, Is.GreaterThanOrEqualTo(0f));
            Assert.That(angulo, Is.LessThan(360f));
        }

        [Test]
        public void GiroNaoEstouraComIntMinValue()
        {
            float angulo = LogicaDecoracao.Giro(int.MinValue);
            Assert.That(angulo, Is.GreaterThanOrEqualTo(0f));
            Assert.That(angulo, Is.LessThan(360f));
        }

        [Test]
        public void ValidarRejeitaForaDoLimiteEValoresInvalidos()
        {
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 0, 0.75f),
                Is.EqualTo(MotivoConstrucao.Pode));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, -1, 0.75f),
                Is.EqualTo(MotivoConstrucao.ForaDoLimite));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 3, 0.75f),
                Is.EqualTo(MotivoConstrucao.ForaDoLimite));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, float.NaN, 0, 0.75f),
                Is.EqualTo(MotivoConstrucao.ForaDoLimite));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 0, float.PositiveInfinity),
                Is.EqualTo(MotivoConstrucao.ForaDoLimite));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, float.NegativeInfinity, 0, 0.75f),
                Is.EqualTo(MotivoConstrucao.ForaDoLimite));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoNan, 0.75f, 0, 0.75f),
                Is.EqualTo(MotivoConstrucao.ForaDoLimite));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, "", 0.75f, 0, 0.75f),
                Is.EqualTo(MotivoConstrucao.ForaDoLimite));
        }

        [Test]
        public void ValidarRespeitaFolgaNaBordaECirculoRealNaQuina()
        {
            // Encostado na aresta x = 1.5 (raio 0.5) e dentro da folga de 0,01 m: pode.
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoLarga, 1.0f, 0, 0.75f),
                Is.EqualTo(MotivoConstrucao.Pode));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoLarga, 1.005f, 0, 0.75f),
                Is.EqualTo(MotivoConstrucao.Pode));
            // Passou além da folga para a célula (1, 0) sem piso: SemPiso.
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoLarga, 1.02f, 0, 0.75f),
                Is.EqualTo(MotivoConstrucao.SemPiso));

            // Quina real do círculo: (0,0), (1,0) e (0,1) têm piso, mas (1,1) não tem.
            Fundacao(1, 0);
            Fundacao(0, 1);
            // Em (1.2, 1.2) com raio 0.4: quadrado invadiria (1,1), mas distância à quina (1.5, 1.5) é ~0.424 > 0.4.
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoQuina, 1.2f, 0, 1.2f),
                Is.EqualTo(MotivoConstrucao.Pode));
            // Em (1.25, 1.25) com raio 0.4: distância à quina é ~0.354 < 0.39, invade (1,1).
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoQuina, 1.25f, 0, 1.25f),
                Is.EqualTo(MotivoConstrucao.SemPiso));
        }

        [Test]
        public void ValidarDivisaDeDuasCelulasComESemPisoNaSegunda()
        {
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 1.5f, 0, 0.75f),
                Is.EqualTo(MotivoConstrucao.SemPiso));
            Fundacao(1, 0);
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 1.5f, 0, 0.75f),
                Is.EqualTo(MotivoConstrucao.Pode));
        }

        [Test]
        public void ValidarCelulasNegativasEBordasNegativas()
        {
            mapa = new MapaConstrucao(new DadosJangada());
            Fundacao(-1, -1);
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, -0.75f, 0, -0.75f),
                Is.EqualTo(MotivoConstrucao.Pode));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, -1.5f, 0, -0.75f),
                Is.EqualTo(MotivoConstrucao.SemPiso));

            Fundacao(-2, -1);
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, -1.5f, 0, -0.75f),
                Is.EqualTo(MotivoConstrucao.Pode));

            // Parede na borda oeste de (-1, -1): armazenada em (-2, 0, -1, lado 1), x = -1.5.
            Por(TiposPeca.Parede, x: -2, a: 0, z: -1, lado: 1);
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, -1.5f, 0, -0.75f),
                Is.EqualTo(MotivoConstrucao.SemEspaco));
            // Face +X dessa parede fica em -1.44; encostada em -1.19 pode.
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, -1.19f, 0, -0.75f),
                Is.EqualTo(MotivoConstrucao.Pode));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, -1.22f, 0, -0.75f),
                Is.EqualTo(MotivoConstrucao.SemEspaco));
        }

        [Test]
        public void ValidarSegundoETerceiroAndar()
        {
            Por(TiposPeca.Pilar, lado: 2);
            Por(TiposPeca.Piso, a: 1);
            Por(TiposPeca.Pilar, a: 1, lado: 2);
            Por(TiposPeca.Piso, a: 2);

            AdicionarDeco(DecoPadrao, 0.75f, 0, 0.75f);
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 0, 0.75f),
                Is.EqualTo(MotivoConstrucao.Ocupado));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 1, 0.75f),
                Is.EqualTo(MotivoConstrucao.Pode));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 2, 0.75f),
                Is.EqualTo(MotivoConstrucao.Pode));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 3, 0.75f),
                Is.EqualTo(MotivoConstrucao.ForaDoLimite));
        }

        [Test]
        public void ValidarOcupadoPorEstacaoEscadaEDesembarque()
        {
            Fundacao(1, 0);
            mapa.AvisarEstacao(1, 0, 0, true);
            // Encostada na aresta da célula (1, 0) com estação: pode.
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoLarga, 1.0f, 0, 0.75f),
                Is.EqualTo(MotivoConstrucao.Pode));
            // Entrando na célula (1, 0): Ocupado.
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoLarga, 1.02f, 0, 0.75f),
                Is.EqualTo(MotivoConstrucao.Ocupado));

            // Monta escada em (0, 0, 0) subindo para +Z, desembarcando em (0, 1, 1).
            Fundacao(0, 1);
            Fundacao(1, 1);
            Por(TiposPeca.Pilar, x: 0, a: 0, z: 1, lado: 2);
            Por(TiposPeca.Piso, x: 0, a: 1, z: 1);
            Por(TiposPeca.Pilar, x: 1, a: 0, z: 1, lado: 2);
            Por(TiposPeca.Piso, x: 1, a: 1, z: 1);
            Por(TiposPeca.Escada, x: 0, a: 0, z: 0, giro: 0);

            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 0, 0.75f),
                Is.EqualTo(MotivoConstrucao.Ocupado));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 1, 2.25f),
                Is.EqualTo(MotivoConstrucao.Ocupado));
            // Outra célula no andar 1 fora do desembarque: pode.
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 2.25f, 1, 2.25f),
                Is.EqualTo(MotivoConstrucao.Pode));
        }

        [Test]
        public void ValidarDuasDecoracoesEncostadasPodeSobrepostasNao()
        {
            AdicionarDeco(DecoPadrao, 0.5f, 0, 0.75f);
            // Soma dos raios = 0.50 m. Encostada (0.50) e dentro da folga (0.495): pode.
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 1.0f, 0, 0.75f),
                Is.EqualTo(MotivoConstrucao.Pode));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.995f, 0, 0.75f),
                Is.EqualTo(MotivoConstrucao.Pode));
            // Sobreposta em 0.02 m (distância 0.48 < 0.49): Ocupado.
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.98f, 0, 0.75f),
                Is.EqualTo(MotivoConstrucao.Ocupado));
        }

        [TestCase(TiposPeca.Parede)]
        [TestCase(TiposPeca.MeiaParede)]
        [TestCase(TiposPeca.Janela)]
        [TestCase(TiposPeca.Cerca)]
        public void ValidarBordaEncostadaPodeAtravessadaNao(string tipo)
        {
            Fundacao(0, 1);
            Por(tipo, x: 0, a: 0, z: 0, lado: 0); // z = 1.5, face -Z em 1.44.
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 0, 1.19f),
                Is.EqualTo(MotivoConstrucao.Pode));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 0, 1.195f),
                Is.EqualTo(MotivoConstrucao.Pode));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 0, 1.22f),
                Is.EqualTo(MotivoConstrucao.SemEspaco));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 0, 1.5f),
                Is.EqualTo(MotivoConstrucao.SemEspaco));
        }

        [Test]
        public void ValidarPortaMantemPassagemLivreDosDoisLados()
        {
            Fundacao(0, 1);
            PecaConstruida porta = Por(TiposPeca.Porta, x: 0, a: 0, z: 0, lado: 0); // z = 1.5, vão 0.90..2.10.
            // Lado -Z: 0.65 + 0.25 = 0.90 (encostado na zona livre -> pode); 0.70 invade -> SemEspaco.
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 0, 0.65f),
                Is.EqualTo(MotivoConstrucao.Pode));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 0, 0.70f),
                Is.EqualTo(MotivoConstrucao.SemEspaco));
            // Lado +Z: 2.35 - 0.25 = 2.10 (pode); 2.30 invade -> SemEspaco.
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 0, 2.35f),
                Is.EqualTo(MotivoConstrucao.Pode));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 0, 2.30f),
                Is.EqualTo(MotivoConstrucao.SemEspaco));
            // Mesmo aberta, a passagem da porta continua reservada.
            porta.aberta = true;
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 0, 1.0f),
                Is.EqualTo(MotivoConstrucao.SemEspaco));
        }

        [Test]
        public void ValidarRespeitaAlturaDoTetoRetoEInclinado()
        {
            Por(TiposPeca.Pilar, lado: 2);
            PecaConstruida piso = Por(TiposPeca.Piso, a: 1); // TetoEm = 2.2 m.
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoAltaCabe, 0.75f, 0, 0.75f),
                Is.EqualTo(MotivoConstrucao.Pode));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoAltaNao, 0.75f, 0, 0.75f),
                Is.EqualTo(MotivoConstrucao.SemEspaco));

            mapa.Remover(piso.id);
            Por(TiposPeca.TelhadoInclinado, a: 1, giro: 0); // sobe para +Z: teto vai de 2.2 a 3.4 m.
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoInclinado, 0.75f, 0, 0.25f),
                Is.EqualTo(MotivoConstrucao.SemEspaco));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoInclinado, 0.75f, 0, 1.25f),
                Is.EqualTo(MotivoConstrucao.Pode));
        }

        [Test]
        public void ValidarRespeitaLimiteDeOitentaEOrdemDosMotivos()
        {
            mapa = new MapaConstrucao(new DadosJangada());
            for (int x = 0; x < 10; x++)
                for (int z = 0; z < 10; z++) Fundacao(x, z);

            for (int i = 0; i < LogicaDecoracao.Maximo - 1; i++)
                AdicionarDeco(DecoPadrao, (i % 10 + 0.5f) * 1.5f, 0, (i / 10 + 0.5f) * 1.5f);

            // 80ª decoração ainda pode.
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 9.5f * 1.5f, 0, 7.5f * 1.5f),
                Is.EqualTo(MotivoConstrucao.Pode));
            AdicionarDeco(DecoPadrao, 9.5f * 1.5f, 0, 7.5f * 1.5f);

            // 81ª dá ForaDoLimite mesmo em lugar sem piso.
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 0, 8.5f * 1.5f),
                Is.EqualTo(MotivoConstrucao.ForaDoLimite));
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 100f, 0, 100f),
                Is.EqualTo(MotivoConstrucao.ForaDoLimite));
        }

        [Test]
        public void MirarAcertaAndarCertoEncaixaEParaNaParede()
        {
            Fundacao(0, 1);
            Por(TiposPeca.Pilar, x: 0, a: 0, z: 1, lado: 2);
            Por(TiposPeca.Piso, x: 0, a: 1, z: 1);

            // Olhando para baixo sobre (0, 1): pega andar 1 (primeiro de cima para baixo) e encaixa em 0,25 m.
            Assert.That(LogicaDecoracao.Mirar(mapa, new Vector3(0.82f, 4f, 2.33f), Vector3.down, 5f,
                out float x, out int andar, out float z), Is.True);
            Assert.That(andar, Is.EqualTo(1));
            Assert.That(x, Is.EqualTo(0.75f).Within(0.0001f));
            Assert.That(z, Is.EqualTo(2.25f).Within(0.0001f));

            // Olhando para baixo sobre (0, 0) onde não há 2º andar: cai no andar 0.
            Assert.That(LogicaDecoracao.Mirar(mapa, new Vector3(0.68f, 4f, 0.81f), Vector3.down, 5f,
                out x, out andar, out z), Is.True);
            Assert.That(andar, Is.Zero);
            Assert.That(x, Is.EqualTo(0.75f).Within(0.0001f));
            Assert.That(z, Is.EqualTo(0.75f).Within(0.0001f));

            // Fora do alcance: false.
            Assert.That(LogicaDecoracao.Mirar(mapa, new Vector3(0.75f, 4f, 0.75f), Vector3.down, 3.5f,
                out _, out _, out _), Is.False);

            // Parede entre (0, 0) e (0, 1) bloqueia o raio que tenta acertar o piso atrás dela.
            PecaConstruida parede = Por(TiposPeca.Parede, x: 0, a: 0, z: 0, lado: 0);
            Vector3 origem = new Vector3(0.75f, 1.6f, 0.5f);
            Vector3 paraTras = new Vector3(0f, -1.6f, 1.75f);
            Assert.That(LogicaDecoracao.Mirar(mapa, origem, paraTras, 5f, out _, out _, out _), Is.False);

            // Antes da parede acerta normalmente.
            Vector3 paraFrente = new Vector3(0f, -1.6f, 0.5f);
            Assert.That(LogicaDecoracao.Mirar(mapa, origem, paraFrente, 5f, out x, out andar, out z), Is.True);
            Assert.That(andar, Is.Zero);
            Assert.That(z, Is.EqualTo(1.0f).Within(0.0001f));

            // Porta aberta deixa o raio passar; fechada bloqueia.
            mapa.Remover(parede.id);
            PecaConstruida porta = Por(TiposPeca.Porta, x: 0, a: 0, z: 0, lado: 0);
            Assert.That(LogicaDecoracao.Mirar(mapa, origem, paraTras, 5f, out _, out _, out _), Is.False);
            porta.aberta = true;
            Assert.That(LogicaDecoracao.Mirar(mapa, origem, paraTras, 5f, out x, out andar, out z), Is.True);
            Assert.That(andar, Is.Zero);
            Assert.That(z, Is.EqualTo(2.25f).Within(0.0001f));
        }

        [Test]
        public void MirarRecusaRaioParaCimaParaleloZeroENan()
        {
            Vector3 origem = new Vector3(0.75f, 1.5f, 0.75f);
            Assert.That(LogicaDecoracao.Mirar(mapa, origem, Vector3.up, 5f, out float x, out int a, out float z), Is.False);
            Assert.That(float.IsNaN(x) || float.IsNaN(z), Is.False);
            Assert.That(LogicaDecoracao.Mirar(mapa, origem, Vector3.forward, 5f, out x, out a, out z), Is.False);
            Assert.That(LogicaDecoracao.Mirar(mapa, origem, Vector3.zero, 5f, out x, out a, out z), Is.False);
            Assert.That(LogicaDecoracao.Mirar(mapa, origem, new Vector3(0f, float.NaN, 0f), 5f, out x, out a, out z), Is.False);
            Assert.That(float.IsNaN(x) || float.IsNaN(z), Is.False);
            Assert.That(LogicaDecoracao.Mirar(mapa, new Vector3(float.NaN, 1f, 0f), Vector3.down, 5f, out x, out a, out z), Is.False);
            Assert.That(LogicaDecoracao.Mirar(mapa, origem, Vector3.down, -1f, out _, out _, out _), Is.False);
        }

        [Test]
        public void MirarExistentePegaMaisPertoERespeitaParede()
        {
            Fundacao(0, 1);
            DecoracaoLivre perto = AdicionarDeco(DecoPadrao, 0.75f, 0, 0.75f);
            DecoracaoLivre longe = AdicionarDeco(DecoPadrao, 0.75f, 0, 2.25f);

            Vector3 origem = new Vector3(0.75f, 0.25f, 0f);
            Assert.That(LogicaDecoracao.MirarExistente(mapa, Medidas, origem, Vector3.forward, 5f,
                out int id, out float dist), Is.True);
            Assert.That(id, Is.EqualTo(perto.id));
            Assert.That(dist, Is.EqualTo(0.5f).Within(0.001f));

            // Fora do alcance não acerta.
            Assert.That(LogicaDecoracao.MirarExistente(mapa, Medidas, origem, Vector3.forward, 0.4f,
                out _, out _), Is.False);

            // Raio vertical de cima acerta a tampa superior do cilindro (altura 0.5).
            Assert.That(LogicaDecoracao.MirarExistente(mapa, Medidas, new Vector3(0.75f, 2f, 0.75f), Vector3.down, 3f,
                out id, out dist), Is.True);
            Assert.That(id, Is.EqualTo(perto.id));
            Assert.That(dist, Is.EqualTo(1.5f).Within(0.001f));

            // Remove a da frente e põe parede no meio: a de trás fica escondida.
            mapa.Dados.decoracoes.Remove(perto);
            PecaConstruida parede = Por(TiposPeca.Parede, x: 0, a: 0, z: 0, lado: 0);
            Assert.That(LogicaDecoracao.MirarExistente(mapa, Medidas, origem, Vector3.forward, 5f,
                out _, out _), Is.False);

            // Porta aberta não esconde; fechada esconde.
            mapa.Remover(parede.id);
            PecaConstruida porta = Por(TiposPeca.Porta, x: 0, a: 0, z: 0, lado: 0);
            Assert.That(LogicaDecoracao.MirarExistente(mapa, Medidas, origem, Vector3.forward, 5f,
                out _, out _), Is.False);
            porta.aberta = true;
            Assert.That(LogicaDecoracao.MirarExistente(mapa, Medidas, origem, Vector3.forward, 5f,
                out id, out dist), Is.True);
            Assert.That(id, Is.EqualTo(longe.id));
            Assert.That(dist, Is.EqualTo(2.0f).Within(0.001f));
        }

        [Test]
        public void OcupaCelulaRespeitaDivisaFolgaEAndar()
        {
            Fundacao(1, 0);
            // Encostada na aresta x = 1.5: ocupa (0, 0), não ocupa (1, 0).
            AdicionarDeco(DecoLarga, 1.0f, 0, 0.75f);
            Assert.That(LogicaDecoracao.OcupaCelula(mapa, Medidas, 0, 0, 0), Is.True);
            Assert.That(LogicaDecoracao.OcupaCelula(mapa, Medidas, 1, 0, 0), Is.False);
            Assert.That(LogicaDecoracao.OcupaCelula(mapa, Medidas, 0, 1, 0), Is.False);

            // Na divisa: ocupa as duas células.
            mapa.Dados.decoracoes.Clear();
            AdicionarDeco(DecoPadrao, 1.5f, 0, 0.75f);
            Assert.That(LogicaDecoracao.OcupaCelula(mapa, Medidas, 0, 0, 0), Is.True);
            Assert.That(LogicaDecoracao.OcupaCelula(mapa, Medidas, 1, 0, 0), Is.True);
        }

        [Test]
        public void ConflitaComPecaDetectaEscadaParedePortaPilarEPisoBaixo()
        {
            Fundacao(0, 1);
            // Decoração baixa no centro de (0, 0).
            AdicionarDeco(DecoPadrao, 0.75f, 0, 0.75f);
            Assert.That(LogicaDecoracao.ConflitaComPeca(mapa, Medidas, new LugarPeca(TiposPeca.Escada, 0, 0, 0)), Is.True);
            Assert.That(LogicaDecoracao.ConflitaComPeca(mapa, Medidas, new LugarPeca(TiposPeca.EscadaMao, 0, 0, 0)), Is.True);
            Assert.That(LogicaDecoracao.ConflitaComPeca(mapa, Medidas, new LugarPeca(TiposPeca.Parede, 0, 0, 0, 0)), Is.False);
            Assert.That(LogicaDecoracao.ConflitaComPeca(mapa, Medidas, new LugarPeca(TiposPeca.Piso, 0, 1, 0)), Is.False);
            Assert.That(LogicaDecoracao.ConflitaComPeca(mapa, Medidas, new LugarPeca(TiposPeca.Telhado, 0, 1, 0)), Is.False);

            // Decoração na frente da borda +Z: parede não atravessa (está em 0.75), mas porta (passagem 0.6 m) atravessa!
            Assert.That(LogicaDecoracao.ConflitaComPeca(mapa, Medidas, new LugarPeca(TiposPeca.Porta, 0, 0, 0, 0)), Is.True);

            // Decoração atravessando a borda +Z (z = 1.5): conflita com parede e pilar na borda.
            mapa.Dados.decoracoes.Clear();
            AdicionarDeco(DecoPadrao, 0.75f, 0, 1.5f);
            Assert.That(LogicaDecoracao.ConflitaComPeca(mapa, Medidas, new LugarPeca(TiposPeca.Parede, 0, 0, 0, 0)), Is.True);
            Assert.That(LogicaDecoracao.ConflitaComPeca(mapa, Medidas, new LugarPeca(TiposPeca.MeiaParede, 0, 0, 0, 0)), Is.True);
            Assert.That(LogicaDecoracao.ConflitaComPeca(mapa, Medidas, new LugarPeca(TiposPeca.Cerca, 0, 0, 0, 0)), Is.True);
            Assert.That(LogicaDecoracao.ConflitaComPeca(mapa, Medidas, new LugarPeca(TiposPeca.Pilar, 0, 0, 0, 0)), Is.True);
            Assert.That(LogicaDecoracao.ConflitaComPeca(mapa, Medidas, new LugarPeca(TiposPeca.Pilar, 0, 0, 0, 2)), Is.False);

            // Decoração alta no andar 0: conflita com piso/telhado no andar 1 cujo teto (2.2 m) fica mais baixo.
            mapa.Dados.decoracoes.Clear();
            AdicionarDeco(DecoAltaNao, 0.75f, 0, 0.75f);
            Assert.That(LogicaDecoracao.ConflitaComPeca(mapa, Medidas, new LugarPeca(TiposPeca.Piso, 0, 1, 0)), Is.True);
            Assert.That(LogicaDecoracao.ConflitaComPeca(mapa, Medidas, new LugarPeca(TiposPeca.Telhado, 0, 1, 0)), Is.True);

            // Decoração no desembarque da escada no andar 1: conflita com escada subindo do andar 0 para ela.
            mapa.Dados.decoracoes.Clear();
            AdicionarDeco(DecoPadrao, 0.75f, 1, 2.25f);
            Assert.That(LogicaDecoracao.ConflitaComPeca(mapa, Medidas, new LugarPeca(TiposPeca.Escada, 0, 0, 0, giro: 0)), Is.True);
            Assert.That(LogicaDecoracao.ConflitaComPeca(mapa, Medidas, new LugarPeca(TiposPeca.Escada, 0, 0, 0, giro: 1)), Is.False);
        }

        [Test]
        public void SemApoioListaQuemPerdeuPisoReaproveitandoSaidaSemAlterarDados()
        {
            Fundacao(1, 0);
            DecoracaoLivre firme = AdicionarDeco(DecoLarga, 1.0f, 0, 0.75f); // só encosta em (1, 0)
            DecoracaoLivre ponte = AdicionarDeco(DecoPadrao, 1.5f, 0, 0.75f); // cruza (0, 0) e (1, 0)
            DecoracaoLivre emCima = AdicionarDeco(DecoPadrao, 2.25f, 0, 0.75f); // inteira em (1, 0)

            var saida = new List<int> { -999 };
            LogicaDecoracao.SemApoio(mapa, Medidas, saida);
            Assert.That(saida, Is.Empty);

            // Tira o piso (1, 0): caem "ponte" e "emCima"; "firme" continua apoiada em (0, 0).
            mapa.AvisarFundacao(1, 0, false);
            saida.Add(-555);
            LogicaDecoracao.SemApoio(mapa, Medidas, saida);
            Assert.That(saida, Is.EquivalentTo(new[] { ponte.id, emCima.id }));
            Assert.That(mapa.Dados.decoracoes.Count, Is.EqualTo(3));
            Assert.That(firme.id, Is.GreaterThan(0));
        }

        [Test]
        public void ListasNulasEItensInvalidosNaoQuebram()
        {
            mapa.Dados.decoracoes = null;
            Assert.That(LogicaDecoracao.Validar(mapa, null, DecoPadrao, 0.75f, 0, 0.75f), Is.EqualTo(MotivoConstrucao.Pode));
            Assert.That(LogicaDecoracao.MirarExistente(mapa, null, new Vector3(0.75f, 1f, 0f), Vector3.forward, 5f, out _, out _), Is.False);
            Assert.That(LogicaDecoracao.OcupaCelula(mapa, null, 0, 0, 0), Is.False);
            Assert.That(LogicaDecoracao.ConflitaComPeca(mapa, null, new LugarPeca(TiposPeca.Parede, 0, 0, 0)), Is.False);
            var saida = new List<int> { 42 };
            LogicaDecoracao.SemApoio(mapa, null, saida);
            Assert.That(saida, Is.Empty);
            LogicaDecoracao.SemApoio(mapa, null, null);

            mapa.Dados.decoracoes = new List<DecoracaoLivre>
            {
                null,
                new DecoracaoLivre { id = 10, tipo = null, andar = 0, x = 0.75f, z = 0.75f },
                new DecoracaoLivre { id = 11, tipo = "", andar = 0, x = 50f, z = 50f }
            };
            Assert.That(LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 0, 0.75f), Is.EqualTo(MotivoConstrucao.Ocupado));
            Assert.That(LogicaDecoracao.OcupaCelula(mapa, Medidas, 0, 0, 0), Is.True);
            Assert.That(LogicaDecoracao.MirarExistente(mapa, Medidas, new Vector3(0.75f, 0.25f, 0f), Vector3.forward, 5f, out int id, out _), Is.True);
            Assert.That(id, Is.EqualTo(10));
            LogicaDecoracao.SemApoio(mapa, Medidas, saida);
            Assert.That(saida, Is.EquivalentTo(new[] { 11 }));
        }

        [Test]
        public void OitentaDecoracoesSemAlocacaoNoValidarMirarEMirarExistente()
        {
            mapa = new MapaConstrucao(new DadosJangada());
            for (int x = 0; x < 10; x++)
                for (int z = 0; z < 10; z++) Fundacao(x, z);
            Por(TiposPeca.Parede, x: 4, a: 0, z: 4, lado: 0);
            Por(TiposPeca.Porta, x: 5, a: 0, z: 5, lado: 1);

            for (int i = 0; i < LogicaDecoracao.Maximo - 1; i++)
                AdicionarDeco(DecoPadrao, (i % 10 + 0.5f) * 1.5f, 0, (i / 10 + 0.5f) * 1.5f);

            Vector3 origemMira = new Vector3(6.75f, 1.8f, 5.25f);
            Vector3 dirMira = new Vector3(0.2f, -1f, 0.3f).normalized;
            Vector3 origemExistente = new Vector3(0.75f, 0.25f, -0.5f);

            // Caminho completo com 79 decorações (percorre piso, sobreposição, paredes e teto).
            for (int i = 0; i < 50; i++)
                LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 9.5f * 1.5f, 0, 7.5f * 1.5f);

            System.Action completo = () =>
            {
                for (int i = 0; i < 1000; i++)
                    LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 9.5f * 1.5f, 0, 7.5f * 1.5f);
            };
            int primeiraVez = ContadorLixo.Alocacoes(completo);
            int lixoCompleto = ContadorLixo.Alocacoes(completo);
            TestContext.WriteLine($"lixo do validar: {primeiraVez} alocação(ões) na 1ª vez e {lixoCompleto} na 2ª (1.000 chamadas cada)");
            Assert.That(lixoCompleto, Is.Zero, "Validar no caminho completo (79 decorações) não deve alocar.");

            long inicio79 = Stopwatch.GetTimestamp();
            for (int i = 0; i < 1000; i++)
                LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 9.5f * 1.5f, 0, 7.5f * 1.5f);
            double media79Ms = (Stopwatch.GetTimestamp() - inicio79) * 1000.0 / Stopwatch.Frequency / 1000.0;

            // Completa 80 decorações: aquece e mede 1.000 chamadas de Validar + Mirar + MirarExistente.
            AdicionarDeco(DecoPadrao, 9.5f * 1.5f, 0, 7.5f * 1.5f);
            Assert.That(mapa.Dados.decoracoes.Count, Is.EqualTo(LogicaDecoracao.Maximo));

            for (int i = 0; i < 50; i++)
            {
                LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 0, 8.5f * 1.5f);
                LogicaDecoracao.Mirar(mapa, origemMira, dirMira, 6f, out _, out _, out _);
                LogicaDecoracao.MirarExistente(mapa, Medidas, origemExistente, Vector3.forward, 6f, out _, out _);
            }

            System.Action tudo = () =>
            {
                for (int i = 0; i < 1000; i++)
                {
                    LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 0, 8.5f * 1.5f);
                    LogicaDecoracao.Mirar(mapa, origemMira, dirMira, 6f, out _, out _, out _);
                    LogicaDecoracao.MirarExistente(mapa, Medidas, origemExistente, Vector3.forward, 6f, out _, out _);
                }
            };
            int primeiraTudo = ContadorLixo.Alocacoes(tudo);
            int lixo = ContadorLixo.Alocacoes(tudo);
            TestContext.WriteLine($"lixo com 80: {primeiraTudo} alocação(ões) na 1ª vez e {lixo} na 2ª (3.000 chamadas cada)");
            Assert.That(lixo, Is.Zero, "Validar, Mirar e MirarExistente com 80 decorações não devem alocar.");

            long inicio80 = Stopwatch.GetTimestamp();
            for (int i = 0; i < 1000; i++)
                LogicaDecoracao.Validar(mapa, Medidas, DecoPadrao, 0.75f, 0, 8.5f * 1.5f);
            double media80Ms = (Stopwatch.GetTimestamp() - inicio80) * 1000.0 / Stopwatch.Frequency / 1000.0;

            TestContext.WriteLine("Validar (79 decorações, caminho completo): média de " + media79Ms.ToString("F6") +
                " ms; (80 decorações, teto): média de " + media80Ms.ToString("F6") + " ms (EditMode; medir também no S24 FE).");
        }
    }
}
