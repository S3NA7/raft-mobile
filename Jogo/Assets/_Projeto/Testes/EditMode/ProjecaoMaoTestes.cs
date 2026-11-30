using Jogo.Ferramentas;
using Jogo.Jogador;
using Jogo.Mundo;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Jogo.Testes
{
    public class ProjecaoMaoTestes
    {
        [TestCase(55f, 16f / 9f)]
        [TestCase(65f, 19.5f / 9f)]
        [TestCase(70f, 20f / 9f)]
        [TestCase(73f, 16f / 9f)]
        [TestCase(85f, 20f / 9f)]
        [TestCase(100f, 19.5f / 9f)]
        public void CompensacaoConservaOitoCantosEmProfundidadesDiferentes(float fov, float proporcao)
        {
            Vector3 escala = ProjecaoMao.Escala(fov, proporcao);
            Vector3 baseProjetada = Vector3.Scale(ProjecaoMao.PosicaoReferencia, escala);
            Assert.Less(Vector3.Distance(baseProjetada, ProjecaoMao.Posicao(fov, proporcao)), 1e-6f);
            for (int i = 0; i < 8; i++)
            {
                Vector3 canto = ProjecaoMao.PosicaoReferencia + new Vector3(
                    (i & 1) == 0 ? -.12f : .12f, (i & 2) == 0 ? -.09f : .25f, (i & 4) == 0 ? -.2f : .4f);
                Vector2 antes = Projetar(canto, ProjecaoMao.CampoVisual, ProjecaoMao.ProporcaoReferencia);
                Vector2 depois = Projetar(Vector3.Scale(canto, escala), fov, proporcao);
                Assert.Less(Vector2.Distance(antes, depois), 1e-6f, "o tamanho/posição não deve respirar com o FOV");
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LimiteAnaliticoMantemOsCantosDentroDaFaixa(bool zonaBaixa)
        {
            Rect zona = zonaBaixa ? ProjecaoMao.ZonaBaixa : ProjecaoMao.ZonaAlta;
            for (int x = -3; x <= 3; x++)
                for (int y = -3; y <= 3; y++)
                    for (int z = -3; z <= 3; z++)
                    {
                        Vector3 ponto = new Vector3(x * .4f, y * .8f, z * .3f);
                        float escala = ProjecaoMao.LimitarEscala(ponto, 1f, zona);
                        Assert.That(escala, Is.InRange(0f, 1f));
                        Vector3 final = ProjecaoMao.PosicaoReferencia + ponto * escala;
                        Vector2 uv = Projetar(final, ProjecaoMao.CampoVisual, ProjecaoMao.ProporcaoReferencia);
                        Assert.That(uv.x, Is.InRange(zona.xMin - 1e-5f, zona.xMax + 1e-5f));
                        Assert.That(uv.y, Is.InRange(zona.yMin - 1e-5f, zona.yMax + 1e-5f));
                        Assert.GreaterOrEqual(final.z, .08f - 1e-5f);
                    }
        }

        [Test]
        public void BracadasConservamProjecaoQuandoFovEProporcaoMudam()
        {
            var cameraObjeto = new GameObject("Camera nado A8");
            try
            {
                Camera camera = cameraObjeto.AddComponent<Camera>();
                camera.fieldOfView = ProjecaoMao.CampoVisual;
                camera.aspect = ProjecaoMao.ProporcaoReferencia;
                var mao = new GameObject("Mao").transform;
                mao.SetParent(camera.transform, false);
                mao.SetLocalPositionAndRotation(ProjecaoMao.PosicaoReferencia, ProjecaoMao.GiroRepouso);
                var enquadramento = mao.gameObject.AddComponent<EnquadramentoMao>();
                enquadramento.Preparar();
                var prefab = Resources.Load<GameObject>("Modelos/Personagens/Bracos");
                Assert.IsNotNull(prefab);
                var bracos = Object.Instantiate(prefab, mao, false).GetComponent<BracosPrimeiraPessoa>();
                Assert.IsTrue(bracos.Preparar(mao));
                var ossos = bracos.GetComponentsInChildren<Transform>(true);
                foreach (float fase in new[] { 0f, .18f, .28f, .5f, .72f, .95f })
                {
                    enquadramento.IniciarPose();
                    bracos.Atualizar(1f, 1f, fase, 1f, .6f, .3f, 0f);
                    camera.fieldOfView = ProjecaoMao.CampoVisual;
                    camera.aspect = ProjecaoMao.ProporcaoReferencia;
                    enquadramento.Aplicar();
                    var referencia = new Vector3[ossos.Length];
                    for (int i = 0; i < ossos.Length; i++) referencia[i] = camera.WorldToViewportPoint(ossos[i].position);
                    foreach (float proporcao in new[] { 16f / 9f, 19.5f / 9f, 20f / 9f })
                        foreach (float fov in new[] { 60f, 65f, 73f, 85f })
                        {
                            camera.fieldOfView = fov; camera.aspect = proporcao;
                            enquadramento.IniciarPose();
                            bracos.Atualizar(1f, 1f, fase, 1f, .6f, .3f, 0f);
                            enquadramento.Aplicar();
                            for (int i = 0; i < ossos.Length; i++)
                            {
                                if (!ossos[i].name.Contains("Punho") && !ossos[i].name.Contains("Dedo") && !ossos[i].name.Contains("Polegar")) continue;
                                Vector3 atual = camera.WorldToViewportPoint(ossos[i].position);
                                Assert.Less(Vector3.Distance(referencia[i], atual), 1e-4f,
                                    $"{ossos[i].name}, fase={fase}, FOV={fov}, proporção={proporcao}");
                            }
                        }
                }
            }
            finally { Object.DestroyImmediate(cameraObjeto); }
        }

        [Test]
        public void TochaTemPegaEUnicaLuzNaChamaComAForcaDaCaverna()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MontarTochas.CaminhoPrefabTochaEquipada);
            Assert.IsNotNull(prefab, "Rode MontarTochas.Montar.");
            Transform pega = prefab.transform.Find(FerramentasJogador.NomePega);
            Assert.IsNotNull(pega, "Rode MontarTochas.Montar: Pega ausente.");
            Assert.That(pega.localScale.x, Is.InRange(.95f, 1.05f), "pedido do Arthur em 30/11/2026: tocha maior");
            Assert.Greater(pega.localPosition.y, 0f);
            Transform chama = prefab.transform.Find("ChamaTocha");
            Assert.IsNotNull(chama);
            var luzes = prefab.GetComponentsInChildren<LuzTocha>(true);
            Assert.AreEqual(1, luzes.Length);
            Assert.AreEqual(chama, luzes[0].transform);
            Assert.IsEmpty(prefab.GetComponentsInChildren<Light>(true), "nenhuma Point Light");
            var dados = new SerializedObject(luzes[0]);
            Assert.AreEqual(Vector3.zero, dados.FindProperty("deslocamentoLocal").vector3Value);
            // É a única luz de verdade da Caverna (GDD): não pode ser enfraquecida para poupar a pele. Quem reduz o
            // ganho só perto da chama (menos de ~0,9 m) é o Jogo/Toon.
            float intensidade = dados.FindProperty("intensidade").floatValue;
            Assert.That(intensidade, Is.InRange(1.8f, 2.2f), "a tocha tem que iluminar a Caverna");
            TestContext.WriteLine($"A8 tocha: escala={pega.localScale.x:P0}; intensidade={intensidade:0.00}; luzes globais={luzes.Length}");
            foreach (ParticleSystem ps in chama.GetComponentsInChildren<ParticleSystem>(true))
            {
                Assert.AreEqual(ParticleSystemSimulationSpace.Local, ps.main.simulationSpace);
                Assert.AreEqual(ParticleSystemScalingMode.Hierarchy, ps.main.scalingMode);
            }

            var mao = new GameObject("Mao prova tocha");
            try
            {
                GameObject copia = Object.Instantiate(prefab, mao.transform, false);
                copia.transform.localScale = Vector3.one * .55f;
                copia.transform.localRotation = Quaternion.Euler(-15f, 30f, -10f);
                FerramentasJogador.EncaixarNaMao(copia);
                float tamanhoNaMao = copia.transform.localScale.x / .55f;
                TestContext.WriteLine($"tocha na mão: {tamanhoNaMao:P0} do tamanho original (era 65%)");
                Assert.That(tamanhoNaMao, Is.InRange(.90f, 1.05f), "o limite da tela diminuiu demais a tocha");
                Transform pegaCopia = copia.transform.Find(FerramentasJogador.NomePega);
                Assert.Less(Vector3.Distance(pegaCopia.position, mao.transform.position), 1e-5f);
                foreach (Vector3 giro in new[] { Vector3.zero, new Vector3(25f, -40f, 30f), new Vector3(-15f, 90f, -20f) })
                {
                    mao.transform.SetPositionAndRotation(new Vector3(1f, 2f, 3f), Quaternion.Euler(giro));
                    Transform ponta = copia.transform.Find("ChamaTocha");
                    Assert.AreEqual(ponta.position, copia.GetComponentInChildren<LuzTocha>(true).transform.position);
                    Assert.Less(Vector3.Distance(pegaCopia.position, mao.transform.position), 1e-5f);
                }
            }
            finally { Object.DestroyImmediate(mao); }
        }

        private static Vector2 Projetar(Vector3 p, float fov, float proporcao)
        {
            float vertical = p.z * Mathf.Tan(fov * Mathf.Deg2Rad * .5f);
            return new Vector2(.5f + p.x / (2f * vertical * proporcao), .5f + p.y / (2f * vertical));
        }
    }
}
