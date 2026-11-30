using System.IO;
using Jogo.Ferramentas;
using Jogo.Itens;
using Jogo.Jogador;
using Jogo.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>
    /// A7d: encaixe dos itens KayKit na mão (Pega), prefabs na pose do chão e ícones em silhueta da mochila.
    /// Os três últimos testes conferem o que MontarItensMao.Montar e RenderizarIcones.Gerar (-ComGraficos) geram.
    /// </summary>
    public class ItensMaoTestes
    {
        private const string PastaItens = "Assets/_Projeto/Resources/Itens/";
        private const string Rodar = " Rode MontarItensMao.Montar e depois RenderizarIcones.Gerar (-ComGraficos).";

        // ---------- Encaixe (conta pura do FerramentasJogador) ----------

        [TestCase(0f, 0f, 0f, 0f, 0f, 0f, 1f)]
        [TestCase(0.1f, 0.3f, -0.05f, 0f, 0f, 180f, 1f)]
        [TestCase(-0.2f, 0.05f, 0.4f, 90f, 0f, 0f, 1.3f)]
        [TestCase(0.02f, -0.6f, 0.1f, 10f, -70f, 35f, 0.8f)]
        public void EncaixeLevaAPegaParaAOrigemDaMaoComOGiroPadrao(float px, float py, float pz, float gx, float gy, float gz, float escalaPega)
        {
            Quaternion giroMao = Quaternion.Euler(-15f, 30f, -10f);
            var posicaoPega = new Vector3(px, py, pz);
            Quaternion giroPega = Quaternion.Euler(gx, gy, gz);
            FerramentasJogador.CalcularEncaixe(giroMao, 0.55f, posicaoPega, giroPega, escalaPega,
                out Vector3 posicao, out Quaternion giro, out float escala);

            Assert.AreEqual(0.55f * escalaPega, escala, 1e-5f);
            Vector3 pegaNaMao = posicao + giro * (posicaoPega * escala);
            Assert.Less(pegaNaMao.magnitude, 1e-4f, "a Pega tem de cair na origem de Mao");
            Assert.Less(Quaternion.Angle(giro * giroPega, giroMao), 0.01f, "a Pega tem de ficar com o giro dos braços");
        }

        [Test]
        public void EncaixeComTransformsDeVerdadeBateComAConta()
        {
            var mao = new GameObject("Mao");
            try
            {
                mao.transform.SetPositionAndRotation(new Vector3(0.34f, 1.4f, 0.54f), Quaternion.Euler(26f, -14f, 10f));
                var raiz = new GameObject("Ferramenta").transform;
                raiz.SetParent(mao.transform, false);
                raiz.localRotation = Quaternion.Euler(-15f, 30f, -10f);
                raiz.localScale = Vector3.one * 0.55f;
                var pega = new GameObject(FerramentasJogador.NomePega).transform;
                pega.SetParent(raiz, false);
                pega.localPosition = new Vector3(0f, 0.14f, -0.3f);
                pega.localRotation = Quaternion.Euler(90f, 0f, 180f);
                pega.localScale = Vector3.one * 1.2f;

                Quaternion giroMao = raiz.localRotation;
                FerramentasJogador.CalcularEncaixe(raiz.localRotation, raiz.localScale.x, pega.localPosition, pega.localRotation,
                    pega.localScale.x, out Vector3 posicao, out Quaternion giro, out float escala);
                raiz.localScale = Vector3.one * escala;
                raiz.SetLocalPositionAndRotation(posicao, giro);

                Assert.Less(Vector3.Distance(pega.position, mao.transform.position), 1e-4f);
                Assert.Less(Quaternion.Angle(pega.rotation, mao.transform.rotation * giroMao), 0.01f);
                Assert.AreEqual(0.55f * 1.2f, raiz.localScale.x, 1e-5f);
            }
            finally { Object.DestroyImmediate(mao); }
        }

        // ---------- Pós-processamento do ícone (puro) ----------

        [Test]
        public void ChanfroMedeDistanciaRetaEDiagonal()
        {
            const int lado = 21;
            var alvo = new bool[lado * lado];
            alvo[10 * lado + 10] = true;
            float[] d = RenderizarIcones.Chanfro(alvo, lado);
            Assert.AreEqual(0f, d[10 * lado + 10], 1e-5f);
            Assert.AreEqual(3f, d[10 * lado + 13], 1e-4f);
            Assert.AreEqual(2f * 1.4142135f, d[12 * lado + 12], 1e-3f);
        }

        [Test]
        public void GlifoRecortaLinhaEntreDuasCoresEMantemSilhuetaBranca()
        {
            const int lado = 64;
            Quadrado(lado, 16, 48, out Color32[] cor, out int[] parte, out bool[] cobertura);
            for (int y = 16; y < 48; y++)
                for (int x = 32; x < 48; x++) cor[y * lado + x] = new Color32(40, 60, 220, 255);

            byte[] alfa = RenderizarIcones.Glifo(cor, parte, cobertura, lado, 2f, 0f, 0.12f, 0f, 0f, 32);

            Assert.AreEqual(0, alfa[2 * 32 + 2], "fundo transparente");
            Assert.AreEqual(255, alfa[16 * 32 + 10], "metade vermelha cheia");
            Assert.AreEqual(255, alfa[16 * 32 + 21], "metade azul cheia");
            Assert.AreEqual(0, alfa[16 * 32 + 15], "linha recortada entre as cores");
        }

        [Test]
        public void GlifoEngrossaPartesFinas()
        {
            const int lado = 32;
            var cor = new Color32[lado * lado];
            var parte = new int[lado * lado];
            var cobertura = new bool[lado * lado];
            for (int i = 0; i < parte.Length; i++) parte[i] = -1;
            for (int x = 4; x < 28; x++)
            {
                int i = 16 * lado + x;
                cobertura[i] = true; parte[i] = 0; cor[i] = new Color32(200, 150, 90, 255);
            }
            byte[] fino = RenderizarIcones.Glifo(cor, parte, cobertura, lado, 2f, 0f, 0.12f, 0f, 0f, 16);
            byte[] grosso = RenderizarIcones.Glifo(cor, parte, cobertura, lado, 2f, 3f, 0.12f, 0f, 0f, 16);
            // Saída 16 px: o traço (y = 16) cai no pixel de saída 8, que junta as linhas 16 e 17.
            Assert.AreEqual(128, fino[8 * 16 + 8], 1, "1 px ocupa só metade do pixel de saída");
            Assert.AreEqual(0, fino[6 * 16 + 8], "sem engrossar, nada ao lado");
            Assert.AreEqual(255, grosso[8 * 16 + 8], "engrossado, o traço enche o pixel de saída");
            Assert.Greater(grosso[6 * 16 + 8], 0, "e cresce para os lados");
        }

        [Test]
        public void RegiaoFinaDaTexturaNaoViraLinha()
        {
            const int lado = 64;
            Quadrado(lado, 8, 56, out Color32[] cor, out int[] parte, out bool[] cobertura);
            for (int y = 8; y < 56; y++)
                for (int x = 31; x < 33; x++) cor[y * lado + x] = new Color32(30, 30, 30, 255); // rabisco de 2 px

            byte[] comLinha = RenderizarIcones.Glifo(cor, parte, cobertura, lado, 2f, 0f, 0.12f, 0f, 0f, 32);
            byte[] semLinha = RenderizarIcones.Glifo(cor, parte, cobertura, lado, 2f, 0f, 0.12f, 4f, 0f, 32);
            Assert.AreEqual(0, comLinha[16 * 32 + 15], "sem filtro, o rabisco recorta");
            Assert.AreEqual(255, semLinha[16 * 32 + 15], "com o filtro de região fina, a silhueta fica inteira");
        }

        private static void Quadrado(int lado, int inicio, int fim, out Color32[] cor, out int[] parte, out bool[] cobertura)
        {
            cor = new Color32[lado * lado];
            parte = new int[lado * lado];
            cobertura = new bool[lado * lado];
            for (int i = 0; i < parte.Length; i++) parte[i] = -1;
            for (int y = inicio; y < fim; y++)
                for (int x = inicio; x < fim; x++)
                {
                    int i = y * lado + x;
                    cobertura[i] = true; parte[i] = 0; cor[i] = new Color32(220, 50, 40, 255);
                }
        }

        // ---------- O que os montadores geram ----------

        [Test]
        public void TabelasApontamParaItensEModelosQueExistem()
        {
            foreach (MontarItensMao.Especificacao e in MontarItensMao.Especificacoes)
            {
                Assert.AreNotEqual("tocha", e.Id, "a tocha é de outra frente");
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<ItemDefinicao>(PastaItens + e.Id + ".asset"), "item inexistente: " + e.Id);
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>(ImportarPacotesKayKit.CaminhoFbx(e.Pacote, e.Modelo)),
                    $"FBX ausente: {e.Pacote}/{e.Modelo}. Rode ImportarPacotesKayKit.GarantirImportados.");
                Assert.Greater(e.Tamanho, 0.05f);
                Assert.Greater(e.EscalaMao, 0f);
            }
            foreach (RenderizarIcones.Icone icone in RenderizarIcones.Icones)
            {
                if (!icone.SoTema)
                    Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<ItemDefinicao>(PastaItens + icone.Id + ".asset"), "item inexistente: " + icone.Id);
                else
                    Assert.IsTrue(BancoItens.Item(icone.Id) != null || Jogo.Construcao.BancoPecas.De(icone.Id) != null ||
                        Jogo.Construcao.BancoDecoracoes.De(icone.Id) != null, "não é item, peça nem decoração: " + icone.Id);
                Assert.IsNotNull(icone.Carregar(), "modelo ausente: " + icone.Origem);
            }
        }

        [Test]
        public void PrefabsFicamNaPoseDoChaoComPegaSoNosItensDaMao()
        {
            var materialItens = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesKayKit.CaminhoMatItens);
            foreach (MontarItensMao.Especificacao e in MontarItensMao.Especificacoes)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MontarItensMao.CaminhoPrefab(e.Id));
                Assert.IsNotNull(prefab, "falta o prefab de " + e.Id + "." + Rodar);
                var item = AssetDatabase.LoadAssetAtPath<ItemDefinicao>(PastaItens + e.Id + ".asset");
                Assert.AreEqual(prefab, item.prefabVisual, e.Id + ": prefabVisual não ligado." + Rodar);
                Assert.AreEqual(e.NaMao, prefab.transform.Find(FerramentasJogador.NomePega) != null, e.Id + ": Pega");
                Assert.IsEmpty(prefab.GetComponentsInChildren<Collider>(true), e.Id + ": item não leva colisor");
                Assert.IsEmpty(prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true), e.Id + ": sem pele por quadro");

                GameObject copia = Object.Instantiate(prefab);
                try
                {
                    Renderer[] desenhos = copia.GetComponentsInChildren<Renderer>(true);
                    Assert.IsNotEmpty(desenhos, e.Id);
                    Bounds limites = desenhos[0].bounds;
                    foreach (Renderer desenho in desenhos)
                    {
                        limites.Encapsulate(desenho.bounds);
                        foreach (Material m in desenho.sharedMaterials)
                            Assert.AreEqual(materialItens, m, e.Id + ": material único dos itens (KayKit_Itens)");
                        Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, desenho.shadowCastingMode, e.Id);
                    }
                    Assert.AreEqual(0f, limites.min.y, 0.005f, e.Id + ": apoiado em y = 0");
                    Assert.AreEqual(0f, limites.center.x, 0.005f, e.Id + ": centrado em X");
                    Assert.AreEqual(0f, limites.center.z, 0.005f, e.Id + ": centrado em Z");
                    float maior = Mathf.Max(limites.size.x, Mathf.Max(limites.size.y, limites.size.z));
                    Assert.AreEqual(e.Tamanho, maior, e.Tamanho * 0.02f, e.Id + ": tamanho no mundo");
                }
                finally { Object.DestroyImmediate(copia); }
            }
        }

        [Test]
        public void IconesEmSilhuetaEstaoNoTemaNoItemENoPadraoDosAprovados()
        {
            var tema = AssetDatabase.LoadAssetAtPath<TemaUI>(MontarTemaUI.CaminhoTema);
            Assert.IsNotNull(tema);
            foreach (RenderizarIcones.Icone icone in RenderizarIcones.Icones)
            {
                string caminho = RenderizarIcones.CaminhoIcone(icone.Id);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(caminho);
                Assert.IsNotNull(sprite, "falta " + caminho + "." + Rodar);
                Assert.AreEqual("ic_" + icone.Id, sprite.name);
                Assert.Contains(sprite, tema.icones, icone.Id + ": o TemaUI é onde a HUD procura o ícone");
                if (!icone.SoTema)
                    Assert.AreEqual(sprite, AssetDatabase.LoadAssetAtPath<ItemDefinicao>(PastaItens + icone.Id + ".asset").icone, icone.Id);
                foreach (Sprite outro in tema.icones)
                    if (outro != null && outro != sprite) Assert.AreNotEqual(sprite.name, outro.name, "nome repetido no tema: " + sprite.name);

                var png = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    string disco = Path.GetFullPath(Path.Combine(Application.dataPath, "..", caminho));
                    Assert.IsTrue(png.LoadImage(File.ReadAllBytes(disco)));
                    Assert.AreEqual(RenderizarIcones.LadoSaida, png.width);
                    Assert.AreEqual(RenderizarIcones.LadoSaida, png.height);
                    Color32[] pixels = png.GetPixels32();
                    int opacos = 0, xMin = int.MaxValue, xMax = -1, yMin = int.MaxValue, yMax = -1;
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        if (pixels[i].a < 128) continue;
                        Assert.AreEqual(255, pixels[i].r, icone.Id + ": silhueta branca (a HUD pinta)");
                        opacos++;
                        int x = i % png.width, y = i / png.width;
                        if (x < xMin) xMin = x;
                        if (x > xMax) xMax = x;
                        if (y < yMin) yMin = y;
                        if (y > yMax) yMax = y;
                    }
                    Assert.Greater(opacos, pixels.Length / 20, icone.Id + ": silhueta legível");
                    int maiorLado = Mathf.Max(xMax - xMin, yMax - yMin) + 1;
                    Assert.Greater(maiorLado, png.width * 0.85f, icone.Id + ": ocupa o quadro como os aprovados");
                    Assert.GreaterOrEqual(Mathf.Min(xMin, yMin), 8, icone.Id + ": margem transparente");
                }
                finally { Object.DestroyImmediate(png); }
            }
        }
    }
}
