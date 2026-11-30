using System.Reflection;
using Jogo.Jogador;
using Jogo.Mundo;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>
    /// Um quadro longo (travada, volta do segundo plano, foto da prova) não pode derrubar o jogador através do
    /// convés. O passo vertical descia primeiro e procurava o piso depois, já embaixo dele: a partir de ~0,158 s
    /// o convés ficava mais de um degrau acima dos pés, "sumia", e o jogador caía no mar (era a causa da
    /// provar-navio falhar às vezes com "abordou pela prancha: NÃO").
    /// </summary>
    public class ConvesQuadroLongoTestes
    {
        private const float AlturaConves = 1.6f;

        private GameObject barco, objetoJogador;
        private PlataformaNavio conves;
        private JogadorControle jogador;
        private MethodInfo andar;

        [SetUp]
        public void Montar()
        {
            barco = new GameObject("Barco da prova");
            var caixa = new GameObject("Piso").AddComponent<BoxCollider>();
            caixa.transform.SetParent(barco.transform, false);
            caixa.center = new Vector3(0f, AlturaConves - 0.1f, 0f);
            caixa.size = new Vector3(4f, 0.2f, 8f);
            caixa.enabled = false; // como no jogo: só a forma conta
            conves = barco.AddComponent<PlataformaNavio>();
            conves.Configurar(new[] { caixa }, null, null);

            objetoJogador = new GameObject("Jogador da prova");
            if (!objetoJogador.TryGetComponent(out CharacterController controlador))
                controlador = objetoJogador.AddComponent<CharacterController>();
            jogador = objetoJogador.AddComponent<JogadorControle>();
            Campo("controlador").SetValue(jogador, controlador);
            andar = typeof(JogadorControle).GetMethod("AndarNaPlataforma", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(andar, "AndarNaPlataforma mudou de nome: atualizar esta prova");
            Entrada.Pular = false;
        }

        [TearDown]
        public void Desmontar()
        {
            Entrada.Pular = false;
            Object.DestroyImmediate(objetoJogador);
            Object.DestroyImmediate(barco);
        }

        private static FieldInfo Campo(string nome)
        {
            FieldInfo campo = typeof(JogadorControle).GetField(nome, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(campo, nome);
            return campo;
        }

        private void Quadro(float dt) => andar.Invoke(jogador, new object[] { Vector3.zero, dt });

        [TestCase(1f / 60f)]
        [TestCase(0.108f)] // a travada medida no S24 FE
        [TestCase(0.16f)]
        [TestCase(0.25f)]
        [TestCase(0.3333f)] // o maior quadro que o Unity entrega (Maximum Allowed Timestep)
        public void QuadroLongo_NaoAtravessaOConves(float dt)
        {
            jogador.EntrarNaPlataforma(conves, new Vector3(1.5f, AlturaConves + 0.05f, 0f));
            Assert.IsTrue(jogador.NaPlataforma, "tinha que entrar no convés");
            for (int i = 0; i < 5; i++) Quadro(dt);
            Assert.IsTrue(jogador.NaPlataforma, $"caiu através do convés com quadro de {dt * 1000f:0} ms");
            Assert.AreEqual(AlturaConves, jogador.PosicaoLocalNaPlataforma.y, 0.01f);
        }

        [TestCase(1f / 60f)]
        [TestCase(0.25f)]
        public void Pulo_VoltaParaOConvesMesmoComQuadroLongo(float dt)
        {
            jogador.EntrarNaPlataforma(conves, new Vector3(0f, AlturaConves + 0.05f, 0f));
            Entrada.Pular = true;
            Quadro(1f / 60f);
            Entrada.Pular = false;
            Assert.Greater(jogador.PosicaoLocalNaPlataforma.y, AlturaConves, "tinha que sair do piso ao pular");
            for (float t = 0f; t < 3f; t += dt) Quadro(dt);
            Assert.IsTrue(jogador.NaPlataforma);
            Assert.AreEqual(AlturaConves, jogador.PosicaoLocalNaPlataforma.y, 0.01f);
        }

        [TestCase(1f / 60f)]
        [TestCase(0.25f)]
        public void ForaDoConves_ContinuaCaindoNaAgua(float dt)
        {
            jogador.EntrarNaPlataforma(conves, new Vector3(1.5f, AlturaConves + 0.05f, 0f));
            // Pulou por cima da amurada: está fora da caixa do piso, e o chão não pode "segurar" no ar.
            FieldInfo posicao = Campo("posicaoLocal");
            posicao.SetValue(jogador, new Vector3(3f, AlturaConves + 0.5f, 0f));
            for (float t = 0f; t < 2f && jogador.NaPlataforma; t += dt) Quadro(dt);
            Assert.IsFalse(jogador.NaPlataforma, "fora do convés tem que cair para a água");
        }
    }
}
