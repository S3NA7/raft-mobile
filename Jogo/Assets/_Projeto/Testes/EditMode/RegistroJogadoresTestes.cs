using System;
using Jogo.Core;
using Jogo.Jogador;
using Jogo.Qualidade;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    public class RegistroJogadoresTestes
    {
        private sealed class Alvo : IJogadorAlvo
        {
            public int IdJogador { get; set; }
            public Vector3 Posicao { get; set; }
            public float Vida { get; set; } = 100f;
            public string IdPlataforma { get; set; } = "jangada";
            public EstadoJogadorAlvo Estado { get; set; }
            public bool Local { get; set; }
            public bool Ativo { get; set; } = true;
        }

        [SetUp]
        [TearDown]
        public void Limpar()
        {
            while (RegistroJogadores.Contar > 0)
                RegistroJogadores.Remover(RegistroJogadores.Todos[RegistroJogadores.Contar - 1]);
        }

        private Alvo Registrar(int id, float distancia)
        {
            var alvo = new Alvo { IdJogador = id, Posicao = Vector3.right * distancia, Local = id == 0 };
            RegistroJogadores.Registrar(alvo);
            return alvo;
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void EscolheMaisPertoEntreUmEQuatro(int quantidade)
        {
            Alvo esperado = null;
            for (int i = 0; i < quantidade; i++) esperado = Registrar(i, quantidade - i);
            Assert.IsTrue(RegistroJogadores.MaisPerto(Vector3.zero, out IJogadorAlvo alvo));
            Assert.AreSame(esperado, alvo);
            Assert.AreEqual(quantidade, RegistroJogadores.Contar);
        }

        [Test]
        public void IgnoraCaidoEInativo()
        {
            Registrar(0, 1f).Estado = EstadoJogadorAlvo.Caido;
            Registrar(1, 2f).Ativo = false;
            Alvo vivo = Registrar(2, 3f);
            Assert.IsTrue(RegistroJogadores.MaisPerto(Vector3.zero, out IJogadorAlvo alvo));
            Assert.AreSame(vivo, alvo);
            vivo.Ativo = false;
            Assert.IsFalse(RegistroJogadores.MaisPerto(Vector3.zero, out alvo));
            Assert.IsNull(alvo);
        }

        [Test]
        public void ContaSomenteVivosAtivosNaPlataformaPedida()
        {
            Registrar(0, 1f);
            Registrar(1, 2f).IdPlataforma = "navio";
            Registrar(2, 3f).Estado = EstadoJogadorAlvo.Caido;
            Registrar(3, 4f).Ativo = false;
            Assert.AreEqual(1, RegistroJogadores.VivosNaPlataforma("jangada"));
            Assert.AreEqual(1, RegistroJogadores.VivosNaPlataforma("navio"));
            Assert.AreEqual(0, RegistroJogadores.VivosNaPlataforma("mundo"));
        }

        [Test]
        public void RepetirRegistroOuIdNaoDuplicaNemSubstitui()
        {
            Alvo original = Registrar(0, 1f);
            RegistroJogadores.Registrar(original);
            Alvo repetido = Registrar(0, 2f);
            RegistroJogadores.Remover(repetido);
            RegistroJogadores.Registrar(null);
            Assert.AreEqual(1, RegistroJogadores.Contar);
            Assert.AreSame(original, RegistroJogadores.PorId(0));
            Assert.AreSame(original, RegistroJogadores.Local);
        }

        [Test]
        public void RemoverNoMeioPreservaOsOutrosEAPesquisa()
        {
            Alvo primeiro = Registrar(0, 4f);
            Alvo meio = Registrar(1, 1f);
            Alvo ultimo = Registrar(2, 2f);
            RegistroJogadores.Remover(meio);
            RegistroJogadores.Remover(meio);
            Assert.AreEqual(2, RegistroJogadores.Contar);
            Assert.AreSame(primeiro, RegistroJogadores.Todos[0]);
            Assert.AreSame(ultimo, RegistroJogadores.Todos[1]);
            Assert.IsNull(RegistroJogadores.PorId(1));
            Assert.IsTrue(RegistroJogadores.MaisPerto(Vector3.zero, out IJogadorAlvo alvo));
            Assert.AreSame(ultimo, alvo);
            RegistroJogadores.Remover(primeiro);
            Assert.IsNull(RegistroJogadores.Local);
        }

        [Test]
        public void SemNinguemNaoDevolveAlvo()
        {
            Assert.IsFalse(RegistroJogadores.MaisPerto(Vector3.zero, out IJogadorAlvo alvo));
            Assert.IsNull(alvo);
            Assert.IsNull(RegistroJogadores.Local);
            Assert.IsNull(RegistroJogadores.PorId(0));
            Assert.AreEqual(0, RegistroJogadores.VivosNaPlataforma("jangada"));
        }

        [Test]
        public void AlcanceIncluiOLimiteEEmpateMantemOrdem()
        {
            Alvo primeiro = Registrar(0, 2f);
            Registrar(1, -2f);
            Assert.IsFalse(RegistroJogadores.MaisPerto(Vector3.zero, out _, 1.99f));
            Assert.IsTrue(RegistroJogadores.MaisPerto(Vector3.zero, out IJogadorAlvo alvo, 2f));
            Assert.AreSame(primeiro, alvo);
            Assert.IsFalse(RegistroJogadores.MaisPerto(Vector3.zero, out _, -1f));
            Assert.IsFalse(RegistroJogadores.MaisPerto(Vector3.zero, out _, float.NaN));
        }

        [Test]
        public void EscalaLimitaQuantidadeEMantemUmJogadorExatamenteIgual()
        {
            var escala = new EscalaCoop { doisJogadores = 1.5f, tresJogadores = 2f, quatroJogadores = 2.5f };
            Assert.AreEqual(1f, escala.Multiplicador(1));
            Assert.AreEqual(1f, escala.Multiplicador(0));
            Assert.AreEqual(1f, escala.Multiplicador(int.MinValue));
            Assert.AreEqual(1.5f, escala.Multiplicador(2));
            Assert.AreEqual(2f, escala.Multiplicador(3));
            Assert.AreEqual(2.5f, escala.Multiplicador(4));
            Assert.AreEqual(2.5f, escala.Multiplicador(int.MaxValue));
            EscalaCoop copia = JsonUtility.FromJson<EscalaCoop>(JsonUtility.ToJson(escala));
            Assert.AreEqual(2.5f, copia.Multiplicador(4));
        }

        [Test]
        public void QuatroEscalasDaConfiguracaoSaoNeutrasComUmJogador()
        {
            var config = ScriptableObject.CreateInstance<ConfiguracaoCoop>();
            try
            {
                Assert.AreEqual(1f, config.vidaTubaroes.Multiplicador(1));
                Assert.AreEqual(1f, config.numeroEsqueletos.Multiplicador(1));
                Assert.AreEqual(1f, config.vidaChefe.Multiplicador(1));
                Assert.AreEqual(1f, config.saque.Multiplicador(1));
            }
            finally { UnityEngine.Object.DestroyImmediate(config); }
        }

        /// <summary>
        /// Desligar o controle (carregamento, provas) não apaga o jogador: com ele fora do registro, o canhão não deixava
        /// ninguém operar e a prova de combate falhou (30/11/2026). Ele só deixa de ser alvo.
        /// </summary>
        [Test]
        public void DesligarOControle_NaoTiraOJogadorDoRegistro()
        {
            var objeto = new GameObject("Jogador (teste)");
            try
            {
                var controle = objeto.AddComponent<JogadorControle>();
                Chamar(controle, "OnEnable"); // no modo de teste, o Unity não chama estes métodos sozinho
                controle.enabled = false;
                Assert.IsNull(typeof(JogadorControle).GetMethod("OnDisable", Metodos), "desligar não pode mexer no registro");
                Assert.AreSame(controle, RegistroJogadores.Local);
                Assert.IsFalse(RegistroJogadores.Local.Ativo);
                Assert.IsFalse(RegistroJogadores.MaisPerto(Vector3.zero, out _), "desligado, não é alvo dos inimigos");
                Chamar(controle, "OnDestroy");
                Assert.AreEqual(0, RegistroJogadores.Contar);
            }
            finally { UnityEngine.Object.DestroyImmediate(objeto); }
        }

        private const System.Reflection.BindingFlags Metodos =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

        private static void Chamar(JogadorControle controle, string metodo) =>
            typeof(JogadorControle).GetMethod(metodo, Metodos).Invoke(controle, null);

        [Test]
        public void MaisPertoNaoAlocaComQuatroJogadores()
        {
            for (int i = 0; i < 4; i++) Registrar(i, i + 1);
            for (int i = 0; i < 100; i++) RegistroJogadores.MaisPerto(Vector3.zero, out _);
            Assert.AreEqual(0, ContadorLixo.Alocacoes(() =>
            {
                for (int i = 0; i < 10000; i++) RegistroJogadores.MaisPerto(Vector3.zero, out _);
            }));
        }
    }
}
