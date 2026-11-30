using System;
using Jogo.Mundo;
using Jogo.Qualidade;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Jogo.Testes
{
    public class AguaSubmersaTestes
    {
        [TestCase(2.5f)]
        [TestCase(10f)]
        public void Gotas_IntensidadeComecaEmUmEZeraAteTresSegundos(float duracao)
        {
            Assert.That(EstadoGotasLente.Intensidade(0f, duracao), Is.EqualTo(1f));
            Assert.That(EstadoGotasLente.Intensidade(3f, duracao), Is.Zero);
            float anterior = 1f;
            for (int i = 0; i <= 180; i++)
            {
                float atual = EstadoGotasLente.Intensidade(i / 60f, duracao);
                Assert.That(atual, Is.InRange(0f, anterior));
                anterior = atual;
            }
        }

        [Test]
        public void Gotas_CargaSecaOscilacaoNaSuperficieEConvesNaoDisparam()
        {
            var estado = new EstadoGotasLente();
            for (int i = 0; i < 360; i++)
            {
                float profundidade = (i & 1) == 0 ? 0.04f : -0.04f;
                Assert.That(estado.Atualizar(profundidade, false, true, 1f / 60, 2.5f, 0.18f, 0.25f), Is.Zero);
            }
            for (int i = 0; i < 60; i++)
                estado.Atualizar(0.3f, true, false, 1f / 60, 2.5f, 0.18f, 0.25f);
            Assert.That(estado.Atualizar(-1f, false, false, 1f / 60, 2.5f, 0.18f, 0.25f), Is.Zero);
        }

        [Test]
        public void Gotas_MergulhoCurtoNaoArma_ConfirmadoSecaELimparImpedeGotasAntigas()
        {
            var estado = new EstadoGotasLente();
            estado.Atualizar(0.3f, true, true, 0.1f, 2.5f, 0.18f, 0.25f);
            Assert.That(estado.Atualizar(-0.1f, false, true, 0.1f, 2.5f, 0.18f, 0.25f), Is.Zero);
            for (int i = 0; i < 30; i++) estado.Atualizar(0.3f, true, true, 1f / 60, 2.5f, 0.18f, 0.25f);
            Assert.That(estado.Atualizar(-0.1f, false, true, 0f, 2.5f, 0.18f, 0.25f), Is.EqualTo(1f));
            Assert.That(estado.Atualizar(-1f, false, false, 2.5f, 2.5f, 0.18f, 0.25f), Is.Zero);
            for (int i = 0; i < 30; i++) estado.Atualizar(1f, true, true, 1f / 60, 2.5f, 0.18f, 0.25f);
            estado.Limpar();
            Assert.That(estado.Atualizar(-1f, false, false, 0f, 2.5f, 0.18f, 0.25f), Is.Zero);
        }

        [Test]
        public void Gotas_LogicaNaoAlocaPorQuadro()
        {
            var estado = new EstadoGotasLente();
            estado.Atualizar(0f, false, false, 0f, 2.5f, 0.18f, 0.25f);
            int[] medidas = ContadorLixo.Repetir(() =>
            {
                for (int i = 0; i < 10000; i++)
                    estado.Atualizar((i % 120) < 60 ? 0.4f : -0.2f, true, true, 1f / 60, 2.5f, 0.18f, 0.25f);
            });
            TestContext.WriteLine("gotas, 10000 atualizações por medida, alocações: " + string.Join(", ", medidas));
            for (int i = 1; i < medidas.Length; i++)
                Assert.That(medidas[i], Is.Zero, "A lógica das gotas precisa produzir 0 B por quadro (medida " + (i + 1) + ").");
        }

        [Test]
        public void Ambiente_TrocaDePerfilEmUso_DesligaTudoNoBaixo()
        {
            var objeto = new GameObject("Prova A8 ambiente");
            var cameraObjeto = new GameObject("Prova A8 câmera");
            try
            {
                var camera = cameraObjeto.AddComponent<Camera>();
                camera.enabled = false;
                var ambiente = objeto.AddComponent<AmbienteSubmerso>();
                // Awake não é garantido em EditMode para MonoBehaviour sem ExecuteAlways.
                // Por reflexão: no modo de edição o Unity recusa SendMessage (ShouldRunBehaviour).
                if (ambiente.LimiteParticulas == 0)
                    typeof(AmbienteSubmerso).GetMethod("Awake", System.Reflection.BindingFlags.Instance
                        | System.Reflection.BindingFlags.NonPublic).Invoke(ambiente, null);
                ambiente.Atualizar(camera, true, 2);
                Assert.That(ambiente.Ativo, Is.True);
                Assert.That(ambiente.LimiteParticulas, Is.EqualTo(48));
                ambiente.Atualizar(camera, true, 1);
                Assert.That(ambiente.LimiteParticulas, Is.EqualTo(24));
                ambiente.Atualizar(camera, true, 0);
                Assert.That(ambiente.Ativo, Is.False);
                foreach (Renderer desenho in objeto.GetComponentsInChildren<Renderer>()) Assert.That(desenho.enabled, Is.False);
                foreach (ParticleSystem sistema in objeto.GetComponentsInChildren<ParticleSystem>()) Assert.That(sistema.isPlaying, Is.False);
                ambiente.Atualizar(camera, false, 2);
                Assert.That(ambiente.Ativo, Is.False);
                ambiente.Atualizar(camera, true, 2);
                Assert.That(ambiente.LimiteParticulas, Is.EqualTo(48));
                TestContext.WriteLine("A8 ambiente: Alto=48, Médio=24, Baixo=0 efeitos ativos.");
            }
            finally
            {
                Object.DestroyImmediate(objeto);
                Object.DestroyImmediate(cameraObjeto);
            }
        }
    }

    /// <summary>Executar com GPU habilitada: testa o HLSL usado pelo jogo via leitura de um pixel linear.</summary>
    public class AguaSubmersaShaderTestes
    {
        private Material prova;
        private RenderTexture alvo, anterior;
        private Texture2D leitura;
        private Vector4 onda0, onda1, onda2, origem;
        private float tempo;

        [SetUp]
        public void Preparar()
        {
            // Roda o HLSL de verdade na placa de vídeo. Na rodada normal (sem placa) fica como "pulado";
            // a prova é: ferramentas\testar.ps1 -Filtro AguaSubmersa -ComGraficos
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Exige placa de vídeo: testar.ps1 -Filtro AguaSubmersa -ComGraficos");
            Shader shader = Shader.Find("Hidden/Jogo/ProvaAguaSubmersa");
            Assert.That(shader, Is.Not.Null);
            Assert.That(shader.isSupported, Is.True);
            prova = new Material(shader);
            alvo = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            alvo.Create();
            leitura = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
            anterior = RenderTexture.active;
            onda0 = Shader.GetGlobalVector("_Onda0"); onda1 = Shader.GetGlobalVector("_Onda1");
            onda2 = Shader.GetGlobalVector("_Onda2"); origem = Shader.GetGlobalVector("_OrigemMundo");
            tempo = Shader.GetGlobalFloat("_OndaTempo");
            Shader.SetGlobalVector("_Onda0", Vector4.zero); Shader.SetGlobalVector("_Onda1", Vector4.zero);
            Shader.SetGlobalVector("_Onda2", Vector4.zero); Shader.SetGlobalVector("_OrigemMundo", Vector4.zero);
            Shader.SetGlobalFloat("_OndaTempo", 0f);
            prova.SetMatrix("_MatrizProva", Matrix4x4.identity);
            prova.SetVector("_PlanoProva", new Vector4(0, 0, 1, 0.35f));
            prova.SetVector("_CameraProva", Vector4.zero);
        }

        [TearDown]
        public void Limpar()
        {
            if (prova == null) return;
            Shader.SetGlobalVector("_Onda0", onda0); Shader.SetGlobalVector("_Onda1", onda1);
            Shader.SetGlobalVector("_Onda2", onda2); Shader.SetGlobalVector("_OrigemMundo", origem);
            Shader.SetGlobalFloat("_OndaTempo", tempo);
            RenderTexture.active = anterior;
            Object.DestroyImmediate(prova); Object.DestroyImmediate(alvo); Object.DestroyImmediate(leitura);
        }

        private Color Medir(float modo, Vector4 ponto, Vector4 dados = default)
        {
            prova.SetFloat("_ModoProva", modo);
            prova.SetVector("_PontoProva", ponto);
            prova.SetVector("_DadosProva", dados);
            Graphics.Blit(Texture2D.whiteTexture, alvo, prova);
            RenderTexture.active = alvo;
            leitura.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
            leitura.Apply();
            return leitura.GetPixel(0, 0);
        }

        [Test]
        public void Braco_TransicaoNoMenisco_SemAzularPontoAcimaDaOnda()
        {
            for (int i = -10; i <= 10; i++)
            {
                Color medida = Medir(0, new Vector4(0, i * 0.01f, 0.35f, 0));
                Assert.That(medida.r, Is.EqualTo(medida.g).Within(0.0001f));
                Assert.That(medida.r > 0f, Is.EqualTo(i < 0));
            }
            Shader.SetGlobalVector("_Onda0", new Vector4(1, 0, 0.2f, 4f));
            for (int i = -10; i <= 10; i++)
            {
                Color medida = Medir(0, new Vector4(i * 0.01f, 0, 0.35f, 0));
                Assert.That(medida.r, Is.EqualTo(medida.g).Within(0.0001f), "A onda deve coincidir por pixel.");
            }
            Color conves = Medir(0, new Vector4(0, 1.4f, 0.4f, 0));
            Assert.That(conves.r, Is.LessThan(0));
        }

        [Test]
        public void Absorcao_PeleProximaPerdeMaisVermelhoQueAzul()
        {
            Color medida = Medir(1, Vector4.zero, new Vector4(0.2f, 0.5f, 0f, 0));
            Assert.That(medida.r, Is.LessThan(0.72f));
            Assert.That(medida.b, Is.GreaterThan(0.88f));
            Assert.That(medida.r, Is.LessThan(medida.g));
            TestContext.WriteLine("A8 transmitância a 20 cm, trajeto 50 cm: " + medida);
        }

        [TestCase(1f)]
        [TestCase(3f)]
        [TestCase(8f)]
        public void Absorcao_LongeDaLente_ContinuaIgualAoAprovadoNoA3(float profundidade)
        {
            // Jangada, peixes e praias: 0,85 por metro de fundo + 0,30 por metro de olhar com a câmera submersa.
            const float olhar = 5f;
            Color medida = Medir(1, Vector4.zero, new Vector4(profundidade, olhar, 1f, olhar));
            float caminho = profundidade * 0.85f + olhar * 0.30f;
            Assert.That(medida.r, Is.EqualTo(Mathf.Exp(-0.46f * caminho)).Within(0.002f));
            Assert.That(medida.g, Is.EqualTo(Mathf.Exp(-0.13f * caminho)).Within(0.002f));
            Assert.That(medida.b, Is.EqualTo(Mathf.Exp(-0.075f * caminho)).Within(0.002f));
        }

        [Test]
        public void Fundo_EscureceAoOlharParaBaixoEAoMergulhar()
        {
            Color cima = Medir(2, Vector4.zero, new Vector4(0.5f, 1f, 0, 0));
            Color baixo = Medir(2, Vector4.zero, new Vector4(-0.8f, 1f, 0, 0));
            Color fundo = Medir(2, Vector4.zero, new Vector4(-0.8f, 10f, 0, 0));
            Assert.That(cima.g, Is.GreaterThan(baixo.g * 2f));
            Assert.That(baixo.g, Is.GreaterThan(fundo.g));
        }

        [Test]
        public void Causticas_MesmoPontoEmDoisSetoresEAposRecentrar()
        {
            Vector4 ponto = new Vector4(0.25f, -0.5f, 0.75f, 0);
            Color referencia = Medir(3, ponto);
            prova.SetMatrix("_MatrizProva", Matrix4x4.Translate(new Vector3(3, 0, 3)));
            Color outroSetor = Medir(3, ponto - new Vector4(3, 0, 3, 0));
            Assert.That(Vector4.Distance(referencia, outroSetor), Is.LessThan(0.0001f));
            Shader.SetGlobalVector("_OrigemMundo", new Vector4(1000, 0, 1000, 0));
            prova.SetMatrix("_MatrizProva", Matrix4x4.Translate(new Vector3(-997, 0, -997)));
            Color recentrado = Medir(3, ponto - new Vector4(3, 0, 3, 0));
            float erro = Vector4.Distance(referencia, recentrado);
            Assert.That(erro, Is.LessThan(0.0001f));
            TestContext.WriteLine("A8 erro UV das cáusticas após mudar setor/origem: " + erro);
        }
    }
}
