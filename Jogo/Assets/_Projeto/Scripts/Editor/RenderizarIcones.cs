using System;
using System.Collections.Generic;
using System.IO;
using Jogo.Itens;
using Jogo.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// A7d: ícones da mochila renderizados a partir dos modelos KayKit, no estilo dos ícones aprovados do P6
    /// (UI/Icones): PNG de 512 px, silhueta BRANCA sobre fundo transparente, com linhas internas recortadas
    /// entre as partes de cor diferente (cabo, lâmina, aros...). A HUD pinta o branco com a cor do tema.
    ///
    /// Como funciona: o modelo é fotografado de lado por uma câmera ortográfica em 1024 px numa cena temporária
    /// (duas passadas sem luz: uma com uma cor por peça, para a silhueta, e outra com a textura de paleta, para
    /// as regiões de cor). Depois, na CPU: bordas entre regiões viram linhas de ~10 px, a silhueta engrossa um
    /// pouco (partes finas legíveis em 56 px), ilhas minúsculas somem e a imagem é reduzida para 512 px.
    ///
    /// Precisa de placa de vídeo:
    ///   ferramentas\rodar-no-unity.ps1 -Metodo Jogo.Ferramentas.RenderizarIcones.Gerar -ComGraficos
    /// Grava UI/Icones/Itens/ic_&lt;id&gt;.png, importa como os outros ícones (Sprite 128 px), põe no TemaUI
    /// (a HUD acha pelo nome "ic_&lt;id&gt;"), liga em ItemDefinicao.icone e remonta o AtlasUI.
    /// </summary>
    public static class RenderizarIcones
    {
        public const string PastaIcones = MontarAtlasUI.PastaIcones + "/Itens";
        public const int LadoSaida = 512;
        private const int Superamostra = 2;
        public const int LadoRender = LadoSaida * Superamostra;
        /// <summary>Margem dos ícones aprovados: ~22 px de 512 (a silhueta engrossada é somada a ela).</summary>
        private const float MargemFracao = 0.045f;
        private const float LimiarCor = 0.12f;
        private const float AreaMinimaIlha = 0.0004f;
        private const string PastaItens = "Assets/_Projeto/Resources/Itens";
        private const string Marca = "[RenderizarIcones]";

        /// <summary>Um ícone: modelo, ângulo de vista e espessuras (em px na imagem de 1024).</summary>
        public sealed class Icone
        {
            public readonly string Id;
            public readonly PacoteKayKit Pacote;
            public readonly string Modelo;
            /// <summary>Giro do modelo (Quaternion.Euler) diante da câmera, que olha para +Z.</summary>
            public readonly Vector3 Vista;
            /// <summary>Giro no plano da imagem, em graus (−45 = ferramenta na diagonal, cabeça no alto à direita).</summary>
            public readonly float Giro2D;
            public readonly float Engrossar;
            public readonly float RaioLinha;
            /// <summary>Regiões de cor mais finas que isto (px) não geram linha: apaga rabiscos da textura (mapas).</summary>
            public readonly float RegiaoFina;

            public Icone(string id, PacoteKayKit pacote, string modelo, Vector3 vista, float giro2D,
                float engrossar = 8f, float raioLinha = 10f, float regiaoFina = 0f)
            {
                Id = id; Pacote = pacote; Modelo = modelo; Vista = vista; Giro2D = giro2D;
                Engrossar = engrossar; RaioLinha = raioLinha; RegiaoFina = regiaoFina;
            }

            /// <summary>Ícone de algo que não é asset de item (peças e itens criados por código): fica só no TemaUI.</summary>
            public bool SoTema { get; private set; }
            /// <summary>Modelo fora dos pacotes (as peças da construção); null = usa Pacote e Modelo.</summary>
            public string Caminho { get; private set; }
            public string Origem => Caminho ?? Pacote + "/" + Modelo;

            public Icone NoTema() { SoTema = true; return this; }

            /// <summary>Peça da construção, vista de 3/4. Os veios da madeira são finos demais e não viram linha.</summary>
            public static Icone DaConstrucao(string tipo) =>
                new Icone(tipo, PacoteKayKit.Dungeon, tipo, new Vector3(-18f, 148f, 0f), 0f, 6f, 8f, 16f)
                {
                    SoTema = true,
                    Caminho = "Assets/_Projeto/Resources/Modelos/Construcao/" + tipo + ".prefab",
                };

            /// <summary>Decoração livre (V1-02), vista de 3/4. O prefab vem do MontarDecoracoes.</summary>
            public static Icone DaDecoracao(string id) =>
                new Icone(id, PacoteKayKit.Dungeon, id, new Vector3(-18f, 148f, 0f), 0f)
                {
                    SoTema = true,
                    Caminho = "Assets/_Projeto/Resources/Modelos/Decoracoes/" + id + ".prefab",
                };

            public GameObject Carregar() => Caminho == null
                ? ImportarPacotesKayKit.CarregarFbx(Pacote, Modelo)
                : AssetDatabase.LoadAssetAtPath<GameObject>(Caminho)
                  ?? throw new FileNotFoundException($"{Marca} Falta {Caminho}: rode MontarConstrucao3D.Montar.");
        }

        /// <summary>
        /// Só onde o ícone atual era pior que o modelo (render colorido do Blender, que a mochila escurecia, ou a
        /// forma genérica de tábua/copo). Gancho, lança, corda, tábua etc. mantêm os ícones aprovados do P6.
        /// Ângulos conferidos num protótipo fora do Unity com os mesmos passos (relatório do A7d).
        /// </summary>
        public static readonly Icone[] Icones =
        {
            new Icone("espada_sucata", PacoteKayKit.Adventurers, "sword_1handed", Vector3.zero, -45f),
            new Icone("arco", PacoteKayKit.FantasyWeapons, "bow_A_withString", new Vector3(-90f, 0f, 0f), -45f, engrossar: 12f),
            new Icone("besta", PacoteKayKit.Adventurers, "crossbow_1handed", new Vector3(-70f, 0f, 0f), -45f),
            new Icone("flecha", PacoteKayKit.FantasyWeapons, "arrow_A", new Vector3(0f, 90f, 0f), 45f, engrossar: 12f),
            new Icone("virote", PacoteKayKit.Adventurers, "arrow_crossbow", new Vector3(0f, 90f, 0f), 45f, engrossar: 12f),
            new Icone("pa", PacoteKayKit.RPGTools, "shovel", Vector3.zero, 135f),
            new Icone("copo", PacoteKayKit.Adventurers, "mug_empty", new Vector3(20f, 150f, 0f), 0f),
            new Icone("copo_agua", PacoteKayKit.Adventurers, "mug_full", new Vector3(20f, 150f, 0f), 0f),
            // Livro aberto: lê como "diário" muito melhor que a capa fechada vista de frente.
            new Icone("diario_capitao", PacoteKayKit.RPGTools, "journal_open", new Vector3(50f, 0f, 0f), 0f),
            new Icone("pedaco_mapa_a", PacoteKayKit.RPGTools, "map", new Vector3(-60f, 0f, 0f), 0f, regiaoFina: 5f),
            new Icone("pedaco_mapa_b", PacoteKayKit.RPGTools, "map_rolled", new Vector3(0f, 90f, 0f), 45f),
            new Icone("pedaco_mapa_c", PacoteKayKit.RPGTools, "map_empty", new Vector3(-50f, 0f, 0f), -30f, regiaoFina: 5f),
            // A tocha não tinha ícone próprio (aparecia como grelha no botão e como tábua na barra).
            new Icone("tocha", PacoteKayKit.RPGTools, "torch", new Vector3(0f, 0f, 0f), -38f),
            // Fase 1: baús, tinta e peças da construção. A "parede" baixa antiga virou meia_parede.
            new Icone("bau_pequeno", PacoteKayKit.Dungeon, "chest", new Vector3(-18f, 150f, 0f), 0f).NoTema(),
            new Icone("bau_grande", PacoteKayKit.Dungeon, "trunk_large_A", new Vector3(-18f, 150f, 0f), 0f).NoTema(),
            new Icone("tinta", PacoteKayKit.RPGTools, "bucket_metal", new Vector3(-20f, 0f, 0f), 0f).NoTema(),
            Icone.DaConstrucao("pilar"), Icone.DaConstrucao("piso"), Icone.DaConstrucao("parede"),
            Icone.DaConstrucao("meia_parede"), Icone.DaConstrucao("janela"), Icone.DaConstrucao("porta"),
            Icone.DaConstrucao("cerca"), Icone.DaConstrucao("escada"), Icone.DaConstrucao("escada_mao"),
            Icone.DaConstrucao("telhado"), Icone.DaConstrucao("telhado_inclinado"),
            Icone.DaDecoracao("deco_barril"), Icone.DaDecoracao("deco_caixote"), Icone.DaDecoracao("deco_caixotes"),
            Icone.DaDecoracao("deco_mesa"), Icone.DaDecoracao("deco_mesa_grande"), Icone.DaDecoracao("deco_cadeira"),
            Icone.DaDecoracao("deco_banco"), Icone.DaDecoracao("deco_estante"), Icone.DaDecoracao("deco_velas"),
            Icone.DaDecoracao("deco_garrafas"), Icone.DaDecoracao("deco_lanterna"), Icone.DaDecoracao("deco_banco_longo"),
        };

        public static string CaminhoIcone(string id) => PastaIcones + "/ic_" + id + ".png";

        [MenuItem("Jogo/KayKit/Renderizar ícones dos itens (A7d)", priority = 62)]
        public static void Gerar()
        {
            if (Application.isPlaying) throw new InvalidOperationException($"{Marca} Saia do Play antes de renderizar.");
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException($"{Marca} Sem placa de vídeo: rode o rodar-no-unity.ps1 com -ComGraficos.");
            ImportarPacotesKayKit.GarantirImportados();
            Shader semLuz = Shader.Find("Universal Render Pipeline/Unlit")
                ?? throw new InvalidOperationException($"{Marca} Shader Universal Render Pipeline/Unlit ausente.");
            Directory.CreateDirectory(ImportarPacotesKayKit.Absoluto(PastaIcones));

            var gerados = new List<string>();
            var criados = new List<Object>();
            bool assincrono = ShaderUtil.allowAsyncCompilation;
            // Sem isto, a primeira variante do shader sai com o substituto ciano do editor.
            ShaderUtil.allowAsyncCompilation = false;
            // Em batchmode o editor abre com uma cena sem nome, e o Unity recusa criar cena aditiva nesse caso
            // ("Cannot create a new scene additively with an untitled scene unsaved"): aí a cena vazia é trocada.
            Scene anterior = SceneManager.GetActiveScene();
            bool semNome = string.IsNullOrEmpty(anterior.path);
            if (semNome && anterior.isDirty)
                throw new InvalidOperationException($"{Marca} Salve ou descarte a cena sem nome antes de renderizar os ícones.");
            Scene temporaria = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, semNome ? NewSceneMode.Single : NewSceneMode.Additive);
            RenderTexture ativaAntes = RenderTexture.active;
            RenderTexture alvo = null;
            Texture2D leitura = null;
            GameObject objetoCamera = null;
            try
            {
                SceneManager.SetActiveScene(temporaria);
                RenderSettings.fog = false;
                RenderSettings.skybox = null;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = Color.white;

                objetoCamera = new GameObject("Câmera dos ícones");
                Camera camera = objetoCamera.AddComponent<Camera>();
                camera.enabled = false;
                camera.cameraType = CameraType.Game;
                camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(temporaria);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                camera.orthographic = true;
                camera.aspect = 1f;
                camera.allowHDR = false;
                camera.allowMSAA = false;
                var dadosUrp = camera.GetUniversalAdditionalCameraData();
                dadosUrp.renderPostProcessing = false;
                dadosUrp.antialiasing = AntialiasingMode.None;
                dadosUrp.renderShadows = false;

                alvo = new RenderTexture(LadoRender, LadoRender, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                { antiAliasing = 1 };
                alvo.Create();
                camera.targetTexture = alvo;
                leitura = new Texture2D(LadoRender, LadoRender, TextureFormat.RGBA32, false);

                var porTextura = new Dictionary<Texture, Material>();
                foreach (Icone icone in Icones)
                {
                    byte[] png = RenderizarUm(icone, camera, alvo, leitura, semLuz, porTextura, criados);
                    string caminho = CaminhoIcone(icone.Id);
                    File.WriteAllBytes(ImportarPacotesKayKit.Absoluto(caminho), png);
                    gerados.Add(icone.Id);
                    Debug.Log($"{Marca} {caminho} ← {icone.Origem} (cobertura {ultimaCobertura:P0}, recortado {ultimoRecorte:P0})");
                }
                camera.targetTexture = null;
            }
            finally
            {
                RenderTexture.active = ativaAntes;
                if (alvo != null) { alvo.Release(); Object.DestroyImmediate(alvo); }
                if (leitura != null) Object.DestroyImmediate(leitura);
                foreach (Object objeto in criados) if (objeto != null) Object.DestroyImmediate(objeto);
                if (objetoCamera != null) Object.DestroyImmediate(objetoCamera);
                if (!semNome)
                {
                    EditorSceneManager.CloseScene(temporaria, true);
                    if (anterior.IsValid() && anterior.isLoaded) SceneManager.SetActiveScene(anterior);
                }
                ShaderUtil.allowAsyncCompilation = assincrono;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            MontarAtlasUI.GarantirImportacaoIcones();
            LigarIcones(gerados);
            AssetDatabase.SaveAssets();
            MontarAtlasUI.Montar();
            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} {gerados.Count} ícones em {PastaIcones}, ligados ao TemaUI e aos itens; AtlasUI remontado.");
        }

        private static byte[] RenderizarUm(Icone icone, Camera camera, RenderTexture alvo, Texture2D leitura, Shader semLuz,
            Dictionary<Texture, Material> porTextura, List<Object> criados)
        {
            GameObject fbx = icone.Carregar();
            GameObject instancia = Object.Instantiate(fbx);
            try
            {
                foreach (Animator animador in instancia.GetComponentsInChildren<Animator>(true)) animador.enabled = false;
                instancia.transform.SetPositionAndRotation(Vector3.zero,
                    Quaternion.AngleAxis(icone.Giro2D, Vector3.forward) * Quaternion.Euler(icone.Vista));
                var desenhos = new List<Renderer>();
                foreach (Renderer desenho in instancia.GetComponentsInChildren<Renderer>(true))
                    if (desenho is MeshRenderer || desenho is SkinnedMeshRenderer) desenhos.Add(desenho);
                if (desenhos.Count == 0) throw new InvalidOperationException($"{Marca} Modelo sem malha: {icone.Origem}");

                var materiaisCor = new Material[desenhos.Count][];
                var materiaisParte = new Material[desenhos.Count][];
                Bounds limites = desenhos[0].bounds;
                for (int k = 0; k < desenhos.Count; k++)
                {
                    limites.Encapsulate(desenhos[k].bounds);
                    Material[] originais = desenhos[k].sharedMaterials;
                    int slots = Mathf.Max(1, originais.Length);
                    materiaisCor[k] = new Material[slots];
                    materiaisParte[k] = new Material[slots];
                    Material parte = CriarSemLuz(semLuz, null, CorDaParte(k), criados);
                    for (int s = 0; s < slots; s++)
                    {
                        materiaisCor[k][s] = MaterialDeCor(s < originais.Length ? originais[s] : null, semLuz, porTextura, criados);
                        materiaisParte[k][s] = parte;
                    }
                }

                // 1) Enquadramento provisório pelos limites; 2) enquadramento exato pela silhueta renderizada.
                Vector2 centro = limites.center;
                float meia = Mathf.Max(limites.extents.x, limites.extents.y) * 1.05f + 1e-3f;
                Aplicar(desenhos, materiaisParte);
                PosicionarCamera(camera, limites, centro, meia);
                Color32[] previa = Renderizar(camera, alvo, leitura);
                if (!CaixaDaSilhueta(previa, LadoRender, out RectInt caixa))
                    throw new InvalidOperationException($"{Marca} Nada apareceu na câmera para {icone.Id} (shader ou camada?).");
                float pixel = 2f * meia / LadoRender;
                float xMin = centro.x - meia + caixa.xMin * pixel, xMax = centro.x - meia + caixa.xMax * pixel;
                float yMin = centro.y - meia + caixa.yMin * pixel, yMax = centro.y - meia + caixa.yMax * pixel;
                float margem = MargemFracao + icone.Engrossar / LadoRender;
                centro = new Vector2((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f);
                meia = Mathf.Max(xMax - xMin, yMax - yMin) * 0.5f / (1f - 2f * margem);
                PosicionarCamera(camera, limites, centro, meia);
                Color32[] partes = Renderizar(camera, alvo, leitura);
                Aplicar(desenhos, materiaisCor);
                Color32[] cores = Renderizar(camera, alvo, leitura);

                int n = LadoRender * LadoRender;
                var cobertura = new bool[n];
                var parteDoPixel = new int[n];
                for (int i = 0; i < n; i++)
                {
                    Color32 c = partes[i];
                    cobertura[i] = c.r + c.g + c.b > 96;
                    parteDoPixel[i] = cobertura[i] ? ((c.r >> 5) << 6) | ((c.g >> 5) << 3) | (c.b >> 5) : -1;
                }
                byte[] alfa = Glifo(cores, parteDoPixel, cobertura, LadoRender, icone.RaioLinha, icone.Engrossar,
                    LimiarCor, icone.RegiaoFina, AreaMinimaIlha, LadoSaida);
                MedirGlifo(alfa, cobertura);
                return CodificarPng(alfa, LadoSaida);
            }
            finally
            {
                Object.DestroyImmediate(instancia);
            }
        }

        // Medidas do último ícone: quanto da imagem ele cobre e quanto da silhueta virou linha recortada. Cobertura
        // muito baixa quer dizer ícone vazio; recorte muito alto, rabisco (os veios da madeira viraram linha).
        private static float ultimaCobertura, ultimoRecorte;

        private static void MedirGlifo(byte[] alfa, bool[] cobertura)
        {
            float cheio = 0f, silhueta = 0f;
            foreach (byte a in alfa) cheio += a / 255f;
            foreach (bool c in cobertura) if (c) silhueta++;
            ultimaCobertura = cheio / alfa.Length;
            float fracaoSilhueta = silhueta / cobertura.Length;
            ultimoRecorte = fracaoSilhueta > 0f ? Mathf.Clamp01(1f - ultimaCobertura / fracaoSilhueta) : 1f;
        }

        private static void PosicionarCamera(Camera camera, Bounds limites, Vector2 centro, float meia)
        {
            camera.orthographicSize = meia;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = limites.size.z + 10f;
            camera.transform.SetPositionAndRotation(new Vector3(centro.x, centro.y, limites.min.z - 5f), Quaternion.identity);
        }

        private static Color32[] Renderizar(Camera camera, RenderTexture alvo, Texture2D leitura)
        {
            var pedido = new RenderPipeline.StandardRequest { destination = alvo };
            // Dois quadros, como nas pranchas: o primeiro pode sair incompleto.
            for (int quadro = 0; quadro < 2; quadro++)
            {
                if (RenderPipeline.SupportsRenderRequest(camera, pedido)) RenderPipeline.SubmitRenderRequest(camera, pedido);
                else camera.Render();
            }
            RenderTexture.active = alvo;
            leitura.ReadPixels(new Rect(0, 0, alvo.width, alvo.height), 0, 0);
            leitura.Apply(false);
            return leitura.GetPixels32();
        }

        private static void Aplicar(List<Renderer> desenhos, Material[][] materiais)
        {
            for (int k = 0; k < desenhos.Count; k++) desenhos[k].sharedMaterials = materiais[k];
        }

        private static Color CorDaParte(int k) => Color.HSVToRGB(Mathf.Repeat(0.1f + k * 0.618034f, 1f), 0.85f, 1f);

        private static Material MaterialDeCor(Material original, Shader semLuz, Dictionary<Texture, Material> porTextura,
            List<Object> criados)
        {
            Texture textura = null;
            if (original != null)
                textura = original.HasProperty("_BaseMap") ? original.GetTexture("_BaseMap") : original.mainTexture;
            if (textura == null) return CriarSemLuz(semLuz, null, Color.white, criados);
            if (porTextura.TryGetValue(textura, out Material pronto)) return pronto;
            Material material = CriarSemLuz(semLuz, textura, Color.white, criados);
            if (original.HasProperty("_BaseMap"))
            {
                material.SetTextureScale("_BaseMap", original.GetTextureScale("_BaseMap"));
                material.SetTextureOffset("_BaseMap", original.GetTextureOffset("_BaseMap"));
            }
            porTextura.Add(textura, material);
            return material;
        }

        private static Material CriarSemLuz(Shader semLuz, Texture textura, Color cor, List<Object> criados)
        {
            var material = new Material(semLuz) { hideFlags = HideFlags.HideAndDontSave };
            if (textura != null) material.SetTexture("_BaseMap", textura);
            material.SetColor("_BaseColor", cor);
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull", (float)CullMode.Off);
            criados.Add(material);
            return material;
        }

        private static bool CaixaDaSilhueta(Color32[] pixels, int lado, out RectInt caixa)
        {
            int x0 = lado, y0 = lado, x1 = -1, y1 = -1;
            for (int y = 0; y < lado; y++)
                for (int x = 0; x < lado; x++)
                {
                    Color32 c = pixels[y * lado + x];
                    if (c.r + c.g + c.b <= 96) continue;
                    if (x < x0) x0 = x;
                    if (x > x1) x1 = x;
                    if (y < y0) y0 = y;
                    if (y > y1) y1 = y;
                }
            caixa = x1 < 0 ? default : new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
            return x1 >= 0;
        }

        // ---------- Pós-processamento (puro, testado em ItensMaoTestes) ----------

        /// <summary>
        /// Transforma a foto em silhueta no estilo dos ícones aprovados e devolve o alfa em <paramref name="ladoSaida"/>².
        /// Entradas em <paramref name="lado"/>² pixels: cor sem luz, peça de cada pixel (-1 = fundo) e cobertura.
        /// Linha = pixels a até <paramref name="raioLinha"/> px de uma borda entre cores (diferença &gt; limiar) ou peças;
        /// silhueta = cobertura engrossada em <paramref name="engrossar"/> px; ilhas menores que a fração dada somem.
        /// </summary>
        public static byte[] Glifo(Color32[] cor, int[] parte, bool[] cobertura, int lado, float raioLinha, float engrossar,
            float limiarCor, float regiaoFina, float areaMinimaIlha, int ladoSaida)
        {
            int n = lado * lado;
            if (cor.Length != n || parte.Length != n || cobertura.Length != n)
                throw new ArgumentException("Os três mapas precisam ter lado² pixels.");
            if (ladoSaida <= 0 || lado % ladoSaida != 0) throw new ArgumentException("O lado precisa ser múltiplo do lado de saída.");
            bool[] grossa = regiaoFina > 0f ? RegioesGrossas(cor, parte, cobertura, lado, regiaoFina) : null;
            int limiar = Mathf.RoundToInt(Mathf.Clamp01(limiarCor) * 255f);
            var borda = new bool[n];
            for (int y = 0; y < lado; y++)
                for (int x = 0; x < lado; x++)
                {
                    int i = y * lado + x;
                    if (!cobertura[i] || (grossa != null && !grossa[i])) continue;
                    if (x + 1 < lado && Separa(i, i + 1, cor, parte, cobertura, grossa, limiar)) borda[i] = true;
                    if (y + 1 < lado && Separa(i, i + lado, cor, parte, cobertura, grossa, limiar)) borda[i] = true;
                }
            float[] ateBorda = Chanfro(borda, lado);
            float[] ateForma = Chanfro(cobertura, lado);
            var final = new bool[n];
            for (int i = 0; i < n; i++) final[i] = ateForma[i] <= engrossar && ateBorda[i] > raioLinha;
            RemoverIlhas(final, lado, Mathf.RoundToInt(areaMinimaIlha * n));

            int fator = lado / ladoSaida;
            var alfa = new byte[ladoSaida * ladoSaida];
            float porPixel = 255f / (fator * fator);
            for (int oy = 0; oy < ladoSaida; oy++)
                for (int ox = 0; ox < ladoSaida; ox++)
                {
                    int soma = 0;
                    for (int dy = 0; dy < fator; dy++)
                    {
                        int linha = (oy * fator + dy) * lado + ox * fator;
                        for (int dx = 0; dx < fator; dx++) if (final[linha + dx]) soma++;
                    }
                    alfa[oy * ladoSaida + ox] = (byte)Mathf.RoundToInt(soma * porPixel);
                }
            return alfa;
        }

        private static bool Separa(int i, int j, Color32[] cor, int[] parte, bool[] cobertura, bool[] grossa, int limiar)
        {
            if (!cobertura[j] || (grossa != null && !grossa[j])) return false;
            if (parte[i] != parte[j]) return true;
            Color32 a = cor[i], b = cor[j];
            int diferenca = Math.Max(Math.Abs(a.r - b.r), Math.Max(Math.Abs(a.g - b.g), Math.Abs(a.b - b.b)));
            return diferenca > limiar;
        }

        /// <summary>Regiões de cor (quantizada) com espessura ≥ <paramref name="minimo"/> px; as finas não geram linha.</summary>
        private static bool[] RegioesGrossas(Color32[] cor, int[] parte, bool[] cobertura, int lado, float minimo)
        {
            int n = lado * lado;
            var rotulo = new int[n];
            for (int i = 0; i < n; i++) rotulo[i] = -1;
            var pilha = new int[n];
            int total = 0;
            for (int inicio = 0; inicio < n; inicio++)
            {
                if (!cobertura[inicio] || rotulo[inicio] >= 0) continue;
                int chave = Chave(cor[inicio], parte[inicio]);
                int topo = 0;
                pilha[topo++] = inicio;
                rotulo[inicio] = total;
                while (topo > 0)
                {
                    int i = pilha[--topo];
                    int x = i % lado, y = i / lado;
                    for (int vizinho = 0; vizinho < 4; vizinho++)
                    {
                        int j;
                        if (vizinho == 0) { if (x == 0) continue; j = i - 1; }
                        else if (vizinho == 1) { if (x + 1 >= lado) continue; j = i + 1; }
                        else if (vizinho == 2) { if (y == 0) continue; j = i - lado; }
                        else { if (y + 1 >= lado) continue; j = i + lado; }
                        if (rotulo[j] >= 0 || !cobertura[j] || Chave(cor[j], parte[j]) != chave) continue;
                        rotulo[j] = total;
                        pilha[topo++] = j;
                    }
                }
                total++;
            }
            var fronteira = new bool[n];
            for (int i = 0; i < n; i++)
            {
                if (!cobertura[i]) { fronteira[i] = true; continue; }
                int x = i % lado, y = i / lado, r = rotulo[i];
                fronteira[i] = x == 0 || y == 0 || x + 1 == lado || y + 1 == lado
                    || rotulo[i - 1] != r || rotulo[i + 1] != r || rotulo[i - lado] != r || rotulo[i + lado] != r;
            }
            float[] distancia = Chanfro(fronteira, lado);
            var espessura = new float[total];
            for (int i = 0; i < n; i++)
                if (cobertura[i] && distancia[i] > espessura[rotulo[i]]) espessura[rotulo[i]] = distancia[i];
            var grossa = new bool[n];
            for (int i = 0; i < n; i++) grossa[i] = cobertura[i] && espessura[rotulo[i]] >= minimo;
            return grossa;
        }

        private static int Chave(Color32 c, int parte) => ((c.r >> 4) << 8 | (c.g >> 4) << 4 | (c.b >> 4)) * 1024 + (parte & 1023);

        /// <summary>Distância (px) até o pixel marcado mais próximo: chanfro de duas passadas (pesos 1 e √2).</summary>
        public static float[] Chanfro(bool[] alvo, int lado)
        {
            const float Infinito = 1e9f, Reto = 1f, Diagonal = 1.4142135f;
            var d = new float[alvo.Length];
            for (int i = 0; i < d.Length; i++) d[i] = alvo[i] ? 0f : Infinito;
            for (int y = 0; y < lado; y++)
                for (int x = 0; x < lado; x++)
                {
                    int i = y * lado + x;
                    float v = d[i];
                    if (x > 0) v = Math.Min(v, d[i - 1] + Reto);
                    if (y > 0)
                    {
                        v = Math.Min(v, d[i - lado] + Reto);
                        if (x > 0) v = Math.Min(v, d[i - lado - 1] + Diagonal);
                        if (x + 1 < lado) v = Math.Min(v, d[i - lado + 1] + Diagonal);
                    }
                    d[i] = v;
                }
            for (int y = lado - 1; y >= 0; y--)
                for (int x = lado - 1; x >= 0; x--)
                {
                    int i = y * lado + x;
                    float v = d[i];
                    if (x + 1 < lado) v = Math.Min(v, d[i + 1] + Reto);
                    if (y + 1 < lado)
                    {
                        v = Math.Min(v, d[i + lado] + Reto);
                        if (x + 1 < lado) v = Math.Min(v, d[i + lado + 1] + Diagonal);
                        if (x > 0) v = Math.Min(v, d[i + lado - 1] + Diagonal);
                    }
                    d[i] = v;
                }
            return d;
        }

        /// <summary>Apaga pedaços soltos menores que <paramref name="areaMinima"/> px (sobras de linha cruzando linha).</summary>
        private static void RemoverIlhas(bool[] mascara, int lado, int areaMinima)
        {
            if (areaMinima <= 1) return;
            int n = lado * lado;
            var visto = new bool[n];
            var pilha = new int[n];
            var membros = new List<int>();
            for (int inicio = 0; inicio < n; inicio++)
            {
                if (!mascara[inicio] || visto[inicio]) continue;
                membros.Clear();
                int topo = 0;
                pilha[topo++] = inicio;
                visto[inicio] = true;
                while (topo > 0)
                {
                    int i = pilha[--topo];
                    membros.Add(i);
                    int x = i % lado, y = i / lado;
                    if (x > 0 && mascara[i - 1] && !visto[i - 1]) { visto[i - 1] = true; pilha[topo++] = i - 1; }
                    if (x + 1 < lado && mascara[i + 1] && !visto[i + 1]) { visto[i + 1] = true; pilha[topo++] = i + 1; }
                    if (y > 0 && mascara[i - lado] && !visto[i - lado]) { visto[i - lado] = true; pilha[topo++] = i - lado; }
                    if (y + 1 < lado && mascara[i + lado] && !visto[i + lado]) { visto[i + lado] = true; pilha[topo++] = i + lado; }
                }
                if (membros.Count < areaMinima)
                    foreach (int i in membros) mascara[i] = false;
            }
        }

        private static byte[] CodificarPng(byte[] alfa, int lado)
        {
            var textura = new Texture2D(lado, lado, TextureFormat.RGBA32, false);
            try
            {
                var pixels = new Color32[lado * lado];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, alfa[i]);
                textura.SetPixels32(pixels);
                textura.Apply(false);
                return textura.EncodeToPNG();
            }
            finally { Object.DestroyImmediate(textura); }
        }

        /// <summary>A HUD acha o ícone pelo nome no TemaUI ("ic_&lt;id&gt;"); o item guarda o mesmo sprite.</summary>
        private static void LigarIcones(List<string> ids)
        {
            var tema = AssetDatabase.LoadAssetAtPath<TemaUI>(MontarTemaUI.CaminhoTema)
                ?? throw new InvalidOperationException($"{Marca} Falta {MontarTemaUI.CaminhoTema}: rode MontarTemaUI.");
            var lista = new List<Sprite>(tema.icones ?? Array.Empty<Sprite>());
            foreach (string id in ids)
            {
                string caminho = CaminhoIcone(id);
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(caminho)
                    ?? throw new InvalidOperationException($"{Marca} O PNG não virou Sprite: {caminho}");
                lista.RemoveAll(s => s == null || s.name == sprite.name);
                lista.Add(sprite);
                if (Array.Find(Icones, i => i.Id == id).SoTema) continue; // sem asset de item para ligar
                var item = AssetDatabase.LoadAssetAtPath<ItemDefinicao>(PastaItens + "/" + id + ".asset");
                if (item == null) { Debug.LogWarning($"{Marca} Item {id} não existe; ícone só no tema."); continue; }
                item.icone = sprite;
                EditorUtility.SetDirty(item);
            }
            lista.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            tema.icones = lista.ToArray();
            EditorUtility.SetDirty(tema);
        }
    }
}
