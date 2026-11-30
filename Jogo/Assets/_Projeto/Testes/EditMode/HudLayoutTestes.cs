using System.Collections.Generic;
using System.Reflection;
using Jogo.Core;
using Jogo.Itens;
using Jogo.Jogador;
using Jogo.Mundo;
using Jogo.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Jogo.Testes
{
    /// <summary>
    /// M3-02: a HUD montada de verdade (Awake) não tem gráfico que roube toque sem tratá-lo, e o topo central
    /// usa faixas que não se sobrepõem — nem na tela mais estreita (16:9, 1920 de largura de referência).
    /// </summary>
    public class HudLayoutTestes
    {
        private GameObject objeto;
        private HUD hud;

        [SetUp]
        public void Montar()
        {
            objeto = new GameObject("HUD (teste)");
            hud = objeto.AddComponent<HUD>();
            typeof(HUD).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
        }

        [TearDown]
        public void Desmontar()
        {
            Object.DestroyImmediate(objeto);
            foreach (EventSystem sistema in Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (sistema.name == "EventSystem") Object.DestroyImmediate(sistema.gameObject);
        }

        [Test]
        public void NenhumGraficoRoubaToqueSemTratar()
        {
            List<string> indevidos = HUD.ToquesIndevidos(objeto.transform);
            Assert.IsEmpty(indevidos, "pegam toque sem botão/arrasto:\n" + string.Join("\n", indevidos));
        }

        [Test]
        public void FaixasDoTopo_NaoSeSobrepoem()
        {
            var bussola = Faixa("Bussola");
            var alerta = Faixa("Alerta");
            var nivel = Faixa("Faixa nivel");
            var aviso = Faixa("Aviso");
            var alvo = Faixa("Vida do alvo");
            var folego = Faixa("Oxigenio");
            var todas = new[] { bussola, alerta, nivel, aviso, alvo, folego };
            for (int i = 0; i < todas.Length; i++)
                for (int j = i + 1; j < todas.Length; j++)
                {
                    var a = todas[i];
                    var b = todas[j];
                    // Dividem a mesma faixa de propósito, com prioridade no código: alerta/nível e fôlego/alvo.
                    bool dividem = (a.nome == "Alerta" && b.nome == "Faixa nivel") || (a.nome == "Vida do alvo" && b.nome == "Oxigenio");
                    if (dividem) continue;
                    bool sobrepoe = a.baixo < b.cima && b.baixo < a.cima;
                    Assert.IsFalse(sobrepoe, $"{a.nome} ({a.baixo:0}..{a.cima:0}) encosta em {b.nome} ({b.baixo:0}..{b.cima:0})");
                }

            // 16:9 é a mais estreita: metade da largura = 960. O bloco da esquerda (status, nível, calor) vai até 470 da borda.
            const float limite = 960f - 470f - 8f;
            foreach (var f in todas) Assert.LessOrEqual(f.meiaLargura, limite, f.nome + " largo demais: invade o bloco da esquerda em 16:9");
        }

        private static IEnumerable<TestCaseData> CasosDeControle()
        {
            foreach (float proporcao in new[] { 19.5f / 9f, 20f / 9f, 16f / 9f })
            {
                yield return new TestCaseData(proporcao, 1f, false, 73f);
                // V1-05: cada extremo das configurações, sozinho e junto.
                foreach (float tamanho in new[] { Configuracoes.BotoesMinimo, Configuracoes.BotoesMaximo })
                foreach (bool canhoto in new[] { false, true })
                foreach (float fov in new[] { Configuracoes.CampoVisaoMinimo, Configuracoes.CampoVisaoMaximo })
                    yield return new TestCaseData(proporcao, tamanho, canhoto, fov);
            }
        }

        private bool mudouConfiguracao;
        private float tamanhoAntes, fovAntes;
        private bool canhotoAntes;

        private void Configurar(float tamanho, bool canhoto, float fov)
        {
            if (!mudouConfiguracao)
            {
                mudouConfiguracao = true;
                tamanhoAntes = Configuracoes.TamanhoBotoes;
                canhotoAntes = Configuracoes.Canhoto;
                fovAntes = Configuracoes.CampoVisao;
            }
            Configuracoes.TamanhoBotoes = tamanho;
            Configuracoes.Canhoto = canhoto;
            Configuracoes.CampoVisao = fov;
            objeto.GetComponentInChildren<AjusteControles>(true).Aplicar();
        }

        [TearDown]
        public void DevolverConfiguracao()
        {
            if (!mudouConfiguracao) return;
            mudouConfiguracao = false;
            Configuracoes.TamanhoBotoes = tamanhoAntes;
            Configuracoes.Canhoto = canhotoAntes;
            Configuracoes.CampoVisao = fovAntes;
        }

        [Test]
        public void TamanhoUmEDestro_SaoOLayoutAprovado()
        {
            Assert.AreEqual(new Vector2(-150f, 180f), LayoutControles.Posicao("Principal", 1f, out float escala, out bool direita));
            Assert.AreEqual(1f, escala);
            Assert.IsTrue(direita);
            Assert.AreEqual(new Vector2(-340f, 125f), LayoutControles.Posicao("Usar", 1f, out _, out _));
            Assert.AreEqual(new Vector2(-325f, 305f), LayoutControles.Posicao("Pular", 1f, out _, out _));
            Assert.AreEqual(new Vector2(210f, 205f), LayoutControles.Posicao("Joystick", 1f, out _, out direita));
            Assert.IsFalse(direita);
            Assert.AreEqual(new Vector2(-150f, 65f), LayoutControles.Posicao("Trilho da carga", 1f, out _, out _));
            Assert.AreEqual(new Vector2(-340f, 48f), LayoutControles.Posicao("Disponivel", 1f, out _, out _));
            Assert.AreEqual(new Vector2(-82f, 248f), LayoutControles.Posicao("Municao Principal", 1f, out _, out _));
            Assert.AreEqual(new Vector2(-352f, 218f), LayoutControles.Posicao("Prompt Usar", 1f, out _, out _));
        }

        [TestCaseSource(nameof(CasosDeControle))]
        public void Controles_NuncaSeSobrepoem(float proporcao, float tamanho, bool canhoto, float fov)
        {
            RectTransform tela = PrepararTela(proporcao);
            Configurar(tamanho, canhoto, fov);
            Canvas.ForceUpdateCanvases();
            tela.ForceUpdateRectTransforms();
            var areas = new List<(string nome, Rect area, bool redondo)>();
            foreach (BotaoToque botao in objeto.GetComponentsInChildren<BotaoToque>(true))
                areas.Add((botao.name, RetanguloReal((RectTransform)botao.transform, tela), true));
            areas.Add(("Joystick", RetanguloReal((RectTransform)ControlesToque.Joystick.transform, tela), true));
            areas.Add(("Barra de itens", RetanguloReal((RectTransform)tela.Find("Area segura/Barra de itens"), tela), false));
            foreach (var (nome, area, _) in areas)
            {
                Assert.IsTrue(area.xMin >= 0f && area.xMax <= 1f && area.yMin >= 0f && area.yMax <= 1f, $"{nome} fora da tela: {area}");
                bool direita = area.center.x > .5f;
                if (nome == "Principal" || nome == "Usar" || nome == "Pular") Assert.AreEqual(!canhoto, direita, nome + " do lado errado");
                if (nome == "Joystick") Assert.AreEqual(canhoto, direita, "joystick do lado errado");
            }
            for (int i = 0; i < areas.Count; i++)
                for (int j = i + 1; j < areas.Count; j++)
                    Assert.IsFalse(Encostam(areas[i].area, areas[i].redondo, areas[j].area, areas[j].redondo, proporcao),
                        $"{areas[i].nome} {areas[i].area} encosta em {areas[j].nome} {areas[j].area}");
            // A área de olhar não pode ficar embaixo do joystick.
            Rect olhar = RetanguloReal((RectTransform)ControlesToque.Olhar.transform, tela);
            Rect joystick = RetanguloReal((RectTransform)ControlesToque.Joystick.transform, tela);
            Assert.IsFalse(olhar.Contains(joystick.center), "a área de olhar cobre o joystick");
        }

        /// <summary>Botões e joystick são círculos; a barra é um retângulo. Compara as formas que recebem o toque.</summary>
        private static bool Encostam(Rect a, bool aRedondo, Rect b, bool bRedondo, float proporcao)
        {
            if (aRedondo && bRedondo)
            {
                Vector2 d = Vector2.Scale(a.center - b.center, new Vector2(proporcao, 1f)); // em alturas de tela
                return d.magnitude < (a.height + b.height) * .5f + 4f / 1080f; // pelo menos 4 px de respiro
            }
            return a.Overlaps(b);
        }

        private RectTransform PrepararTela(float proporcao)
        {
            var canvas = objeto.transform.Find("Interface").GetComponent<Canvas>();
            canvas.GetComponent<CanvasScaler>().enabled = false;
            canvas.renderMode = RenderMode.WorldSpace;
            var tela = (RectTransform)canvas.transform;
            tela.sizeDelta = new Vector2(1080f * proporcao, 1080f);
            tela.localScale = Vector3.one;
            var segura = (RectTransform)tela.Find("Area segura");
            segura.GetComponent<AreaSegura>().enabled = false;
            segura.anchorMin = Vector2.zero;
            segura.anchorMax = Vector2.one;
            segura.offsetMin = segura.offsetMax = Vector2.zero;
            return tela;
        }

        [TestCaseSource(nameof(CasosDeControle))]
        public void TodosOsEquipaveis_MaoFechadaEItemNaoCobremControles(float proporcao, float tamanho, bool canhoto, float fov)
        {
            Configurar(tamanho, canhoto, fov);
            // A HUD é a de produção, criada pelo Awake do SetUp. Canvas em espaço local permite
            // testar as três resoluções sem depender da janela/Game View do computador de testes.
            var canvas = objeto.transform.Find("Interface").GetComponent<Canvas>();
            canvas.GetComponent<CanvasScaler>().enabled = false;
            canvas.renderMode = RenderMode.WorldSpace;
            var tela = (RectTransform)canvas.transform;
            tela.sizeDelta = new Vector2(1080f * proporcao, 1080f);
            tela.localScale = Vector3.one;
            var segura = (RectTransform)tela.Find("Area segura");
            segura.GetComponent<AreaSegura>().enabled = false;
            segura.anchorMin = Vector2.zero;
            segura.anchorMax = Vector2.one;
            segura.offsetMin = segura.offsetMax = Vector2.zero;

            var cameraObjeto = new GameObject("Camera prova A8");
            var disponibilidade = new GameObject("Disponibilidade prova A8");
            var anteriores = new Dictionary<ItemDefinicao, bool>();
            try
            {
                var ferramentas = disponibilidade.AddComponent<FerramentasJogador>();
                typeof(HUD).GetField("ferramentas", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hud, ferramentas);
                // Todas as ferramentas disponíveis: também mede a barra no seu tamanho máximo real.
                foreach (string id in BancoItens.Equipaveis)
                {
                    var item = BancoItens.Item(id);
                    anteriores.Add(item, item.sempreDisponivel);
                    item.sempreDisponivel = true;
                }
                typeof(HUD).GetMethod("AtualizarFerramentas", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
                Canvas.ForceUpdateCanvases();
                tela.ForceUpdateRectTransforms();

                var controles = new List<(string nome, Rect area)>();
                foreach (BotaoToque botao in objeto.GetComponentsInChildren<BotaoToque>(true))
                    controles.Add((botao.name, RetanguloReal((RectTransform)botao.transform, tela)));
                var barra = segura.Find("Barra de itens");
                foreach (Button botao in barra.GetComponentsInChildren<Button>(true))
                    controles.Add((botao.name, RetanguloReal((RectTransform)botao.transform, tela)));
                controles.Add(("Joystick", RetanguloReal((RectTransform)ControlesToque.Joystick.transform, tela)));
                foreach (string necessario in new[] { "Construir", "Usar", "Principal", "Pular", "Mochila", "Joystick" })
                    Assert.IsTrue(controles.Exists(c => c.nome == necessario), "controle não medido: " + necessario);
                // Qualquer arranjo intermediário da barra (inclusive âncora) fica nesta faixa vertical.
                Rect faixaBarra = RetanguloReal((RectTransform)barra, tela);
                controles.Add(("Faixa da barra em qualquer inventário", Rect.MinMaxRect(0f, faixaBarra.yMin, 1f, faixaBarra.yMax)));
                foreach (var controle in controles)
                {
                    Assert.Greater(controle.area.width, 0f, controle.nome);
                    Assert.Greater(controle.area.height, 0f, controle.nome);
                    TestContext.WriteLine($"A8 controle {proporcao:0.0000} {controle.nome}: {controle.area}");
                }

                Camera camera = cameraObjeto.AddComponent<Camera>();
                camera.fieldOfView = fov; // SensacaoCamera aplica este valor (Configuracoes.CampoVisao)
                camera.aspect = proporcao;
                camera.nearClipPlane = .05f;
                var mao = new GameObject("Mao").transform;
                mao.SetParent(camera.transform, false);
                mao.SetLocalPositionAndRotation(ProjecaoMao.PosicaoReferencia, ProjecaoMao.GiroRepouso);
                var enquadramento = mao.gameObject.AddComponent<EnquadramentoMao>();
                enquadramento.Preparar();
                GameObject prefabBracos = Resources.Load<GameObject>("Modelos/Personagens/Bracos");
                Assert.IsNotNull(prefabBracos, "Rode MontarPersonagens.MontarBracos/MontarCena.");
                var bracos = Object.Instantiate(prefabBracos, mao, false).GetComponent<BracosPrimeiraPessoa>();
                Assert.IsNotNull(bracos);
                Assert.IsTrue(bracos.Preparar(mao));
                bracos.Restaurar();

                var encolhidos = new List<string>();
                foreach (string id in BancoItens.Equipaveis)
                {
                    enquadramento.IniciarPose();
                    GameObject item = FabricaVisual.CriarFerramenta(id, mao);
                    try
                    {
                        FerramentasJogador.EncaixarNaMao(item); // EXATAMENTE o caminho do Awake de FerramentasJogador.
                        bracos.Restaurar();
                        enquadramento.Aplicar();
                        Rect ocupacao = MedirMaoFechada(bracos, camera);
                        // A8-02: quem fica na faixa centro-direita do terço de baixo é a MÃO.
                        float centroX = canhoto ? 1f - ocupacao.center.x : ocupacao.center.x; // espelhada no canhoto
                        Assert.That(centroX, Is.InRange(.55f, .70f), id + ": mão fora de 55–70% da largura");
                        Assert.LessOrEqual(ocupacao.center.y, 1f / 3f, id + ": mão acima do terço de baixo");
                        int malhas = 0;
                        foreach (MeshFilter filtro in item.GetComponentsInChildren<MeshFilter>(true))
                        {
                            if (filtro.sharedMesh == null
                                || filtro.TryGetComponent(out Jogo.Mundo.Caverna.HaloTochaBillboard _)) continue; // brilho, não objeto
                            malhas++;
                            Rect malha = ProjetarCaixa(filtro.sharedMesh.bounds, filtro.transform, camera);
                            ocupacao = Unir(ocupacao, malha);
                        }
                        Assert.Greater(malhas, 0, id + ": sem visual (não aceitar fallback vazio)");
                        TestContext.WriteLine($"A8 {id} {proporcao:0.0000}: X={ocupacao.xMin:P2}..{ocupacao.xMax:P2} "
                            + $"Y={ocupacao.yMin:P2}..{ocupacao.yMax:P2}; escala local={item.transform.localScale.x:0.0000}");
                        // O item não pode virar brinquedo: pelo menos 60% do tamanho normal na mão.
                        float relativa = EscalaRelativa(id, mao, item);
                        TestContext.WriteLine($"A8 {id} {proporcao:0.0000}: tamanho na mão {relativa:P0} do normal");
                        if (relativa < .60f) encolhidos.Add($"{id} {relativa:P0}");
                        var mira = Rect.MinMaxRect(.5f - .02f, .5f - .035f, .5f + .02f, .5f + .035f);
                        Assert.IsFalse(ocupacao.Overlaps(mira), id + ": cobre a mira");
                        Assert.That(ocupacao.xMin, Is.GreaterThanOrEqualTo(0f));
                        Assert.That(ocupacao.xMax, Is.LessThanOrEqualTo(1f));
                        Assert.That(ocupacao.yMin, Is.GreaterThanOrEqualTo(0f));
                        Assert.That(ocupacao.yMax, Is.LessThanOrEqualTo(1f));
                        foreach (var controle in controles)
                        {
                            Rect r = controle.area;
                            float sobreposicao = Mathf.Max(0f, Mathf.Min(ocupacao.xMax, r.xMax) - Mathf.Max(ocupacao.xMin, r.xMin))
                                * Mathf.Max(0f, Mathf.Min(ocupacao.yMax, r.yMax) - Mathf.Max(ocupacao.yMin, r.yMin));
                            Assert.AreEqual(0f, sobreposicao, $"{id}, {proporcao:0.0000}, {controle.nome}: sobreposição={sobreposicao:P4}");
                        }
                    }
                    finally { Object.DestroyImmediate(item); }
                }
                Assert.IsEmpty(encolhidos, "itens encolhidos demais para caber: " + string.Join(", ", encolhidos));
            }
            finally
            {
                foreach (var par in anteriores) par.Key.sempreDisponivel = par.Value;
                Object.DestroyImmediate(cameraObjeto);
                Object.DestroyImmediate(disponibilidade);
            }
        }

        /// <summary>Tamanho final do item na mão dividido pelo tamanho que ele teria só com a Pega (sem o limite da tela).</summary>
        private static float EscalaRelativa(string id, Transform mao, GameObject item)
        {
            GameObject natural = FabricaVisual.CriarFerramenta(id, mao);
            try
            {
                Transform pega = natural.transform.Find(FerramentasJogador.NomePega);
                float esperada = natural.transform.localScale.x * (pega != null ? pega.localScale.x : 1f);
                return item.transform.localScale.x / esperada;
            }
            finally { Object.DestroyImmediate(natural); }
        }

        private static Rect RetanguloReal(RectTransform alvo, RectTransform tela)
        {
            var cantos = new Vector3[4];
            alvo.GetWorldCorners(cantos);
            Vector2 minimo = Vector2.positiveInfinity, maximo = Vector2.negativeInfinity;
            foreach (Vector3 canto in cantos)
            {
                Vector3 p = tela.InverseTransformPoint(canto);
                Vector2 uv = new Vector2((p.x - tela.rect.xMin) / tela.rect.width, (p.y - tela.rect.yMin) / tela.rect.height);
                minimo = Vector2.Min(minimo, uv); maximo = Vector2.Max(maximo, uv);
            }
            return Rect.MinMaxRect(minimo.x, minimo.y, maximo.x, maximo.y);
        }

        private static Rect MedirMaoFechada(BracosPrimeiraPessoa bracos, Camera camera)
        {
            foreach (var pele in bracos.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!pele.enabled || pele.name != "D_Malha") continue;
                var assada = new Mesh();
                try
                {
                    // A caixa do renderer inclui o ombro atrás da câmera. A prova exige a mão inteira:
                    // recorta por influência dos ossos Punho/Dedos/Polegar, incluindo a transição do punho.
                    pele.BakeMesh(assada);
                    Vector3[] vertices = assada.vertices;
                    BoneWeight[] pesos = pele.sharedMesh.boneWeights;
                    Transform[] ossos = pele.bones;
                    Bounds caixa = default;
                    int incluidos = 0;
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        BoneWeight p = pesos[i];
                        float pesoMao = PesoMao(ossos, p.boneIndex0, p.weight0) + PesoMao(ossos, p.boneIndex1, p.weight1)
                            + PesoMao(ossos, p.boneIndex2, p.weight2) + PesoMao(ossos, p.boneIndex3, p.weight3);
                        if (pesoMao < .29f) continue;
                        if (incluidos++ == 0) caixa = new Bounds(vertices[i], Vector3.zero);
                        else caixa.Encapsulate(vertices[i]);
                    }
                    Assert.Greater(incluidos, 20, "mão fechada sem vértices suficientes");
                    return ProjetarCaixa(caixa, pele.transform, camera);
                }
                finally { Object.DestroyImmediate(assada); }
            }
            Assert.Fail("Mão direita fechada não encontrada/visível");
            return default;
        }

        private static float PesoMao(Transform[] ossos, int indice, float peso)
        {
            if (peso <= 0f) return 0f;
            string nome = ossos[indice].name;
            return nome.Contains("Punho") || nome.Contains("Dedo") || nome.Contains("Polegar") ? peso : 0f;
        }

        private static Rect ProjetarCaixa(Bounds b, Transform transformacao, Camera camera)
        {
            Vector2 minimo = Vector2.positiveInfinity, maximo = Vector2.negativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                Vector3 canto = b.center + Vector3.Scale(b.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 uv = camera.WorldToViewportPoint(transformacao.TransformPoint(canto));
                Assert.Greater(uv.z, camera.nearClipPlane, transformacao.name + ": corta o plano próximo");
                minimo = Vector2.Min(minimo, uv); maximo = Vector2.Max(maximo, uv);
            }
            return Rect.MinMaxRect(minimo.x, minimo.y, maximo.x, maximo.y);
        }

        private static Rect Unir(Rect a, Rect b) => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin),
            Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

        private (string nome, float cima, float baixo, float meiaLargura) Faixa(string nome)
        {
            Transform t = objeto.transform.Find("Interface/Area segura/Conteudo dinamico/" + nome);
            Assert.IsNotNull(t, "não achei " + nome);
            var r = (RectTransform)t;
            Assert.AreEqual(new Vector2(0.5f, 1f), r.anchorMin, nome + ": âncora fora do topo central");
            float y = r.anchoredPosition.y;
            float h = r.sizeDelta.y;
            return (nome, y + h * 0.5f, y - h * 0.5f, r.sizeDelta.x * 0.5f);
        }
    }
}
