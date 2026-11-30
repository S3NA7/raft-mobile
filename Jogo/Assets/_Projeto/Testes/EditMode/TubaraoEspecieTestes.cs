using System;
using System.Collections.Generic;
using Jogo.Combate;
using Jogo.Core;
using Jogo.Ferramentas;
using Jogo.Inimigos;
using Jogo.Qualidade;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Jogo.Testes
{
    public sealed class TubaraoEspecieTestes
    {
        private EspecieTubarao comum, martelo;
        private Balanceamento balanceamento;
        private static object alocacaoIntencional;

        [SetUp]
        public void Preparar()
        {
            balanceamento = ScriptableObject.CreateInstance<Balanceamento>();
            comum = ScriptableObject.CreateInstance<EspecieTubarao>();
            martelo = ScriptableObject.CreateInstance<EspecieTubarao>();
            comum.AplicarPadroesIniciais(balanceamento, false);
            martelo.AplicarPadroesIniciais(balanceamento, true);
        }

        [TearDown]
        public void Limpar()
        {
            Object.DestroyImmediate(comum);
            Object.DestroyImmediate(martelo);
            Object.DestroyImmediate(balanceamento);
        }

        [Test]
        public void InvulnerabilidadeBarraAntesEAceitaNoInstanteExato()
        {
            var dados = new DadosTubarao();
            var regra = new LogicaTubarao(comum.Parametros, dados, 0d);
            Assert.That(regra.ReceberGolpe(25f, 0d), Is.EqualTo(ResultadoGolpeTubarao.Atingido));
            double fim = regra.InvulneravelAte;
            Assert.That(regra.ReceberGolpe(25f, fim - 0.000001d), Is.EqualTo(ResultadoGolpeTubarao.Barrado));
            Assert.That(regra.VidaAtual, Is.EqualTo(comum.vida - 25f).Within(0.0001f));
            Assert.That(regra.GolpesFaltantes, Is.EqualTo(2));
            Assert.That(regra.ReceberGolpe(25f, fim), Is.EqualTo(ResultadoGolpeTubarao.Atingido));
            Assert.That(regra.GolpesFaltantes, Is.EqualTo(1));
        }

        [Test]
        public void DoisGolpesNaoEspantamTerceiroEspantaEZeraSemCancelarProtecao()
        {
            var regra = new LogicaTubarao(comum.Parametros, new DadosTubarao(), 0d);
            Assert.That(regra.ReceberGolpe(1f, 0d), Is.EqualTo(ResultadoGolpeTubarao.Atingido));
            Assert.That(regra.ReceberGolpe(1f, regra.InvulneravelAte), Is.EqualTo(ResultadoGolpeTubarao.Atingido));
            Assert.That(regra.GolpesFaltantes, Is.EqualTo(1));
            double terceiro = regra.InvulneravelAte;
            Assert.That(regra.ReceberGolpe(1f, terceiro), Is.EqualTo(ResultadoGolpeTubarao.Recuou));
            Assert.That(regra.GolpesFaltantes, Is.EqualTo(3));
            Assert.That(regra.ReceberGolpe(1f, terceiro), Is.EqualTo(ResultadoGolpeTubarao.Barrado));
            Assert.That(regra.ReceberGolpe(1f, regra.InvulneravelAte), Is.EqualTo(ResultadoGolpeTubarao.Atingido));
            regra.Recuar();
            Assert.That(regra.GolpesFaltantes, Is.EqualTo(3));
        }

        [Test]
        public void SequenciaExpiraNoPrazoEGolpeBarradoNaoAdiaPrazo()
        {
            var regra = new LogicaTubarao(comum.Parametros, new DadosTubarao(), 0d);
            regra.ReceberGolpe(1f, 0d);
            Assert.That(regra.ReceberGolpe(1f, comum.invulnerabilidade / 2d), Is.EqualTo(ResultadoGolpeTubarao.Barrado));
            Assert.That(regra.Atualizar(comum.tempoSemApanhar - 0.000001d), Is.True);
            Assert.That(regra.GolpesFaltantes, Is.EqualTo(2));
            Assert.That(regra.Atualizar(comum.tempoSemApanhar), Is.True);
            Assert.That(regra.GolpesFaltantes, Is.EqualTo(3));
            Assert.That(regra.ReceberGolpe(1f, comum.tempoSemApanhar), Is.EqualTo(ResultadoGolpeTubarao.Atingido));
            Assert.That(regra.GolpesFaltantes, Is.EqualTo(2));
        }

        [Test]
        public void MorteTemPrioridadeSobreTerceiroGolpeENaoRepeteSaque()
        {
            var dados = new DadosTubarao();
            var regra = new LogicaTubarao(comum.Parametros, dados, 0d);
            regra.ReceberGolpe(1f, 0d);
            regra.ReceberGolpe(1f, regra.InvulneravelAte);
            double morte = regra.InvulneravelAte;
            Assert.That(regra.ReceberGolpe(comum.vida, morte), Is.EqualTo(ResultadoGolpeTubarao.Morreu));
            Assert.That(dados.vida, Is.Zero);
            Assert.That(dados.renasceEm, Is.EqualTo(morte + comum.tempoRenascer));
            double prazo = dados.renasceEm;
            Assert.That(regra.ReceberGolpe(1f, morte + 1d), Is.EqualTo(ResultadoGolpeTubarao.Barrado));
            Assert.That(dados.renasceEm, Is.EqualTo(prazo));
            Assert.That(regra.Vivo, Is.False);
        }

        [Test]
        public void RespawnSalvoRecarregaAntesNoPrazoEDepoisSemRessuscitarNaCarga()
        {
            var dados = new DadosTubarao();
            var regra = new LogicaTubarao(comum.Parametros, dados, 10d);
            Assert.That(regra.ReceberGolpe(comum.vida, 10d), Is.EqualTo(ResultadoGolpeTubarao.Morreu));
            double prazo = dados.renasceEm;
            string json = JsonUtility.ToJson(dados);
            var salvo = JsonUtility.FromJson<DadosTubarao>(json);
            var antes = new LogicaTubarao(comum.Parametros, salvo, prazo - 1d);
            Assert.That(antes.Vivo, Is.False);
            Assert.That(antes.TentarRenascer(prazo - 0.000001d), Is.False);
            Assert.That(salvo.renasceEm, Is.EqualTo(prazo));
            Assert.That(antes.TentarRenascer(prazo), Is.True);
            Assert.That(antes.VidaAtual, Is.EqualTo(comum.vida));
            Assert.That(salvo.renasceEm, Is.EqualTo(-1d));
            Assert.That(antes.TentarRenascer(prazo), Is.False);
            var depois = new LogicaTubarao(comum.Parametros, JsonUtility.FromJson<DadosTubarao>(json), prazo + 10d);
            Assert.That(depois.Vivo, Is.False, "A carga não pode entregar saque nem ativar um objeto por conta própria.");
            Assert.That(depois.TentarRenascer(prazo + 10d), Is.True);
        }

        [Test]
        public void UmParaQuatroEVoltaPreservaFracaoInclusiveAoRecarregar()
        {
            var escala = new EscalaCoop { quatroJogadores = 2f };
            var dados = new DadosTubarao();
            var regra = new LogicaTubarao(comum.Parametros, dados, 0d, escala);
            regra.ReceberGolpe(comum.vida / 4f, 0d);
            double fracao = regra.FracaoVida;
            float salvoAntes = dados.vida;
            regra.AtualizarJogadores(escala, 4);
            Assert.That(regra.VidaMaxima, Is.EqualTo(comum.vida * 2f));
            Assert.That(regra.FracaoVida, Is.EqualTo(fracao));
            Assert.That(regra.VidaAtual, Is.EqualTo(salvoAntes * 2f));
            Assert.That(dados.vida, Is.EqualTo(salvoAntes));
            regra.AtualizarJogadores(escala, 1);
            Assert.That(regra.VidaAtual, Is.EqualTo(salvoAntes));
            regra.AtualizarJogadores(escala, 4);
            var recarregado = new LogicaTubarao(comum.Parametros,
                JsonUtility.FromJson<DadosTubarao>(JsonUtility.ToJson(dados)), 1d, escala, 1);
            Assert.That(recarregado.FracaoVida, Is.EqualTo(fracao));
            Assert.That(recarregado.VidaAtual, Is.EqualTo(salvoAntes));
            regra.ReceberGolpe(regra.VidaMaxima, 1d);
            double prazo = regra.RenasceEm;
            regra.AtualizarJogadores(escala, 1);
            Assert.That(regra.Vivo, Is.False);
            Assert.That(regra.VidaAtual, Is.Zero);
            Assert.That(regra.RenasceEm, Is.EqualTo(prazo));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void EscalaInvalidaNaoMataNemCura(float valor)
        {
            var regra = new LogicaTubarao(comum.Parametros, new DadosTubarao(), 0d);
            regra.ReceberGolpe(25f, 0d);
            double fracao = regra.FracaoVida;
            regra.AtualizarJogadores(new EscalaCoop { quatroJogadores = valor }, 4);
            Assert.That(regra.VidaMaxima, Is.EqualTo(comum.vida));
            Assert.That(regra.FracaoVida, Is.EqualTo(fracao));
            Assert.That(regra.Vivo, Is.True);
        }

        [Test]
        public void EscalasExtremasMantemValoresFinitosESemMortePorArredondamento()
        {
            var escala = new EscalaCoop { quatroJogadores = float.MaxValue };
            var regra = new LogicaTubarao(comum.Parametros, new DadosTubarao { vida = float.Epsilon }, 0d);
            double fracao = regra.FracaoVida;
            regra.AtualizarJogadores(escala, 4);
            Assert.That(regra.VidaMaxima, Is.EqualTo(float.MaxValue));
            Assert.That(float.IsInfinity(regra.VidaAtual), Is.False);
            escala.quatroJogadores = float.Epsilon;
            regra.AtualizarJogadores(escala, 4);
            Assert.That(regra.VidaAtual, Is.GreaterThan(0f));
            Assert.That(regra.FracaoVida, Is.EqualTo(fracao));
        }

        [TestCase(-1f)]
        [TestCase(-100f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void VidaAntigaOuInvalidaRecuperaCheiaMasPrazoDeMortoPrevalece(float vida)
        {
            var dados = new DadosTubarao { vida = vida, renasceEm = -50d, especie = "nao_existe" };
            var regra = new LogicaTubarao(comum.Parametros, dados, -10d);
            Assert.That(regra.VidaAtual, Is.EqualTo(comum.vida));
            Assert.That(dados.especie, Is.EqualTo(LogicaTubarao.IdComum));
            Assert.That(dados.renasceEm, Is.EqualTo(-1d));
            dados.vida = vida;
            dados.renasceEm = 50d;
            var morto = new LogicaTubarao(comum.Parametros, dados, 0d);
            Assert.That(morto.Vivo, Is.False);
            Assert.That(morto.TentarRenascer(49d), Is.False);
            Assert.That(morto.TentarRenascer(50d), Is.True);
        }

        [TestCase(-1d)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        public void MortoSemPrazoValidoRecebeEsperaCompleta(double prazo)
        {
            var dados = new DadosTubarao { vida = 0f, renasceEm = prazo };
            var regra = new LogicaTubarao(comum.Parametros, dados, 10d);
            Assert.That(dados.renasceEm, Is.EqualTo(10d + comum.tempoRenascer));
            Assert.That(regra.TentarRenascer(10d), Is.False);
            Assert.That(regra.TentarRenascer(dados.renasceEm), Is.True);
        }

        [Test]
        public void ListaVaziaPreservaMorteLegadaEListaPreenchidaTemPrioridade()
        {
            var destino = new DadosTubarao();
            var lista = new List<DadosTubarao>();
            Assert.That(LogicaTubarao.CopiarRegistroOuLegado(lista, 0, 100d, destino), Is.True);
            var regra = new LogicaTubarao(comum.Parametros, destino, 10d);
            Assert.That(regra.Vivo, Is.False);
            Assert.That(regra.TentarRenascer(99d), Is.False);
            Assert.That(lista, Is.Empty, "Cabe ao integrador inserir o registro apenas na carga.");
            Assert.That(LogicaTubarao.CopiarRegistroOuLegado(lista, 1, 100d, destino), Is.False);
            Assert.That(LogicaTubarao.CopiarRegistroOuLegado(null, 0, -1d, destino), Is.True);
            Assert.That(new LogicaTubarao(comum.Parametros, destino, 0d).Vivo, Is.True);
            lista.Add(new DadosTubarao { especie = "martelo", vida = 100f, renasceEm = -1d });
            Assert.That(LogicaTubarao.CopiarRegistroOuLegado(lista, 0, 100d, destino), Is.True);
            Assert.That(destino.especie, Is.EqualTo("martelo"));
            Assert.That(destino.vida, Is.EqualTo(100f));
            Assert.That(destino.renasceEm, Is.EqualTo(-1d));
            lista[0] = null;
            Assert.That(LogicaTubarao.CopiarRegistroOuLegado(lista, 0, 100d, destino), Is.True);
            Assert.That(destino.renasceEm, Is.EqualTo(100d));
            Assert.That(LogicaTubarao.CopiarRegistroOuLegado(lista, 2, 100d, destino), Is.False);
            Assert.That(LogicaTubarao.CopiarRegistroOuLegado(lista, -1, 100d, destino), Is.False);
            Assert.That(LogicaTubarao.CopiarRegistroOuLegado(lista, 0, 100d, null), Is.False);
        }

        [Test]
        public void TempoRegressivoNaoLiberaGolpesNemRespawn()
        {
            var regra = new LogicaTubarao(comum.Parametros, new DadosTubarao(), 10d);
            regra.ReceberGolpe(25f, 10d);
            Assert.That(regra.ReceberGolpe(25f, 9d), Is.EqualTo(ResultadoGolpeTubarao.Barrado));
            Assert.That(regra.ReceberGolpe(25f, 10d), Is.EqualTo(ResultadoGolpeTubarao.Barrado));
            Assert.That(regra.Atualizar(double.NaN), Is.False);
            Assert.That(regra.Atualizar(double.PositiveInfinity), Is.False);
            Assert.That(regra.ReceberGolpe(comum.vida, regra.InvulneravelAte), Is.EqualTo(ResultadoGolpeTubarao.Morreu));
            double prazo = regra.RenasceEm;
            Assert.That(regra.TentarRenascer(-1d), Is.False);
            Assert.That(regra.TentarRenascer(double.NaN), Is.False);
            Assert.That(regra.RenasceEm, Is.EqualTo(prazo));
            Assert.That(regra.TentarRenascer(prazo), Is.True);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void DanoInvalidoNaoContaGolpeNemAtivaProtecao(float dano)
        {
            var regra = new LogicaTubarao(comum.Parametros, new DadosTubarao(), 0d);
            Assert.That(regra.ReceberGolpe(dano, 0d), Is.EqualTo(ResultadoGolpeTubarao.Barrado));
            Assert.That(regra.GolpesFaltantes, Is.EqualTo(3));
            Assert.That(regra.VidaAtual, Is.EqualTo(comum.vida));
            Assert.That(regra.ReceberGolpe(1f, 0d), Is.EqualTo(ResultadoGolpeTubarao.Atingido));
        }

        [Test]
        public void AtoELimiteAceitamSomenteAsVagasPermitidas()
        {
            Assert.That(LogicaTubarao.PodeAparecer(comum.Parametros, 0), Is.False);
            Assert.That(LogicaTubarao.PodeAparecer(comum.Parametros, 1), Is.True);
            Assert.That(LogicaTubarao.PodeAparecer(martelo.Parametros, 2), Is.False);
            Assert.That(LogicaTubarao.PodeAparecer(martelo.Parametros, 3), Is.True);
            Assert.That(LogicaTubarao.NormalizarEspecie(null), Is.EqualTo("comum"));
            Assert.That(LogicaTubarao.NormalizarEspecie("martelo"), Is.EqualTo("martelo"));
            Assert.That(LogicaTubarao.PodeAdicionar(0, false, 1), Is.True);
            Assert.That(LogicaTubarao.PodeAdicionar(1, false, 1), Is.False);
            Assert.That(LogicaTubarao.PodeAdicionar(1, true, 1), Is.True);
            Assert.That(LogicaTubarao.PodeAdicionar(1, false, 4), Is.True);
            Assert.That(LogicaTubarao.PodeAdicionar(2, true, 4), Is.False);
            Assert.That(LogicaTubarao.PodeAdicionar(-1, true, 4), Is.False);
            Assert.That(LogicaTubarao.LimiteAtivos(true, int.MaxValue), Is.EqualTo(2));
        }

        [Test]
        public void ConfiguracaoInvalidaEEspecieTrocadaSaoBarradasNaInicializacao()
        {
            Assert.That(comum.Parametros.Validos, Is.True);
            comum.vida = float.NaN;
            Assert.That(LogicaTubarao.PodeAparecer(comum.Parametros, 5), Is.False);
            Assert.Throws<ArgumentException>(() => new LogicaTubarao(comum.Parametros, new DadosTubarao(), 0d));
            Assert.Throws<ArgumentException>(() => new LogicaTubarao(martelo.Parametros, new DadosTubarao(), 0d));
            Assert.That(default(LogicaTubarao).TentarRenascer(0d), Is.False);
        }

        [Test]
        public void MontadorCriaPadroesMasNaoApagaPersonalizacao()
        {
            Assert.That(comum.vida, Is.InRange(260f, 300f));
            Assert.That(martelo.vida, Is.InRange(420f, 480f));
            Assert.That(martelo.velocidade, Is.GreaterThan(comum.velocidade));
            Assert.That(martelo.investida, Is.GreaterThan(comum.investida));
            Assert.That(martelo.danoJangada, Is.GreaterThan(comum.danoJangada));
            Assert.That(martelo.saque[0].id, Is.EqualTo("carne_tubarao"));
            Assert.That(martelo.saque[0].quantidade, Is.GreaterThan(comum.saque[0].quantidade));
            Assert.That(Resources.Load<Jogo.Itens.ItemDefinicao>("Itens/" + martelo.saque[0].id), Is.Not.Null);
            Assert.That(martelo.prefab, Is.Null);
            Assert.That(comum.danoJangada, Is.EqualTo(balanceamento.danoMordidaJangada));
            Assert.That(comum.intervaloAtaques.x, Is.EqualTo(balanceamento.intervaloAtaqueMinimo));
            Assert.That(comum.intervaloAtaques.y, Is.EqualTo(balanceamento.intervaloAtaqueMaximo));
            Assert.That(comum.tempoRenascer, Is.EqualTo(balanceamento.tempoRenascerTubarao));
            comum.vida = 333f;
            comum.invulnerabilidade = 0f;
            comum.id = "personalizado";
            comum.saque = null;
            string antes = JsonUtility.ToJson(comum);
            Assert.That(MontarEspeciesTubarao.Preparar(comum, false, true, balanceamento), Is.False);
            Assert.That(JsonUtility.ToJson(comum), Is.EqualTo(antes));
            Assert.That(MontarEspeciesTubarao.Preparar(martelo, true, true, balanceamento), Is.True);
            Assert.That(martelo.atoMinimo, Is.EqualTo(3));
        }

        [Test]
        public void OperacoesAquecidasNaoAlocamEContadorEnxergaControlePositivo()
        {
            var dados = new DadosTubarao();
            var destino = new DadosTubarao();
            var lista = new List<DadosTubarao> { dados };
            var escala = new EscalaCoop { quatroJogadores = 2f };
            var parametros = comum.Parametros;
            var regra = new LogicaTubarao(parametros, dados, 0d, escala);
            double tempo = 0d;
            int aceitos = 0, barrados = 0, recuos = 0, mortes = 0, retornos = 0;
            Action exercitar = () =>
            {
                for (int i = 0; i < 100; i++)
                {
                    tempo += parametros.tempoRenascer + parametros.tempoSemApanhar;
                    regra.Atualizar(tempo);
                    regra.AtualizarJogadores(escala, 4);
                    regra.AtualizarJogadores(escala, 1);
                    if (regra.ReceberGolpe(1f, tempo) == ResultadoGolpeTubarao.Atingido) aceitos++;
                    if (regra.ReceberGolpe(1f, tempo) == ResultadoGolpeTubarao.Barrado) barrados++;
                    tempo = regra.InvulneravelAte;
                    regra.ReceberGolpe(1f, tempo);
                    tempo = regra.InvulneravelAte;
                    if (regra.ReceberGolpe(1f, tempo) == ResultadoGolpeTubarao.Recuou) recuos++;
                    tempo = regra.InvulneravelAte;
                    if (regra.ReceberGolpe(regra.VidaMaxima, tempo) == ResultadoGolpeTubarao.Morreu) mortes++;
                    tempo = regra.RenasceEm;
                    if (regra.TentarRenascer(tempo)) retornos++;
                    LogicaTubarao.CopiarRegistroOuLegado(lista, 0, -1d, destino);
                    if (!LogicaTubarao.PodeAdicionar(2, true, 4)) barrados++;
                    if (LogicaTubarao.PodeAparecer(parametros, 1)) aceitos++;
                }
            };
            Action controle = () => alocacaoIntencional = new object();
            exercitar();
            ContadorLixo.Alocacoes(exercitar);
            ContadorLixo.Alocacoes(controle);
            int anteriores = aceitos;
            int alocacoes = ContadorLixo.Alocacoes(exercitar);
            Assert.That(alocacoes, Is.Zero);
            Assert.That(ContadorLixo.Alocacoes(controle), Is.GreaterThan(0));
            Assert.That(aceitos - anteriores, Is.EqualTo(200));
            Assert.That(barrados, Is.EqualTo(600));
            Assert.That(recuos, Is.EqualTo(300));
            Assert.That(mortes, Is.EqualTo(300));
            Assert.That(retornos, Is.EqualTo(300));
        }

        private ParametrosTubarao ParametrosDoProjeto(bool segunda)
        {
            var asset = Resources.Load<EspecieTubarao>("Especies/" + (segunda ? "martelo" : "comum"));
            // Funciona antes de montar os assets; depois da montagem mede os ajustes reais do Arthur.
            return asset != null ? asset.Parametros : (segunda ? martelo : comum).Parametros;
        }

        private static ArmaDefinicao ArmaReal(string id)
        {
            var arma = Resources.Load<ArmaDefinicao>("Combate/Armas/" + id);
            Assert.That(arma, Is.Not.Null, "Falta a definição REAL da arma; não substituir por números de teste.");
            Assert.That(arma.dano, Is.GreaterThan(0f));
            Assert.That(arma.cadencia, Is.GreaterThan(0f));
            return arma;
        }

        /// <summary>
        /// Do primeiro impacto à morte, alvo sempre alcançável, sem erro de mira nem tempo de voo.
        /// Tenta na cadência da arma: um golpe barrado consome a tentativa, como Arma.Update.
        /// Não simula fuga de 45 s/cura: a prova no Play deve medir esses efeitos separadamente.
        /// </summary>
        private static double Simular(in ParametrosTubarao parametros, ArmaDefinicao arma, bool incluirCarga)
        {
            var regra = new LogicaTubarao(parametros, new DadosTubarao { especie = parametros.id }, 0d);
            double intervalo = arma.cadencia;
            if (incluirCarga && arma.tipo == TipoArma.Distancia) intervalo += arma.cargaMinima;
            // Teto da simulação evita travar o executor se um asset inválido impedir a morte.
            for (int tentativa = 0; tentativa < 100000; tentativa++)
            {
                double tempo = tentativa * intervalo;
                if (regra.ReceberGolpe(arma.dano, tempo) == ResultadoGolpeTubarao.Morreu) return tempo;
            }
            Assert.Fail("Simulação excedeu 100000 tentativas: conferir dano, cadência e invulnerabilidade dos assets.");
            return double.PositiveInfinity;
        }

        [TestCase("lanca")]
        [TestCase("espada_sucata")]
        [TestCase("arco")]
        [TestCase("besta")]
        public void ContaDeCadaArmaRealIncluiTentativasBarradasECarga(string id)
        {
            var arma = ArmaReal(id);
            var parametros = ParametrosDoProjeto(false);
            int acertos = (int)Math.Ceiling(parametros.vida / (double)arma.dano);
            double passo = Math.Ceiling(parametros.invulnerabilidade / (double)arma.cadencia) * arma.cadencia;
            passo = Math.Max(arma.cadencia, passo);
            double esperado = (acertos - 1) * passo;
            double cadenciaPura = Simular(parametros, arma, false);
            double comCarga = Simular(parametros, arma, true);
            Assert.That(cadenciaPura, Is.EqualTo(esperado).Within(0.001d));
            Assert.That(comCarga, Is.GreaterThanOrEqualTo(cadenciaPura - 0.001d));
            TestContext.WriteLine($"{id}: vida={parametros.vida}, dano={arma.dano}, cadência={arma.cadencia}, " +
                $"invulnerabilidade={parametros.invulnerabilidade}, acertos={acertos}, intervalo aceito={passo:F3}s; " +
                $"TTK por cadência={cadenciaPura:F3}s; com carga mínima entre tiros={comCarga:F3}s.");
        }

        // Estes testes NÃO são ignorados nem marcados Explicit: a contradição da V2-03 precisa aparecer.
        [TestCase("lanca", 6d, 9d)]
        [TestCase("espada_sucata", 4d, 6d)]
        public void MetaV203_ComumPrecisaEstarNaFaixaPedida(string id, double minimo, double maximo)
        {
            var arma = ArmaReal(id);
            var p = ParametrosDoProjeto(false);
            double tempo = Simular(p, arma, false);
            Assert.That(tempo, Is.InRange(minimo, maximo),
                $"CONFLITO V2-03: {id}, vida={p.vida}, dano={arma.dano}, cadência={arma.cadencia}s, " +
                $"invulnerabilidade={p.invulnerabilidade}s -> {tempo:F3}s desde o primeiro impacto; " +
                $"meta {minimo}–{maximo}s. Decidir vida/cadência/dano/metas; não alterar armas nem esconder a diferença.");
        }

        [TestCase("lanca")]
        [TestCase("espada_sucata")]
        [TestCase("arco")]
        [TestCase("besta")]
        public void MetaV203_MarteloPrecisaLevarODobro(string id)
        {
            var arma = ArmaReal(id);
            double primeiro = Simular(ParametrosDoProjeto(false), arma, true);
            double segundo = Simular(ParametrosDoProjeto(true), arma, true);
            Assert.That(segundo, Is.EqualTo(primeiro * 2d).Within(0.001d),
                $"CONFLITO V2-03: {id}, comum={primeiro:F3}s, martelo={segundo:F3}s, dobro={primeiro * 2d:F3}s. " +
                "Vida de 420–480 não garante o dobro de 260–300 com as armas reais. Arthur precisa decidir a meta.");
        }
    }
}
