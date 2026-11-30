using System;
using System.Collections.Generic;
using System.Reflection;
using Jogo.Core;
using Jogo.Ferramentas;
using Jogo.Interacao;
using Jogo.Itens;
using Jogo.Jogador;
using Jogo.Qualidade;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Jogo.Testes
{
    public sealed class ReviverCoopTestes
    {
        private sealed class Alvo : IJogadorAlvo, IAlvoRevivivel, IUsuarioItem
        {
            public int IdJogador { get; set; }
            public Vector3 Posicao { get; set; }
            public float Vida { get; set; } = 100f;
            public string IdPlataforma => "jangada";
            public EstadoJogadorAlvo Estado { get; set; }
            public bool Local { get; set; }
            public bool Ativo { get; set; } = true;
            public bool Permite = true;
            public bool IgnorarReviver;
            public int Aplicacoes;
            public Action DuranteReviver;
            public bool Caido => Estado == EstadoJogadorAlvo.Caido;
            public bool PodeReviver => Caido && Permite;
            public void Cair() { Vida = 0f; Estado = EstadoJogadorAlvo.Caido; }
            public void Reviver(float fracaoVida)
            {
                Aplicacoes++;
                DuranteReviver?.Invoke();
                if (IgnorarReviver) return;
                Vida = 100f * fracaoVida;
                Estado = EstadoJogadorAlvo.Vivo;
            }
            public bool PodeEquipar(string id) => false;
            public bool ConheceReceita(string id) => false;
            public bool PodeAmpliarMochila(int espacos) => false;
            public void Nutrir(float fome, float sede) => throw new NotSupportedException();
            public void Curar(float valor) => throw new NotSupportedException();
            public void AprenderReceita(string id) => throw new NotSupportedException();
            public void Equipar(string id) => throw new NotSupportedException();
            public void AmpliarMochila(int espacos) => throw new NotSupportedException();
        }

        private sealed class Capacidades : ICapacidadesInteracao
        {
            public Inventario Inventario { get; } = new Inventario(id => new RegraItem(3));
            public float HoraDoDia => 0f;
            public bool Ancorada => false;
            public bool PodeColetar(string id, int quantidade) => false;
            public void Coletar(ItemDefinicao item, int quantidade) => throw new NotSupportedException();
            public void AbrirBau(DadosEstacao estacao) => throw new NotSupportedException();
            public void RegistrarColetaIlha(string id) => throw new NotSupportedException();
            public void Dar(string id, int quantidade) => throw new NotSupportedException();
            public void Avisar(string texto) => throw new NotSupportedException();
            public void DefinirCama(Vector2Int celula, int andar = 0) => throw new NotSupportedException();
            public void Dormir() => throw new NotSupportedException();
            public void Ancorar(bool ancorada) => throw new NotSupportedException();
        }

        private readonly List<GameObject> objetos = new List<GameObject>();
        private ConfiguracaoCoop config;
        private EfeitoReviver efeito;
        private Alvo autor, alvo;
        private Capacidades capacidades;
        private ContextoInteracao contexto;

        [SetUp]
        public void Preparar()
        {
            LimparJogadores();
            config = ScriptableObject.CreateInstance<ConfiguracaoCoop>();
            efeito = ScriptableObject.CreateInstance<EfeitoReviver>();
            autor = Registrar(0);
            alvo = Registrar(1);
            alvo.Posicao = Vector3.right;
            alvo.Cair();
            capacidades = new Capacidades();
            contexto = new ContextoInteracao(capacidades, null, 1f);
        }

        [TearDown]
        public void Limpar()
        {
            for (int i = 0; i < objetos.Count; i++)
            {
                if (objetos[i] == null) continue;
                if (objetos[i].TryGetComponent(out InteracaoReviver interacao))
                {
                    Chamar(interacao, "OnDisable");
                    Chamar(interacao, "OnDestroy");
                }
                Object.DestroyImmediate(objetos[i]);
            }
            objetos.Clear();
            Object.DestroyImmediate(efeito);
            Object.DestroyImmediate(config);
            LimparJogadores();
        }

        private static void LimparJogadores()
        {
            while (RegistroJogadores.Contar > 0)
                RegistroJogadores.Remover(RegistroJogadores.Todos[RegistroJogadores.Contar - 1]);
        }

        private static Alvo Registrar(int id)
        {
            var novo = new Alvo { IdJogador = id, Local = id == 0 };
            RegistroJogadores.Registrar(novo);
            return novo;
        }

        private InteracaoReviver CriarInteracao()
        {
            var objeto = new GameObject("Alvo remoto falso");
            objetos.Add(objeto);
            var interacao = objeto.AddComponent<InteracaoReviver>();
            interacao.Configurar(alvo, alvo, config, efeito);
            Chamar(interacao, "Awake");
            Chamar(interacao, "OnEnable");
            return interacao;
        }

        private static void Chamar(InteracaoReviver componente, string metodo)
        {
            MethodInfo encontrado = typeof(InteracaoReviver).GetMethod(metodo,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(encontrado, metodo);
            encontrado.Invoke(componente, null);
        }

        private bool Pode() => LogicaReviver.PodeReviver(autor, alvo, alvo, config.distanciaReviver);
        private bool Reviver(Alvo quem) => LogicaReviver.TentarReviver(quem, alvo, alvo,
            config.distanciaReviver, efeito.fracaoVida);

        [TestCase(false)]
        [TestCase(true)]
        public void UmJogadorDelegaAoCaminhoAtualDoKit(bool comKit)
        {
            RegistroJogadores.Remover(alvo);
            autor.Cair();
            Assert.IsFalse(LogicaReviver.DeveFicarCaido(autor, RegistroJogadores.Todos));
            Assert.IsFalse(LogicaReviver.PodeReviver(autor, autor, autor, config.distanciaReviver));
            // Exercita o efeito/consumo existentes; a ligação com Partida.Vida é feita pelo integrador.
            ItemDefinicao kit = BancoItens.Item(Partida.IdKitReviver);
            Assert.IsNotNull(kit);
            if (comKit) capacidades.Inventario.Adicionar(kit.id);
            Assert.AreEqual(comKit, UsoItem.Usar(kit, capacidades.Inventario, autor));
            Assert.AreEqual(comKit ? 1 : 0, autor.Aplicacoes);
            Assert.AreEqual(0, capacidades.Inventario.Quantidade(kit.id));
            Assert.AreEqual(!comKit, autor.Caido);
            if (comKit)
            {
                EfeitoReviver doKit = null;
                for (int i = 0; i < kit.efeitos.Length; i++)
                    if (kit.efeitos[i] is EfeitoReviver reviver) doKit = reviver;
                Assert.IsNotNull(doKit);
                Assert.AreEqual(100f * doKit.fracaoVida, autor.Vida);
                Assert.IsFalse(UsoItem.Usar(kit, capacidades.Inventario, autor));
                Assert.AreEqual(1, autor.Aplicacoes);
            }
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void FicaCaidoEnquantoHouverAmigoVivoAtivo(int quantidade)
        {
            for (int i = 2; i < quantidade; i++) Registrar(i).Cair();
            Assert.IsTrue(LogicaReviver.DeveFicarCaido(alvo, RegistroJogadores.Todos));
            Assert.IsTrue(Pode());
            autor.Ativo = false;
            Assert.IsFalse(LogicaReviver.DeveFicarCaido(alvo, RegistroJogadores.Todos));
            Assert.IsFalse(Pode());
            autor.Ativo = true;
            autor.Cair();
            for (int i = 0; i < RegistroJogadores.Contar; i++)
                Assert.IsFalse(LogicaReviver.DeveFicarCaido(RegistroJogadores.Todos[i], RegistroJogadores.Todos));
            Assert.IsFalse(Reviver(autor));
            Assert.AreEqual(0, alvo.Aplicacoes);
        }

        [Test]
        public void AoZerarAindaComEstadoVivoJaPodeFicarCaido()
        {
            alvo.Estado = EstadoJogadorAlvo.Vivo;
            Assert.IsTrue(LogicaReviver.DeveFicarCaido(alvo, RegistroJogadores.Todos));
            alvo.Vida = 1f;
            Assert.IsFalse(LogicaReviver.DeveFicarCaido(alvo, RegistroJogadores.Todos));
            Assert.IsFalse(LogicaReviver.DeveFicarCaido(null, RegistroJogadores.Todos));
            Assert.IsFalse(LogicaReviver.DeveFicarCaido(alvo, null));
        }

        [Test]
        public void SaidaDoUltimoAmigoDevolveOCaminhoAtualSemPrenderOCaido()
        {
            Assert.IsTrue(LogicaReviver.DeveFicarCaido(alvo, RegistroJogadores.Todos));
            RegistroJogadores.Remover(autor);
            Assert.AreEqual(1, RegistroJogadores.Contar);
            Assert.IsFalse(LogicaReviver.DeveFicarCaido(alvo, RegistroJogadores.Todos));
            Assert.AreEqual(0, alvo.Aplicacoes);
            Assert.AreEqual(0f, alvo.Vida, "A regra só decide; quem executa o desmaio é a Partida.");
        }

        [TestCase("vivo")]
        [TestCase("inativo")]
        [TestCase("longe")]
        [TestCase("nao-permite")]
        [TestCase("mesmo-id")]
        [TestCase("autor-caido")]
        [TestCase("autor-inativo")]
        [TestCase("autor-sem-vida")]
        public void BarraAlvosOuAutoresInvalidos(string caso)
        {
            Assert.IsTrue(Pode());
            switch (caso)
            {
                case "vivo": alvo.Estado = EstadoJogadorAlvo.Vivo; alvo.Vida = 100f; break;
                case "inativo": alvo.Ativo = false; break;
                case "longe": alvo.Posicao = Vector3.right * (config.distanciaReviver + 1f); break;
                case "nao-permite": alvo.Permite = false; break;
                case "mesmo-id": alvo.IdJogador = autor.IdJogador; break;
                case "autor-caido": autor.Cair(); break;
                case "autor-inativo": autor.Ativo = false; break;
                case "autor-sem-vida": autor.Vida = 0f; break;
            }
            Assert.IsFalse(Pode());
            Assert.IsFalse(Reviver(autor));
            Assert.AreEqual(0, alvo.Aplicacoes);
        }

        [Test]
        public void NulosEMesmoJogadorNaoRevivem()
        {
            Assert.IsTrue(Pode());
            Assert.IsFalse(LogicaReviver.PodeReviver(null, alvo, alvo, config.distanciaReviver));
            Assert.IsFalse(LogicaReviver.PodeReviver(autor, null, alvo, config.distanciaReviver));
            Assert.IsFalse(LogicaReviver.PodeReviver(autor, alvo, null, config.distanciaReviver));
            Assert.IsFalse(LogicaReviver.PodeReviver(autor, autor, autor, config.distanciaReviver));
            Assert.IsFalse(LogicaReviver.TentarReviver(null, alvo, alvo, config.distanciaReviver, efeito.fracaoVida));
            Assert.AreEqual(0, alvo.Aplicacoes);
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void ValoresNaoFinitosSaoRecusados(float invalido)
        {
            Assert.IsTrue(Pode());
            Assert.IsFalse(LogicaReviver.PodeReviver(autor, alvo, alvo, invalido));
            Assert.IsFalse(LogicaReviver.TentarReviver(autor, alvo, alvo, config.distanciaReviver, invalido));
            for (int eixo = 0; eixo < 3; eixo++)
            {
                Vector3 posicao = Vector3.zero;
                posicao[eixo] = invalido;
                alvo.Posicao = posicao;
                Assert.IsFalse(Pode());
                alvo.Posicao = Vector3.right;
                autor.Posicao = posicao;
                Assert.IsFalse(Pode());
                autor.Posicao = Vector3.zero;
            }
            alvo.Vida = invalido;
            Assert.IsFalse(Pode());
            Assert.IsFalse(LogicaReviver.DeveFicarCaido(alvo, RegistroJogadores.Todos));
            alvo.Vida = 0f;
            autor.Vida = invalido;
            Assert.IsFalse(Pode());
            Assert.IsFalse(LogicaReviver.DeveFicarCaido(alvo, RegistroJogadores.Todos));
            Assert.AreEqual(0, alvo.Aplicacoes);
        }

        [Test]
        public void DistanciaIncluiLimiteMasNaoAceitaNegativoNemFracaoInvalida()
        {
            alvo.Posicao = Vector3.up * config.distanciaReviver;
            Assert.IsTrue(Pode());
            alvo.Posicao += Vector3.up;
            Assert.IsFalse(Pode());
            Assert.IsFalse(LogicaReviver.PodeReviver(autor, alvo, alvo, -1f));
            alvo.Posicao = autor.Posicao;
            Assert.IsTrue(LogicaReviver.PodeReviver(autor, alvo, alvo, 0f));
            Assert.IsFalse(LogicaReviver.TentarReviver(autor, alvo, alvo, config.distanciaReviver, 0f));
            Assert.IsFalse(LogicaReviver.TentarReviver(autor, alvo, alvo, config.distanciaReviver, 2f));
            Assert.AreEqual(0, alvo.Aplicacoes);
        }

        [TestCase(2, 0)]
        [TestCase(2, 2)]
        [TestCase(3, 0)]
        [TestCase(3, 2)]
        [TestCase(4, 0)]
        [TestCase(4, 2)]
        public void InteracaoUsaFracaoDoEfeitoSemGastarKit(int jogadores, int kits)
        {
            for (int i = 2; i < jogadores; i++) Registrar(i);
            capacidades.Inventario.Adicionar(Partida.IdKitReviver, kits);
            efeito.fracaoVida = 0.37f;
            InteracaoReviver interacao = CriarInteracao();
            Assert.AreEqual(config.prioridadeReviver, interacao.Prioridade);
            Assert.AreEqual(Textos.T("interacao.reviver"), interacao.Rotulo(contexto));
            Assert.IsTrue(interacao.PodeInteragir(contexto));
            Assert.AreEqual(ResultadoInteracao.Concluida, interacao.Interagir(contexto));
            Assert.AreEqual(37f, alvo.Vida, 0.0001f);
            Assert.AreEqual(1, alvo.Aplicacoes);
            Assert.AreEqual(kits, capacidades.Inventario.Quantidade(Partida.IdKitReviver));
            Assert.IsFalse(interacao.PodeInteragir(contexto));
            Assert.AreEqual(ResultadoInteracao.Indisponivel, interacao.Interagir(contexto));
            Assert.AreEqual(1, alvo.Aplicacoes);
        }

        [Test]
        public void InteracaoRevalidaDepoisDeAparecerENaoAceitaAlvoLocal()
        {
            InteracaoReviver interacao = CriarInteracao();
            Assert.IsTrue(interacao.PodeInteragir(contexto));
            alvo.Posicao = Vector3.right * (config.distanciaReviver + 1f);
            Assert.AreEqual(ResultadoInteracao.Indisponivel, interacao.Interagir(contexto));
            alvo.Posicao = Vector3.right;
            Assert.IsFalse(interacao.PodeInteragir(new ContextoInteracao(capacidades, null, float.NaN)));
            efeito.fracaoVida = float.NaN;
            Assert.IsFalse(interacao.PodeInteragir(contexto));
            efeito.fracaoVida = 0.5f;
            RegistroJogadores.Remover(alvo);
            Assert.IsFalse(interacao.PodeInteragir(contexto));
            RegistroJogadores.Registrar(alvo);
            alvo.Local = true;
            Assert.IsFalse(interacao.PodeInteragir(contexto));
            Assert.AreEqual(ResultadoInteracao.Indisponivel, interacao.Interagir(contexto));
            Assert.AreEqual(0, alvo.Aplicacoes);
        }

        [Test]
        public void DoisAmigosNoMesmoAlvoSoAplicamUmaVezInclusiveDuranteEvento()
        {
            Alvo segundo = Registrar(2);
            bool segundaDuranteEvento = true;
            alvo.DuranteReviver = () => segundaDuranteEvento = Reviver(segundo);
            Assert.IsTrue(Reviver(autor));
            Assert.IsFalse(segundaDuranteEvento);
            Assert.IsFalse(Reviver(segundo));
            Assert.AreEqual(1, alvo.Aplicacoes);
            Assert.AreEqual(100f * efeito.fracaoVida, alvo.Vida);
            // Uma queda futura precisa poder ser atendida normalmente.
            alvo.DuranteReviver = null;
            alvo.Cair();
            Assert.IsTrue(Reviver(segundo));
            Assert.AreEqual(2, alvo.Aplicacoes);
        }

        [Test]
        public void DuasInteracoesDoMesmoAlvoNaoDuplicamEfeitoNemConsumo()
        {
            capacidades.Inventario.Adicionar(Partida.IdKitReviver, 2);
            InteracaoReviver primeira = CriarInteracao();
            InteracaoReviver segunda = CriarInteracao();
            ResultadoInteracao duranteEvento = ResultadoInteracao.Concluida;
            alvo.DuranteReviver = () => duranteEvento = segunda.Interagir(contexto);
            Assert.AreEqual(ResultadoInteracao.Concluida, primeira.Interagir(contexto));
            Assert.AreEqual(ResultadoInteracao.Indisponivel, duranteEvento);
            Assert.AreEqual(ResultadoInteracao.Indisponivel, segunda.Interagir(contexto));
            Assert.AreEqual(1, alvo.Aplicacoes);
            Assert.AreEqual(2, capacidades.Inventario.Quantidade(Partida.IdKitReviver));
        }

        [Test]
        public void NaoRelataSucessoSemRestauracaoELiberaBloqueioDepoisDeExcecao()
        {
            alvo.IgnorarReviver = true;
            Assert.IsFalse(Reviver(autor));
            Assert.AreEqual(0f, alvo.Vida);
            Assert.AreEqual(1, alvo.Aplicacoes);
            alvo.IgnorarReviver = false;
            alvo.DuranteReviver = () => throw new InvalidOperationException("Falha proposital do alvo falso");
            Assert.Throws<InvalidOperationException>(() => Reviver(autor));
            alvo.DuranteReviver = null;
            Assert.IsTrue(Reviver(autor));
            Assert.IsFalse(Reviver(autor));
            Assert.AreEqual(3, alvo.Aplicacoes);
        }

        [Test]
        public void RegistroPorConeNaoDuplicaESaiAoDesligarDestruirOuTrocarAlvo()
        {
            InteracaoReviver interacao = CriarInteracao();
            Assert.AreEqual(1, Ocorrencias(interacao));
            interacao.Configurar(alvo, alvo);
            Chamar(interacao, "OnEnable");
            Assert.AreEqual(1, Ocorrencias(interacao));
            interacao.enabled = false;
            Chamar(interacao, "OnDisable");
            Assert.AreEqual(0, Ocorrencias(interacao));
            Assert.IsFalse(interacao.PodeInteragir(contexto));
            interacao.enabled = true;
            Chamar(interacao, "OnEnable");
            Assert.AreEqual(1, Ocorrencias(interacao));
            interacao.Configurar(autor, autor);
            Assert.AreEqual(0, Ocorrencias(interacao));
            interacao.Configurar(null, null);
            Assert.IsFalse(interacao.PodeInteragir(contexto));
            Assert.AreEqual(0, Ocorrencias(interacao));
            interacao.Configurar(alvo, alvo);
            Assert.AreEqual(1, Ocorrencias(interacao));
            Chamar(interacao, "OnDestroy");
            Assert.AreEqual(0, Ocorrencias(interacao));
        }

        private static int Ocorrencias(InteracaoReviver interacao)
        {
            int quantidade = 0;
            for (int i = 0; i < RegistroInteracao.Cone.Count; i++)
                if (ReferenceEquals(RegistroInteracao.Cone[i].alvo, interacao)) quantidade++;
            return quantidade;
        }

        [Test]
        public void MontadorPreservaAjustesECompletaSomenteAusentes()
        {
            config.distanciaReviver = 7f;
            config.prioridadeReviver = 42;
            config.vidaTubaroes.doisJogadores = 1.5f;
            config.vidaTubaroes.tresJogadores = 2f;
            config.vidaTubaroes.quatroJogadores = 3f;
            config.saque.doisJogadores = 0f;
            EscalaCoop original = config.vidaTubaroes;
            config.vidaChefe = null;
            Assert.IsTrue(MontarCoop.CompletarAusentes(config));
            Assert.IsFalse(MontarCoop.CompletarAusentes(config));
            Assert.AreSame(original, config.vidaTubaroes);
            Assert.AreEqual(7f, config.distanciaReviver);
            Assert.AreEqual(42, config.prioridadeReviver);
            Assert.AreEqual(1.5f, config.vidaTubaroes.Multiplicador(2));
            Assert.AreEqual(2f, config.vidaTubaroes.Multiplicador(3));
            Assert.AreEqual(3f, config.vidaTubaroes.Multiplicador(4));
            Assert.AreEqual(0f, config.saque.Multiplicador(2));
            Assert.AreEqual(1f, config.vidaChefe.Multiplicador(4));
            Assert.Throws<ArgumentNullException>(() => MontarCoop.CompletarAusentes(null));
        }

        [Test]
        public void TodasEscalasSaoNeutrasPorPadraoESoloIgnoraAjustesCoop()
        {
            EscalaCoop[] escalas = { config.vidaTubaroes, config.numeroEsqueletos, config.vidaChefe, config.saque };
            for (int i = 0; i < escalas.Length; i++)
            {
                for (int jogadores = 1; jogadores <= 4; jogadores++)
                    Assert.AreEqual(1f, escalas[i].Multiplicador(jogadores));
                escalas[i].doisJogadores = 2f;
                escalas[i].tresJogadores = 3f;
                escalas[i].quatroJogadores = 4f;
                Assert.AreEqual(1f, escalas[i].Multiplicador(1));
                Assert.AreEqual(4f, escalas[i].Multiplicador(4));
            }
            ConfiguracaoCoop primeira = ConfiguracaoCoop.Atual;
            Assert.IsNotNull(primeira);
            Assert.AreSame(primeira, ConfiguracaoCoop.Atual);
        }

        [Test]
        public void ConsultasPorQuadroNaoAlocamEAindaConferemCasosBloqueados()
        {
            Registrar(2);
            Registrar(3);
            InteracaoReviver interacao = CriarInteracao();
            string esperado = interacao.Rotulo(contexto);
            int permitidos = 0, bloqueados = 0;
            string ultimoRotulo = null;
            Action consultar = () =>
            {
                for (int i = 0; i < 1000; i++)
                {
                    alvo.Ativo = true;
                    if (Pode()) permitidos++;
                    if (LogicaReviver.DeveFicarCaido(alvo, RegistroJogadores.Todos)) permitidos++;
                    if (interacao.PodeInteragir(contexto)) permitidos++;
                    ultimoRotulo = interacao.Rotulo(contexto);
                    alvo.Ativo = false;
                    if (!Pode()) bloqueados++;
                    if (!interacao.PodeInteragir(contexto)) bloqueados++;
                }
                alvo.Ativo = true;
            };
            consultar(); // aquece todos os caminhos antes de ligar o contador do Unity
            permitidos = bloqueados = 0;
            int alocacoes = ContadorLixo.Alocacoes(consultar);
            Assert.AreEqual(0, alocacoes);
            Assert.AreEqual(3000, permitidos);
            Assert.AreEqual(2000, bloqueados);
            Assert.AreSame(esperado, ultimoRotulo);
        }
    }
}
