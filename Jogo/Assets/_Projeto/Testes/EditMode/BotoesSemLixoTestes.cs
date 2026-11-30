using System.IO;
using Jogo.Qualidade;
using Jogo.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jogo.Testes
{
    /// <summary>FIX-04: os botões e as abas trocam de aparência sem criar lixo e sem mudar o visual.</summary>
    public class BotoesSemLixoTestes
    {
        private GameObject raiz;

        [SetUp]
        public void Criar()
        {
            raiz = new GameObject("Canvas (teste)", typeof(Canvas));
        }

        [TearDown]
        public void Apagar() => Object.DestroyImmediate(raiz);

        private T Botao<T>() where T : Button
        {
            var objeto = new GameObject("Botao", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            objeto.transform.SetParent(raiz.transform, false);
            T botao = objeto.AddComponent<T>();
            botao.targetGraphic = objeto.GetComponent<Image>();
            botao.colors = EstiloUI.CoresBotao();
            return botao;
        }

        private static void LigarEDesligar(Button botao)
        {
            for (int i = 0; i < 10; i++)
            {
                botao.interactable = false;
                botao.interactable = true;
            }
        }

        [Test]
        public void TrocarDeCor_NaoCriaLixo_EOBotaoDoUnityCria()
        {
            Button original = Botao<Button>();
            BotaoUI nosso = Botao<BotaoUI>();
            LigarEDesligar(original); // aquece os dois
            LigarEDesligar(nosso);
            int doOriginal = ContadorLixo.Alocacoes(() => LigarEDesligar(original));
            int doNosso = ContadorLixo.Alocacoes(() => LigarEDesligar(nosso));
            TestContext.WriteLine($"20 trocas de cor: Button do Unity {doOriginal} alocações, BotaoUI {doNosso}");
            Assert.Greater(doOriginal, 0, "o Button do Unity deveria criar lixo: sem isso, este teste não prova nada");
            Assert.AreEqual(0, doNosso);
        }

        [Test]
        public void CoresIguaisAsDoBotaoDoUnity()
        {
            Button original = Botao<Button>();
            BotaoUI nosso = Botao<BotaoUI>();
            foreach (bool ligado in new[] { false, true, false })
            {
                original.interactable = nosso.interactable = ligado;
                Assert.AreEqual(Cor(original), Cor(nosso), "interagível: " + ligado);
            }
            Assert.AreEqual(TemaUI.Indisponivel, Cor(nosso));
            nosso.gameObject.SetActive(false);
            original.gameObject.SetActive(false);
            Assert.AreEqual(Color.white, Cor(nosso), "escondido, volta ao branco, como o do Unity");
            Assert.AreEqual(Cor(original), Cor(nosso));
        }

        private static Color Cor(Selectable botao) => botao.targetGraphic.canvasRenderer.GetColor();

        [Test]
        public void TrocaDeCor_LevaOMesmoTempo()
        {
            BotaoUI botao = Botao<BotaoUI>();
            var mudarCor = typeof(BotaoUI).GetMethod("MudarCor",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            botao.targetGraphic.canvasRenderer.SetColor(Color.white);
            mudarCor.Invoke(botao, new object[] { Color.black, 0.08f });
            botao.Avancar(0.04f);
            Assert.AreEqual(0.5f, Cor(botao).r, 0.01f, "na metade do tempo");
            botao.Avancar(0.05f);
            Assert.AreEqual(Color.black, Cor(botao));
        }

        [Test]
        public void RotuloDaAba_TrocaDeVersaoSemLixo_EGuardaAEscolhaEscondido()
        {
            var objeto = new GameObject("Rotulo", typeof(RectTransform));
            objeto.transform.SetParent(raiz.transform, false);
            var texto = objeto.AddComponent<TextMeshProUGUI>();
            texto.text = "Fabricar";
            var rotulo = new RotuloAlternavelUI(texto);
            Assert.AreEqual("Fabricar", rotulo.Escuro.text);
            Assert.AreEqual(TemaUI.TextoClaro, rotulo.Claro.color);
            Assert.AreEqual(TemaUI.TextoEscuro, rotulo.Escuro.color);
            if (EstiloUI.Tema != null && EstiloUI.Tema.contornoBold != null)
                Assert.AreNotEqual(rotulo.Claro.fontSharedMaterial, rotulo.Escuro.fontSharedMaterial, "um com contorno, outro sem");

            void Alternar()
            {
                for (int i = 0; i < 10; i++)
                {
                    rotulo.Mostrar(true);
                    rotulo.Mostrar(false);
                }
            }
            Alternar();
            Assert.AreEqual(0, ContadorLixo.Alocacoes(Alternar));

            rotulo.Mostrar(true);
            raiz.SetActive(false);
            raiz.SetActive(true);
            Assert.AreEqual(0f, rotulo.Claro.canvasRenderer.GetAlpha());
            Assert.AreEqual(1f, rotulo.Escuro.canvasRenderer.GetAlpha());
        }

        /// <summary>
        /// Só o BotaoToque escreve o texto do botão principal. Com dois donos que discordavam (tocha, arco e besta), o
        /// texto era refeito duas vezes por quadro, e as fotos mostravam "GANCHO" com a tocha na mão.
        /// </summary>
        [Test]
        public void SoOBotaoEscreveOProprioTexto()
        {
            string pasta = Path.Combine(Application.dataPath, "_Projeto", "Scripts", "UI");
            foreach (string arquivo in Directory.GetFiles(pasta, "HUD*.cs"))
            {
                string codigo = File.ReadAllText(arquivo);
                Assert.IsFalse(codigo.Contains("rotuloPrincipal.text =") || codigo.Contains("iconePrincipal.sprite ="),
                    "o texto e o ícone do botão principal são do ControlesToque: " + Path.GetFileName(arquivo));
            }
        }

        /// <summary>Um Button comum na tela voltaria a criar lixo ao fechar os painéis.</summary>
        [Test]
        public void ATelaSoCriaBotaoUI()
        {
            string pasta = Path.Combine(Application.dataPath, "_Projeto", "Scripts", "UI");
            foreach (string arquivo in Directory.GetFiles(pasta, "*.cs", SearchOption.AllDirectories))
                Assert.IsFalse(File.ReadAllText(arquivo).Contains("AddComponent<Button>"), "use BotaoUI em " + Path.GetFileName(arquivo));
        }
    }
}
