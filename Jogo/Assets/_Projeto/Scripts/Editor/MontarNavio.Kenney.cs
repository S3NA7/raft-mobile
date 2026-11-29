using System;
using System.Collections.Generic;
using System.IO;
using Jogo.Mundo;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// M1-02 + A4 + A7 — Peças do Kenney Pirate Kit (CC0) e props KayKit (HalloweenBits + MedievalHexagon)
    /// integrados aos Navios Piratas Tier 1 e Tier 2:
    /// - Copia somente os FBX necessários de <c>Arte/Fontes/Pacotes/kenney_pirate-kit/Models/FBX format/</c>
    ///   para <c>Assets/_Projeto/Modelos/Navio/Kenney/</c>;
    /// - Assa os cascos curvos reais do Kenney (<c>ship-small</c> no T1 e <c>ship-pirate-medium</c> no T2),
    ///   removendo mastros/gáveas embutidos por componentes conectados, adicionando sobre-amurada com
    ///   portinholas reais de canhão e separando o convés + tombadilho para receber a madeira pintada da
    ///   jangada (<c>Assets/_Projeto/Materiais/MadeiraJangada.mat</c>) com tábuas longitudinais e tangentes;
    /// - Assa velas (clara/remendada no T1; escuras com caveira 3D no T2; rasgadas sólidas), baú articulado
    ///   e enxárcias em <c>Assets/_Projeto/Modelos/Navio/KenneyAssados/</c>;
    /// - Decora o convés (A7) com caveiras, ossos, lanternas sem luz real, barris, caixotes e (no T2)
    ///   1 caixão decorado via <see cref="ImportarPacotesKayKit"/> usando <c>KayKit_Pirata.mat</c>.
    /// </summary>
    public static partial class MontarNavio
    {
        private const string PastaKenneyNavio = PastaModelos + "Kenney/";
        private const string PastaKenneyAssados = PastaModelos + "KenneyAssados/";
        private const string CaminhoTexturaKenneyExistente = Raiz + "/Modelos/Kenney/pirate-kit/Textures/colormap.png";
        private const string CaminhoTexturaKenneyLocal = PastaKenneyNavio + "Textures/colormap.png";
        private const string CaminhoMatMadeiraJangada = Raiz + "/Materiais/MadeiraJangada.mat";

        // Lista fechada de FBX do Kenney Pirate Kit 2.1 (CC0) usados nos navios T1 e T2.
        private static readonly string[] ModelosKenneyNavio =
        {
            "cannon-mobile",
            "cannon",
            "cannon-ball",
            "chest",
            "barrel",
            "crate",
            "crate-bottles",
            "bottle-large",
            "mast",
            "platform-planks",
            "flag-pirate",
            "flag-pirate-pennant",
            "flag-pennant",
            "boat-row-small",
            "ship-small",
            "ship-pirate-medium",
            "ship-pirate-large",
        };

        // Coordenadas UV verificadas no colormap.png do Kenney Pirate Kit (8 colunas × 4 linhas; v=0 na base).
        private static readonly Vector2 UvLonaClara = new Vector2(0.5625f, 0.125f);        // branco/creme claro
        private static readonly Vector2 UvLonaRemendoBege = new Vector2(0.0625f, 0.35f);   // creme-bege quente
        private static readonly Vector2 UvLonaRemendoAreia = new Vector2(0.9375f, 0.125f); // bege areia / lona gasta
        private static readonly Vector2 UvLonaRemendoVerm = new Vector2(0.5625f, 0.35f);   // vermelho pirata desbotado
        private static readonly Vector2 UvLonaEscura = new Vector2(0.3125f, 0.125f);       // cinza-chumbo pirata
        private static readonly Vector2 UvLonaChamusco = new Vector2(0.0625f, 0.125f);     // preto/chumbo escuro
        private static readonly Vector2 UvMadeiraVerga = new Vector2(0.8125f, 0.125f);     // madeira marrom quente (mogno)
        private static readonly Vector2 UvMadeiraClara = new Vector2(0.6875f, 0.125f);     // madeira caramelo clara (T1)
        private static readonly Vector2 UvMadeiraEscura = new Vector2(0.84375f, 0.08f);    // madeira mogno escura (T2)
        private static readonly Vector2 UvCorda = new Vector2(0.9375f, 0.175f);            // corda/corrimão bege
        private static readonly Vector2 UvFerro = new Vector2(0.09375f, 0.125f);           // ferro/grafite escuro
        private static readonly Vector2 UvLatao = new Vector2(0.3125f, 0.35f);             // latão/dourado quente

        // 4 faixas horizontais de tábuas de MadeiraCor.png (wrapU = Repeat, wrapV = Clamp).
        private static readonly (float v0, float v1)[] FaixasMadeiraJangada =
        {
            (0.015f, 0.235f),
            (0.265f, 0.485f),
            (0.515f, 0.735f),
            (0.765f, 0.985f),
        };

        // Medidas geométricas dos cascos Kenney assados (em metros no espaço do prefab do navio).
        private const float EscalaXT1 = 1.25f;
        private const float EscalaZT1 = 1.45f;
        private const float EscalaXT2 = 1.38f;
        private const float EscalaZT2 = 1.58f;
        private const float EscalaYAbaixoConves = 1.25f;
        private const float EscalaYAcimaConves = 1.00f;
        private const float YConvesKenneyOrig = 2.10f;
        private const float YTombKenneyOrig = 3.50f;
        private const float ZEmbarqueKenneyOrig = -0.55f;
        private const float YConvesNavio = 1.60f;
        private const float YTombadilhoNavio = 3.00f;

        private struct MalhasKenneyNavio
        {
            public Mesh CascoT1;
            public Mesh ConvesMadeiraT1;
            public Mesh CascoT2;
            public Mesh ConvesMadeiraT2;
            public Mesh VelaT1ClaraRemendada;
            public Mesh VelaT1Rasgada;
            public Mesh VelaT2PrincipalCaveira;
            public Mesh VelaT2ProaEscura;
            public Mesh VelaT2RasgadaPrincipal;
            public Mesh VelaT2RasgadaProa;
            public Mesh BauBase;
            public Mesh BauTampa;
            public Vector3 DobradicaBau;
            public Mesh EnxarciaT1;
            public Mesh EnxarciaT2Principal;
            public Mesh EnxarciaT2Proa;
            public bool InverterZCanhao;
        }

        // ---------- Cópia e importação seletiva dos FBX do Kenney Pirate Kit ----------

        private static void GarantirAtivosKenneyNavio()
        {
            string origemFbx = Path.GetFullPath(Path.Combine(
                Application.dataPath, "../../Arte/Fontes/Pacotes/kenney_pirate-kit/Models/FBX format"));

            if (!Directory.Exists(origemFbx))
            {
                Debug.LogWarning($"{Marca} Pasta fonte do Kenney Pirate Kit não encontrada em {origemFbx}; usando o que já existe no projeto.");
                return;
            }

            GarantirPastaAsset(Raiz + "/Modelos/Navio/Kenney");
            GarantirPastaAsset(Raiz + "/Modelos/Navio/KenneyAssados");

            for (int i = 0; i < ModelosKenneyNavio.Length; i++)
            {
                string nome = ModelosKenneyNavio[i];
                string origem = Path.Combine(origemFbx, nome + ".fbx");
                if (!File.Exists(origem))
                {
                    Debug.LogWarning($"{Marca} FBX Kenney ausente na fonte: {origem}");
                    continue;
                }

                string destinoAsset = PastaKenneyNavio + nome + ".fbx";
                CopiarSeDiferente(origem, destinoAsset);
                ConfigurarImportadorKenneyFbx(destinoAsset);
            }

            // Garante a textura colormap.png (reaproveita a já importada em Modelos/Kenney/pirate-kit/ se existir).
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(CaminhoTexturaKenneyExistente) == null)
            {
                string origemTex = Path.Combine(origemFbx, "Textures/colormap.png");
                if (File.Exists(origemTex))
                {
                    GarantirPastaAsset(Raiz + "/Modelos/Navio/Kenney/Textures");
                    CopiarSeDiferente(origemTex, CaminhoTexturaKenneyLocal);
                    ConfigurarTexturaKenney(CaminhoTexturaKenneyLocal);
                }
            }
        }

        private static void CopiarSeDiferente(string origemAbsoluta, string destinoAsset)
        {
            string destinoAbsoluto = Path.GetFullPath(Path.Combine(Application.dataPath, "..", destinoAsset));
            string pasta = Path.GetDirectoryName(destinoAbsoluto);
            if (!string.IsNullOrEmpty(pasta)) Directory.CreateDirectory(pasta);

            bool precisaCopiar = !File.Exists(destinoAbsoluto)
                || new FileInfo(origemAbsoluta).Length != new FileInfo(destinoAbsoluto).Length;
            if (precisaCopiar)
                File.Copy(origemAbsoluta, destinoAbsoluto, overwrite: true);

            if (precisaCopiar || AssetDatabase.LoadAssetAtPath<Object>(destinoAsset) == null)
            {
                AssetDatabase.ImportAsset(destinoAsset,
                    ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            }
        }

        private static void ConfigurarImportadorKenneyFbx(string caminhoFbx)
        {
            var imp = AssetImporter.GetAtPath(caminhoFbx) as ModelImporter;
            if (imp == null) return;

            bool mudou = !Mathf.Approximately(imp.globalScale, 1f)
                || !imp.useFileScale
                || imp.materialImportMode != ModelImporterMaterialImportMode.None
                || imp.importAnimation
                || imp.animationType != ModelImporterAnimationType.None
                || imp.importCameras
                || imp.importLights
                || imp.addCollider
                || imp.isReadable
                || imp.meshCompression != ModelImporterMeshCompression.Medium;
            if (!mudou) return;

            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
            imp.importAnimation = false;
            imp.animationType = ModelImporterAnimationType.None;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importNormals = ModelImporterNormals.Import;
            imp.addCollider = false;
            imp.isReadable = false;
            imp.meshCompression = ModelImporterMeshCompression.Medium;
            imp.SaveAndReimport();
        }

        private static void ConfigurarTexturaKenney(string caminhoTextura)
        {
            var imp = AssetImporter.GetAtPath(caminhoTextura) as TextureImporter;
            if (imp == null) return;

            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Bilinear;
            imp.mipmapEnabled = true;
            imp.alphaSource = TextureImporterAlphaSource.None;
            imp.textureCompression = TextureImporterCompression.Compressed;
            imp.maxTextureSize = 256;

            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 256;
            android.format = TextureImporterFormat.ASTC_6x6;
            android.textureCompression = TextureImporterCompression.Compressed;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
        }

        private static void GarantirPastaAsset(string caminho)
        {
            if (string.IsNullOrEmpty(caminho) || AssetDatabase.IsValidFolder(caminho)) return;
            int barra = caminho.LastIndexOf('/');
            if (barra <= 0) return;
            GarantirPastaAsset(caminho.Substring(0, barra));
            AssetDatabase.CreateFolder(caminho.Substring(0, barra), caminho.Substring(barra + 1));
        }

        // ---------- Materiais Jogo/Toon unificados (2 materiais por navio) ----------

        private static Shader ObterShaderToon()
        {
            Shader s = Shader.Find("Jogo/Toon") ?? AssetDatabase.LoadAssetAtPath<Shader>(Raiz + "/Shaders/Toon.shader");
            if (s == null) throw new InvalidOperationException($"{Marca} Shader Jogo/Toon não encontrado.");
            return s;
        }

        private static Material ObterMaterialCascoTier1()
        {
            // Clareia e aquece o casco T1 para harmonizar com a madeira caramelo do Kenney Pirate Kit.
            return ObterOuAtualizarMaterialToon(
                PastaMateriais + "NavioCasco_T1.mat",
                "NavioCasco_T1",
                textura: null,
                corBase: new Color(1.34f, 1.21f, 1.06f, 1f),
                corSombra: new Color(0.60f, 0.56f, 0.72f, 1f),
                suavidade: 0.08f,
                bordaForca: 0.14f,
                rimForca: 0.34f);
        }

        private static Material ObterMaterialCascoTier2()
        {
            // Madeira naval mais escura e imponente no Tier 2, mantendo boa leitura dos atiradores e do convés.
            return ObterOuAtualizarMaterialToon(
                PastaMateriais + "NavioCasco_T2.mat",
                "NavioCasco_T2",
                textura: null,
                corBase: new Color(1.16f, 1.08f, 1.02f, 1f),
                corSombra: new Color(0.50f, 0.50f, 0.68f, 1f),
                suavidade: 0.10f,
                bordaForca: 0.16f,
                rimForca: 0.38f);
        }

        private static Material ObterMaterialNavioKenney()
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(CaminhoTexturaKenneyExistente)
                ?? AssetDatabase.LoadAssetAtPath<Texture2D>(CaminhoTexturaKenneyLocal);
            if (tex == null)
                throw new InvalidOperationException($"{Marca} Textura colormap.png do Kenney Pirate Kit ausente.");

            return ObterOuAtualizarMaterialToon(
                PastaMateriais + "NavioKenney.mat",
                "NavioKenney",
                textura: tex,
                corBase: new Color(0.98f, 0.96f, 0.92f, 1f),
                corSombra: new Color(0.55f, 0.56f, 0.72f, 1f),
                suavidade: 0.09f,
                bordaForca: 0.14f,
                rimForca: 0.34f);
        }

        private static Material ObterMaterialMadeiraConves(Material fallback)
        {
            // A4: o convés usa EXATAMENTE o mesmo material de madeira pintada das fundações da jangada.
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatMadeiraJangada);
            if (mat != null) return mat;
            Debug.LogWarning($"{Marca} Material de madeira da jangada não encontrado em {CaminhoMatMadeiraJangada}; usando material Kenney de reserva.");
            return fallback;
        }

        private static Material ObterMaterialKayKitPirata(Material fallback)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesCC0.CaminhoMatKayKitPirata);
            if (mat != null) return mat;
            Debug.LogWarning($"{Marca} Material KayKit_Pirata não encontrado em {ImportarPacotesCC0.CaminhoMatKayKitPirata}; usando material Kenney de reserva.");
            return fallback;
        }

        private static Material ObterOuAtualizarMaterialToon(
            string caminho, string nome, Texture2D textura, Color corBase, Color corSombra,
            float suavidade, float bordaForca, float rimForca)
        {
            Shader shader = ObterShaderToon();
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (mat == null)
            {
                mat = new Material(shader) { name = nome };
                AssetDatabase.CreateAsset(mat, caminho);
            }
            if (mat.shader != shader) mat.shader = shader;
            mat.SetTexture("_BaseMap", textura);
            mat.SetColor("_BaseColor", corBase);
            mat.SetColor("_CorSombra", corSombra);
            mat.SetFloat("_Suavidade", suavidade);
            mat.SetFloat("_Faixas", 3f);
            mat.SetFloat("_SuavidadeFaixas", 0.45f);
            mat.SetFloat("_BordaForca", bordaForca);
            mat.SetFloat("_RimForca", rimForca);
            mat.SetFloat("_RimPotencia", 3.2f);
            mat.SetFloat("_UsarNormal", 0f);
            mat.SetFloat("_UsarRecorte", 0f);
            mat.SetFloat("_UsarOndulacao", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Back);
            mat.DisableKeyword("_NORMALMAP");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ONDULAR");
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------- Assamento das malhas Kenney (cascos curvos, conveses de madeira, velas, baú e enxárcias) ----------

        private static MalhasKenneyNavio PrepararMalhasKenneyNavio()
        {
            GarantirPastaAsset(Raiz + "/Modelos/Navio/KenneyAssados");

            var m = new MalhasKenneyNavio();
            AssarCascoEConvesKenney(
                nomeFbx: "ship-small",
                prefixoAsset: "NavioT1",
                sx: EscalaXT1,
                sz: EscalaZT1,
                zPopaConvesOrig: -2.30f,
                zQuebraProaOrig: 0.50f,
                zBicoProaOrig: 3.20f,
                zPopaTombOrig: -4.00f,
                zTopoEscadaTombOrig: -3.353f,
                ehTier2: false,
                out m.CascoT1,
                out m.ConvesMadeiraT1);

            AssarCascoEConvesKenney(
                nomeFbx: "ship-pirate-medium",
                prefixoAsset: "NavioT2",
                sx: EscalaXT2,
                sz: EscalaZT2,
                zPopaConvesOrig: -2.30f,
                zQuebraProaOrig: 1.20f,
                zBicoProaOrig: 3.90f,
                zPopaTombOrig: -5.10f,
                zTopoEscadaTombOrig: -3.353f,
                ehTier2: true,
                out m.CascoT2,
                out m.ConvesMadeiraT2);

            m.VelaT1ClaraRemendada = AssarVelaT1ClaraRemendada();
            m.VelaT1Rasgada = AssarVelaRasgada("VelaT1_Rasgada", largura: 5.55f, altura: 3.15f, escuraComCaveira: false);
            m.VelaT2PrincipalCaveira = AssarVelaKenneyExtraida("ship-pirate-large", "sail-a", "VelaT2_PrincipalCaveira", larguraAlvo: 6.15f, alturaAlvo: 4.50f, adicionarFaixaVermelha: false);
            m.VelaT2ProaEscura = AssarVelaKenneyExtraida("ship-pirate-large", "sail-b", "VelaT2_ProaEscura", larguraAlvo: 6.05f, alturaAlvo: 4.35f, adicionarFaixaVermelha: true);
            m.VelaT2RasgadaPrincipal = AssarVelaRasgada("VelaT2_RasgadaPrincipal", largura: 6.15f, altura: 3.45f, escuraComCaveira: true);
            m.VelaT2RasgadaProa = AssarVelaRasgada("VelaT2_RasgadaProa", largura: 5.85f, altura: 3.15f, escuraComCaveira: true);
            AssarBauKenney(out m.BauBase, out m.BauTampa, out m.DobradicaBau);

            // Enxárcias saindo do corrimão da sobre-amurada (acima da cabeça do jogador) até o cesto da gávea.
            m.EnxarciaT1 = AssarEnxarcia("EnxarciaT1",
                xBase: 2.52f, yBase: 0.88f, zBaseCentro: 0f, aberturaZBase: 0.96f,
                xTopo: 0.56f, yTopo: 6.48f, zTopoCentro: 0f, aberturaZTopo: 0.28f);
            m.EnxarciaT2Principal = AssarEnxarcia("EnxarciaT2_Principal",
                xBase: 2.86f, yBase: 0.98f, zBaseCentro: -0.80f, aberturaZBase: 1.12f,
                xTopo: 0.62f, yTopo: 7.50f, zTopoCentro: -0.80f, aberturaZTopo: 0.30f);
            m.EnxarciaT2Proa = AssarEnxarcia("EnxarciaT2_Proa",
                xBase: 2.02f, yBase: 1.00f, zBaseCentro: 4.20f, aberturaZBase: 0.80f,
                xTopo: 0.50f, yTopo: 6.05f, zTopoCentro: 4.20f, aberturaZTopo: 0.24f);
            m.InverterZCanhao = DetectarInversaoZCanhao(PastaKenneyNavio + "cannon-mobile.fbx");

            return m;
        }

        // ---------- Assamento dos cascos curvos Kenney (A4) + convés em MadeiraJangada ----------

        private struct VerticeRawCasco
        {
            public Vector3 Pos;
            public Vector3 Norm;
            public Vector2 Uv;
        }

        private static void AssarCascoEConvesKenney(
            string nomeFbx, string prefixoAsset,
            float sx, float sz,
            float zPopaConvesOrig, float zQuebraProaOrig, float zBicoProaOrig,
            float zPopaTombOrig, float zTopoEscadaTombOrig,
            bool ehTier2,
            out Mesh malhaCasco, out Mesh malhaConves)
        {
            string caminhoFbx = PastaKenneyNavio + nomeFbx + ".fbx";
            var imp = AssetImporter.GetAtPath(caminhoFbx) as ModelImporter;
            bool eraLegivel = imp != null && imp.isReadable;
            if (imp != null && !eraLegivel)
            {
                imp.isReadable = true;
                imp.SaveAndReimport();
            }

            var cascoVerts = new List<Vector3>(1536);
            var cascoNorms = new List<Vector3>(1536);
            var cascoUvs = new List<Vector2>(1536);
            var cascoCores = new List<Color32>(1536);
            var cascoTris = new List<int>(3072);
            bool extraiu = false;

            try
            {
                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);
                if (fbx != null)
                {
                    extraiu = ExtrairCascoKenneySemMastros(
                        fbx, sx, sz, ehTier2,
                        cascoVerts, cascoNorms, cascoUvs, cascoCores, cascoTris);
                }
                else
                {
                    Debug.LogWarning($"{Marca} FBX de casco Kenney ausente: {caminhoFbx}");
                }
            }
            finally
            {
                if (imp != null && !eraLegivel)
                {
                    imp.isReadable = false;
                    imp.SaveAndReimport();
                }
            }

            if (extraiu)
            {
                // Acrescenta sobre-amurada detalhada com portinholas reais de canhão, tampas abertas,
                // corrimãos e escotilha de carga (no mesmo material NavioKenney, 0 draw calls extras).
                AdicionarDetalhesCombateCasco(
                    cascoVerts, cascoNorms, cascoUvs, cascoCores, cascoTris,
                    sx, sz, zPopaConvesOrig, zQuebraProaOrig, ehTier2);

                malhaCasco = SalvarOuAtualizarMalhaAsset(
                    PastaKenneyAssados + prefixoAsset + "_CascoKenney.asset",
                    prefixoAsset + "_CascoKenney",
                    mesh =>
                    {
                        mesh.SetVertices(cascoVerts);
                        mesh.SetNormals(cascoNorms);
                        mesh.SetUVs(0, cascoUvs);
                        mesh.SetColors(cascoCores);
                        mesh.SetTriangles(cascoTris, 0);
                        mesh.RecalculateBounds();
                    });
            }
            else
            {
                malhaCasco = null;
            }

            // Convés principal + tombadilho em tábuas longitudinais usando MadeiraJangada.mat (wrapU Repeat, wrapV Clamp).
            malhaConves = SalvarOuAtualizarMalhaAsset(
                PastaKenneyAssados + prefixoAsset + "_ConvesMadeira.asset",
                prefixoAsset + "_ConvesMadeira",
                mesh =>
                {
                    ConstruirMalhaConvesMadeira(
                        mesh, sx, sz,
                        zPopaConvesOrig, zQuebraProaOrig, zBicoProaOrig,
                        zPopaTombOrig, zTopoEscadaTombOrig,
                        ehTier2);
                });
        }

        private static bool ExtrairCascoKenneySemMastros(
            GameObject fbx, float sx, float sz, bool ehTier2,
            List<Vector3> outVerts, List<Vector3> outNorms, List<Vector2> outUvs, List<Color32> outCores, List<int> outTris)
        {
            MeshFilter[] filtros = fbx.GetComponentsInChildren<MeshFilter>(true);
            Matrix4x4 invRaiz = fbx.transform.worldToLocalMatrix;

            var rawVerts = new List<VerticeRawCasco>(2048);
            var rawTris = new List<int>(4096);

            for (int f = 0; f < filtros.Length; f++)
            {
                Mesh sm = filtros[f].sharedMesh;
                if (sm == null) continue;
                string nome = filtros[f].name;
                if (nome.IndexOf("sail", StringComparison.OrdinalIgnoreCase) >= 0
                    || nome.IndexOf("flag", StringComparison.OrdinalIgnoreCase) >= 0
                    || nome.IndexOf("pennant", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                Vector3[] sv = sm.vertices;
                Vector3[] sn = sm.normals;
                Vector2[] suv = sm.uv;
                int[] st = sm.triangles;
                if (sv == null || sv.Length == 0 || st == null || st.Length < 3) continue;

                Matrix4x4 m = invRaiz * filtros[f].transform.localToWorldMatrix;
                bool inverterWinding = m.determinant < 0f;
                Matrix4x4 mn = Mathf.Abs(m.determinant) > 1e-10f ? m.inverse.transpose : Matrix4x4.identity;
                bool temN = sn != null && sn.Length == sv.Length;
                bool temUv = suv != null && suv.Length == sv.Length;

                int baseIdx = rawVerts.Count;
                for (int i = 0; i < sv.Length; i++)
                {
                    Vector3 p = m.MultiplyPoint3x4(sv[i]);
                    Vector3 n = temN ? mn.MultiplyVector(sn[i]) : Vector3.up;
                    rawVerts.Add(new VerticeRawCasco
                    {
                        Pos = p,
                        Norm = n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up,
                        Uv = temUv ? suv[i] : (ehTier2 ? UvMadeiraEscura : UvMadeiraClara),
                    });
                }

                for (int i = 0; i < st.Length; i += 3)
                {
                    if (inverterWinding)
                    {
                        rawTris.Add(baseIdx + st[i]);
                        rawTris.Add(baseIdx + st[i + 2]);
                        rawTris.Add(baseIdx + st[i + 1]);
                    }
                    else
                    {
                        rawTris.Add(baseIdx + st[i]);
                        rawTris.Add(baseIdx + st[i + 1]);
                        rawTris.Add(baseIdx + st[i + 2]);
                    }
                }
            }

            if (rawVerts.Count == 0 || rawTris.Count < 3) return false;

            // 1. Auto-detecta orientação do FBX: o castelo de popa (y ∈ [3.35, 4.30]) deve ficar em -Z (proa em +Z).
            float somaZPopa = 0f;
            int cntPopa = 0;
            for (int i = 0; i < rawVerts.Count; i++)
            {
                Vector3 p = rawVerts[i].Pos;
                if (p.y >= 3.35f && p.y <= 4.32f)
                {
                    somaZPopa += p.z;
                    cntPopa++;
                }
            }
            if (cntPopa > 0 && (somaZPopa / cntPopa) > 0f)
            {
                for (int i = 0; i < rawVerts.Count; i++)
                {
                    VerticeRawCasco v = rawVerts[i];
                    v.Pos = new Vector3(-v.Pos.x, v.Pos.y, -v.Pos.z);
                    v.Norm = new Vector3(-v.Norm.x, v.Norm.y, -v.Norm.z);
                    rawVerts[i] = v;
                }
            }

            // 2. Componentes conectados por posição quantizada (1 mm) para remover mastros, cestos de gávea e
            //    velas triangulares de proa embutidas sem deixar nenhum polígono rasgado.
            int nVerts = rawVerts.Count;
            var mapaPos = new Dictionary<(int, int, int), int>(nVerts);
            var idPosPorVert = new int[nVerts];
            int qtdPosUnicas = 0;
            for (int i = 0; i < nVerts; i++)
            {
                Vector3 p = rawVerts[i].Pos;
                var chave = (Mathf.RoundToInt(p.x * 1000f), Mathf.RoundToInt(p.y * 1000f), Mathf.RoundToInt(p.z * 1000f));
                if (!mapaPos.TryGetValue(chave, out int id))
                {
                    id = qtdPosUnicas++;
                    mapaPos[chave] = id;
                }
                idPosPorVert[i] = id;
            }

            var paiUf = new int[qtdPosUnicas];
            for (int i = 0; i < qtdPosUnicas; i++) paiUf[i] = i;

            for (int t = 0; t < rawTris.Count; t += 3)
            {
                int a = idPosPorVert[rawTris[t]];
                int b = idPosPorVert[rawTris[t + 1]];
                int c = idPosPorVert[rawTris[t + 2]];
                UnirUf(paiUf, a, b);
                UnirUf(paiUf, b, c);
            }

            var boundsPorComp = new Dictionary<int, Bounds>(32);
            for (int i = 0; i < nVerts; i++)
            {
                int r = RaizUf(paiUf, idPosPorVert[i]);
                Vector3 p = rawVerts[i].Pos;
                if (!boundsPorComp.TryGetValue(r, out Bounds b))
                    boundsPorComp[r] = new Bounds(p, Vector3.zero);
                else
                {
                    b.Encapsulate(p);
                    boundsPorComp[r] = b;
                }
            }

            var compDescartado = new HashSet<int>();
            foreach (KeyValuePair<int, Bounds> kv in boundsPorComp)
            {
                Bounds b = kv.Value;
                bool ehMastroOuGavea = b.max.y > 4.35f;
                bool ehBaseMastroConves = b.min.y >= 2.02f && b.max.y <= 3.05f
                    && b.size.x < 0.85f && b.size.z > 0.45f && b.size.z < 0.95f
                    && Mathf.Abs(b.center.x) < 0.12f;
                bool ehBaseMastroPopa = b.min.y >= 3.42f && b.max.y <= 4.35f
                    && b.size.x < 0.85f && b.size.z > 0.45f && b.size.z < 0.95f
                    && Mathf.Abs(b.center.x) < 0.12f && b.center.z < -3.20f;

                if (ehMastroOuGavea || ehBaseMastroConves || ehBaseMastroPopa)
                    compDescartado.Add(kv.Key);
            }

            // 3. Emite somente os triângulos do casco curvo (excluindo mastros embutidos e os pisos horizontais
            //    internos do convés/tombadilho, que passam a usar MadeiraJangada.mat sem Z-fighting).
            var remap = new Dictionary<int, int>(nVerts);
            var branco = new Color32(255, 255, 255, 255);
            int trisEmitidos = 0;

            for (int t = 0; t < rawTris.Count; t += 3)
            {
                int i0 = rawTris[t];
                int i1 = rawTris[t + 1];
                int i2 = rawTris[t + 2];

                int comp = RaizUf(paiUf, idPosPorVert[i0]);
                if (compDescartado.Contains(comp)) continue;

                Vector3 p0 = rawVerts[i0].Pos;
                Vector3 p1 = rawVerts[i1].Pos;
                Vector3 p2 = rawVerts[i2].Pos;

                Vector3 faceNorm = Vector3.Cross(p1 - p0, p2 - p0);
                if (faceNorm.sqrMagnitude > 1e-10f)
                {
                    faceNorm.Normalize();
                    if (faceNorm.y > 0.88f)
                    {
                        float cx = (p0.x + p1.x + p2.x) / 3f;
                        float cz = (p0.z + p1.z + p2.z) / 3f;
                        bool pisoConves = Mathf.Abs(p0.y - YConvesKenneyOrig) < 0.04f
                            && Mathf.Abs(p1.y - YConvesKenneyOrig) < 0.04f
                            && Mathf.Abs(p2.y - YConvesKenneyOrig) < 0.04f
                            && Mathf.Abs(cx) < 1.88f;
                        bool pisoTomb = Mathf.Abs(p0.y - YTombKenneyOrig) < 0.04f
                            && Mathf.Abs(p1.y - YTombKenneyOrig) < 0.04f
                            && Mathf.Abs(p2.y - YTombKenneyOrig) < 0.04f
                            && Mathf.Abs(cx) < 1.88f
                            && cz < -2.20f;
                        if (pisoConves || pisoTomb) continue;
                    }
                }

                outTris.Add(EmitirVerticeCasco(i0, rawVerts, remap, sx, sz, branco, outVerts, outNorms, outUvs, outCores));
                outTris.Add(EmitirVerticeCasco(i1, rawVerts, remap, sx, sz, branco, outVerts, outNorms, outUvs, outCores));
                outTris.Add(EmitirVerticeCasco(i2, rawVerts, remap, sx, sz, branco, outVerts, outNorms, outUvs, outCores));
                trisEmitidos++;
            }

            return trisEmitidos > 0;
        }

        private static int EmitirVerticeCasco(
            int origIdx, List<VerticeRawCasco> rawVerts, Dictionary<int, int> remap,
            float sx, float sz, Color32 branco,
            List<Vector3> outVerts, List<Vector3> outNorms, List<Vector2> outUvs, List<Color32> outCores)
        {
            if (remap.TryGetValue(origIdx, out int novo)) return novo;

            VerticeRawCasco rv = rawVerts[origIdx];
            float x = rv.Pos.x * sx;
            float z = (rv.Pos.z - ZEmbarqueKenneyOrig) * sz;
            float syLocal = rv.Pos.y <= YConvesKenneyOrig ? EscalaYAbaixoConves : EscalaYAcimaConves;
            float y = rv.Pos.y <= YConvesKenneyOrig
                ? YConvesNavio - (YConvesKenneyOrig - rv.Pos.y) * EscalaYAbaixoConves
                : YConvesNavio + (rv.Pos.y - YConvesKenneyOrig) * EscalaYAcimaConves;

            Vector3 n = new Vector3(rv.Norm.x / sx, rv.Norm.y / syLocal, rv.Norm.z / sz);
            n = n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up;

            novo = outVerts.Count;
            remap[origIdx] = novo;
            outVerts.Add(new Vector3(x, y, z));
            outNorms.Add(n);
            outUvs.Add(rv.Uv);
            outCores.Add(branco);
            return novo;
        }

        private static int RaizUf(int[] pai, int x)
        {
            while (pai[x] != x)
            {
                pai[x] = pai[pai[x]];
                x = pai[x];
            }
            return x;
        }

        private static void UnirUf(int[] pai, int a, int b)
        {
            int ra = RaizUf(pai, a);
            int rb = RaizUf(pai, b);
            if (ra != rb) pai[ra] = rb;
        }

        /// <summary>
        /// Acrescenta detalhes de combate naval ao casco curvo Kenney (mesmo material NavioKenney):
        /// sobre-amurada com corrimão de madeira, portinholas reais abertas com moldura vermelha e tampa
        /// basculada nos Z exatos dos canhões, cabeços de embarque e escotilha rasa de carga no convés.
        /// </summary>
        private static void AdicionarDetalhesCombateCasco(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color32> cores, List<int> tris,
            float sx, float sz, float zPopaConvesOrig, float zQuebraProaOrig, bool ehTier2)
        {
            Vector2 uvMadeira = ehTier2 ? UvMadeiraEscura : UvMadeiraClara;
            Vector2 uvCorrimao = ehTier2 ? UvMadeiraVerga : UvCorda;

            float xCentroAmurada = 2.00f * sx;
            float espAmurada = 0.24f * sx;
            float yBaseSobre = 2.06f; // assenta dentro da amurada baixa Kenney (y = 2.10)
            float yTopoSobre = ehTier2 ? 2.58f : 2.48f;
            float zInicioReto = (zPopaConvesOrig - ZEmbarqueKenneyOrig) * sz + 0.12f;
            float zFimReto = (zQuebraProaOrig - ZEmbarqueKenneyOrig) * sz + (ehTier2 ? 0f : 0.06f);

            // Faixas abertas por bordo: embarque (z = 0) + portinholas reais dos canhões (+ posto de tiro no T2).
            var aberturasBom = new List<(float z0, float z1, bool ehPortinhola, bool ehPosto)>(4);
            var aberturasEst = new List<(float z0, float z1, bool ehPortinhola, bool ehPosto)>(5);

            // Abertura de embarque centrada em z = 0 (alinhada à abertura lateral do Kenney e à Prancha).
            aberturasBom.Add((-0.62f, 0.62f, false, false));
            aberturasEst.Add((-0.62f, 0.62f, false, false));

            if (!ehTier2)
            {
                // T1: 2 portinholas simétricas centradas em z = +1.16 (0,80 m de vão total).
                aberturasBom.Add((0.76f, 1.56f, true, false));
                aberturasEst.Add((0.76f, 1.56f, true, false));
            }
            else
            {
                // T2: 2 portinholas a estibordo (z = -1.45 e z = +2.32), 1 posto de tiro a estibordo (z = +1.20),
                //     1 portinhola a bombordo (z = +1.65).
                aberturasEst.Add((-1.90f, -1.00f, true, false));
                aberturasEst.Add((0.78f, 1.62f, false, true));
                aberturasEst.Add((1.90f, 2.75f, true, false));
                aberturasBom.Add((1.20f, 2.10f, true, false));
            }

            ConstruirSobreAmuradaBordo(verts, norms, uvs, cores, tris, -1f, xCentroAmurada, espAmurada,
                yBaseSobre, yTopoSobre, zInicioReto, zFimReto, aberturasBom, uvMadeira, uvCorrimao);
            ConstruirSobreAmuradaBordo(verts, norms, uvs, cores, tris, +1f, xCentroAmurada, espAmurada,
                yBaseSobre, yTopoSobre, zInicioReto, zFimReto, aberturasEst, uvMadeira, uvCorrimao);

            // Cabeços de amarração ladeando a abertura de embarque (z = ±0.68).
            for (int lado = -1; lado <= 1; lado += 2)
            {
                float xPoste = lado * xCentroAmurada;
                for (int s = -1; s <= 1; s += 2)
                {
                    float zp = s * 0.68f;
                    AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                        new Vector3(xPoste, (yBaseSobre + yTopoSobre) * 0.5f + 0.05f, zp),
                        new Vector3(espAmurada * 1.12f, (yTopoSobre - yBaseSobre) + 0.14f, 0.14f),
                        Quaternion.identity, uvCorrimao);
                    AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                        new Vector3(xPoste, yTopoSobre + 0.11f, zp),
                        new Vector3(espAmurada * 1.24f, 0.07f, 0.18f),
                        Quaternion.identity, UvFerro);
                }
            }

            // Escotilha de carga rasa no centro do convés (altura 0,05 m — não atrapalha a caminhada nem a prancha).
            float zEscotilha = ehTier2 ? 1.80f : 2.35f;
            float largEsc = ehTier2 ? 1.38f : 1.18f;
            float compEsc = ehTier2 ? 1.26f : 1.06f;
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                new Vector3(0f, YConvesNavio + 0.025f, zEscotilha),
                new Vector3(largEsc, 0.05f, compEsc), Quaternion.identity, UvMadeiraEscura);
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                new Vector3(0f, YConvesNavio + 0.036f, zEscotilha),
                new Vector3(largEsc - 0.20f, 0.04f, compEsc - 0.20f), Quaternion.identity, UvFerro);
            for (int r = -1; r <= 1; r++)
            {
                AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                    new Vector3(0f, YConvesNavio + 0.052f, zEscotilha + r * (compEsc * 0.24f)),
                    new Vector3(largEsc - 0.18f, 0.024f, 0.075f), Quaternion.identity, uvCorrimao);
            }

            // Friso pirata vermelho-escuro + coroamento discreto na borda superior da popa do tombadilho.
            float zPopa = ((ehTier2 ? -5.15f : -4.05f) - ZEmbarqueKenneyOrig) * sz;
            float largPopa = (ehTier2 ? 3.20f : 3.00f) * sx;
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                new Vector3(0f, 3.74f, zPopa),
                new Vector3(largPopa, 0.10f, 0.20f), Quaternion.identity, UvLonaRemendoVerm);
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                new Vector3(0f, 3.81f, zPopa),
                new Vector3(largPopa * 0.65f, 0.06f, 0.22f), Quaternion.identity, UvLatao);
        }

        private static void ConstruirSobreAmuradaBordo(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color32> cores, List<int> tris,
            float lado, float xCentro, float esp, float yBase, float yTopo, float zMin, float zMax,
            List<(float z0, float z1, bool ehPortinhola, bool ehPosto)> aberturas,
            Vector2 uvMadeira, Vector2 uvCorrimao)
        {
            aberturas.Sort((a, b) => a.z0.CompareTo(b.z0));
            float x = lado * xCentro;
            float cursor = zMin;

            for (int i = 0; i < aberturas.Count; i++)
            {
                float a0 = Mathf.Clamp(aberturas[i].z0, zMin, zMax);
                float a1 = Mathf.Clamp(aberturas[i].z1, zMin, zMax);

                if (a0 - cursor > 0.08f)
                    AdicionarTrechoSobreAmurada(verts, norms, uvs, cores, tris, x, esp, yBase, yTopo, cursor, a0, uvMadeira, uvCorrimao);

                if (aberturas[i].ehPortinhola && a1 - a0 > 0.20f)
                {
                    // Portinhola de canhão: ombreiras vermelhas, verga superior e tampa aberta basculada para cima.
                    float zMid = (a0 + a1) * 0.5f;
                    float largAbertura = a1 - a0;
                    float hAbertura = yTopo - yBase;

                    // 2 ombreiras verticais em vermelho pirata (0,07 m para manter o vão do cano amplo).
                    AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                        new Vector3(x, (yBase + yTopo) * 0.5f, a0 + 0.035f),
                        new Vector3(esp * 1.08f, hAbertura + 0.06f, 0.07f), Quaternion.identity, UvLonaRemendoVerm);
                    AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                        new Vector3(x, (yBase + yTopo) * 0.5f, a1 - 0.035f),
                        new Vector3(esp * 1.08f, hAbertura + 0.06f, 0.07f), Quaternion.identity, UvLonaRemendoVerm);

                    // Verga superior + corrimão contínuo acima da portinhola.
                    AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                        new Vector3(x, yTopo + 0.02f, zMid),
                        new Vector3(esp * 1.12f, 0.11f, largAbertura + 0.06f), Quaternion.identity, uvCorrimao);

                    // Tampa da portinhola aberta para fora/cima (~70°) com 2 dobradiças de ferro.
                    Quaternion rotTampa = Quaternion.Euler(0f, 0f, -lado * 68f);
                    Vector3 centroTampa = new Vector3(x + lado * (esp * 0.5f + 0.24f), yTopo + 0.14f, zMid);
                    AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                        centroTampa, new Vector3(0.06f, 0.52f, largAbertura - 0.12f), rotTampa, uvMadeira);
                    for (int d = -1; d <= 1; d += 2)
                    {
                        AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                            centroTampa + new Vector3(lado * 0.015f, 0.02f, d * (largAbertura * 0.24f)),
                            new Vector3(0.08f, 0.48f, 0.055f), rotTampa, UvFerro);
                    }
                }
                else if (aberturas[i].ehPosto && a1 - a0 > 0.20f)
                {
                    // Posto de tiro do atirador (T2): parapeito levemente rebaixado com ombreiras vermelhas.
                    float yPosto = yBase + (yTopo - yBase) * 0.62f;
                    AdicionarTrechoSobreAmurada(verts, norms, uvs, cores, tris, x, esp, yBase, yPosto, a0, a1, uvMadeira, uvCorrimao);
                    AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                        new Vector3(x, yPosto + 0.10f, a0 + 0.05f),
                        new Vector3(esp * 1.06f, 0.20f, 0.10f), Quaternion.identity, UvLonaRemendoVerm);
                    AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                        new Vector3(x, yPosto + 0.10f, a1 - 0.05f),
                        new Vector3(esp * 1.06f, 0.20f, 0.10f), Quaternion.identity, UvLonaRemendoVerm);
                }

                cursor = Mathf.Max(cursor, a1);
            }

            if (zMax - cursor > 0.08f)
                AdicionarTrechoSobreAmurada(verts, norms, uvs, cores, tris, x, esp, yBase, yTopo, cursor, zMax, uvMadeira, uvCorrimao);
        }

        private static void AdicionarTrechoSobreAmurada(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color32> cores, List<int> tris,
            float x, float esp, float yBase, float yTopo, float z0, float z1,
            Vector2 uvMadeira, Vector2 uvCorrimao)
        {
            float comp = z1 - z0;
            float zMid = (z0 + z1) * 0.5f;
            float alt = yTopo - yBase;

            // Prancha da sobre-amurada.
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                new Vector3(x, (yBase + yTopo) * 0.5f, zMid),
                new Vector3(esp, alt, comp), Quaternion.identity, uvMadeira);

            // Corrimão superior mais largo e claro.
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                new Vector3(x, yTopo + 0.03f, zMid),
                new Vector3(esp * 1.18f, 0.09f, comp + 0.02f), Quaternion.identity, uvCorrimao);
        }

        /// <summary>
        /// Constrói o convés principal (y = 1,60) e o tombadilho (y = 3,00) em tábuas longitudinais recortadas
        /// exatamente no contorno interno do casco Kenney, com UVs compatíveis com <c>MadeiraJangada.mat</c>
        /// (<c>wrapU = Repeat</c>, <c>wrapV = Clamp</c>) e tangentes calculadas para o normal map da madeira.
        /// </summary>
        private static void ConstruirMalhaConvesMadeira(
            Mesh mesh, float sx, float sz,
            float zPopaConvesOrig, float zQuebraProaOrig, float zBicoProaOrig,
            float zPopaTombOrig, float zTopoEscadaTombOrig,
            bool ehTier2)
        {
            var verts = new List<Vector3>(256);
            var norms = new List<Vector3>(256);
            var uvs = new List<Vector2>(256);
            var cores = new List<Color32>(256);
            var tris = new List<int>(384);

            const float larguraTabua = 0.34f;
            const float escalaU = 2.85f; // mesma escala de tábua da jangada (modelar_jangada.py)

            float xMeioLarg = 1.98f * sx;
            float xBicoLarg = 0.27f * sx;
            float zPopaConves = (zPopaConvesOrig - ZEmbarqueKenneyOrig) * sz;
            float zQuebraProa = (zQuebraProaOrig - ZEmbarqueKenneyOrig) * sz;
            float zBicoProa = (zBicoProaOrig - ZEmbarqueKenneyOrig) * sz;

            // 1. Convés principal (y = 1,60 m) — tábuas correndo ao longo de Z, recortadas na diagonal da proa.
            int numTabuas = Mathf.Max(4, Mathf.CeilToInt((xMeioLarg * 2f) / larguraTabua));
            float passoX = (xMeioLarg * 2f) / numTabuas;
            for (int k = 0; k < numTabuas; k++)
            {
                float x0 = -xMeioLarg + k * passoX;
                float x1 = x0 + passoX;
                float zMax0 = ZLimiteProa(Mathf.Abs(x0), xMeioLarg, xBicoLarg, zQuebraProa, zBicoProa);
                float zMax1 = ZLimiteProa(Mathf.Abs(x1), xMeioLarg, xBicoLarg, zQuebraProa, zBicoProa);

                // Parte reta (da cabine de popa até o início do afilamento da proa).
                float zRetoMax = Mathf.Min(zQuebraProa, Mathf.Min(zMax0, zMax1));
                if (zRetoMax > zPopaConves + 0.01f)
                {
                    AdicionarQuadTabuaConves(verts, norms, uvs, cores, tris,
                        x0, x1, zPopaConves, zRetoMax, zPopaConves, zRetoMax,
                        YConvesNavio, k, xMeioLarg, escalaU, ehTier2 ? 17 : 7);
                }

                // Parte afilada na proa (trapézio acompanhando a curva exata da proa).
                if (zMax0 > zRetoMax + 0.01f || zMax1 > zRetoMax + 0.01f)
                {
                    float za0 = Mathf.Max(zRetoMax, zPopaConves);
                    float zb0 = Mathf.Max(za0 + 0.01f, zMax0);
                    float zb1 = Mathf.Max(za0 + 0.01f, zMax1);
                    AdicionarQuadTabuaConves(verts, norms, uvs, cores, tris,
                        x0, x1, za0, zb0, za0, zb1,
                        YConvesNavio, k, xMeioLarg, escalaU, ehTier2 ? 17 : 7);
                }
            }

            // 2. Tombadilho na popa (y = 3,00 m) — faixa traseira cheia + faixa central entre as duas escadas.
            float zPopaTomb = (zPopaTombOrig - ZEmbarqueKenneyOrig) * sz;
            float zTopoEscada = (zTopoEscadaTombOrig - ZEmbarqueKenneyOrig) * sz;
            float zFrenteTomb = (zPopaConvesOrig - ZEmbarqueKenneyOrig) * sz;
            float xMeioCentro = 0.84f * sx;

            for (int k = 0; k < numTabuas; k++)
            {
                float x0 = -xMeioLarg + k * passoX;
                float x1 = x0 + passoX;
                // Faixa traseira inteira atrás do topo das escadas.
                AdicionarQuadTabuaConves(verts, norms, uvs, cores, tris,
                    x0, x1, zPopaTomb, zTopoEscada, zPopaTomb, zTopoEscada,
                    YTombadilhoNavio, k + 3, xMeioLarg, escalaU, ehTier2 ? 29 : 13);

                // Faixa central entre as duas escadas (|x| <= 0.84 * sx).
                float cx0 = Mathf.Max(x0, -xMeioCentro);
                float cx1 = Mathf.Min(x1, xMeioCentro);
                if (cx1 - cx0 > 0.02f)
                {
                    AdicionarQuadTabuaConves(verts, norms, uvs, cores, tris,
                        cx0, cx1, zTopoEscada, zFrenteTomb, zTopoEscada, zFrenteTomb,
                        YTombadilhoNavio, k + 3, xMeioLarg, escalaU, ehTier2 ? 29 : 13);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cores);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
        }

        private static float ZLimiteProa(float absX, float xMeioLarg, float xBicoLarg, float zQuebra, float zBico)
        {
            if (absX <= xBicoLarg) return zBico;
            if (absX >= xMeioLarg) return zQuebra;
            float t = (xMeioLarg - absX) / Mathf.Max(0.01f, xMeioLarg - xBicoLarg);
            return Mathf.Lerp(zQuebra, zBico, t);
        }

        private static void AdicionarQuadTabuaConves(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color32> cores, List<int> tris,
            float x0, float x1, float z00, float z01, float z10, float z11,
            float y, int indiceTabua, float xMaxBorda, float escalaU, int semente)
        {
            int b = verts.Count;
            var faixa = FaixasMadeiraJangada[(indiceTabua + semente) & 3];
            float uOff = ((indiceTabua * 0.37f + semente * 0.13f) % 1f);
            float dirU = (indiceTabua & 1) == 0 ? 1f : -1f;

            // AO suave nas bordas encostadas na amurada, mantendo o centro 100% fiel à madeira pintada da jangada.
            byte tom0 = TomAoBordaConves(x0, xMaxBorda);
            byte tom1 = TomAoBordaConves(x1, xMaxBorda);
            var cor0 = new Color32(tom0, (byte)(tom0 - 2), (byte)(tom0 - 4), 255);
            var cor1 = new Color32(tom1, (byte)(tom1 - 2), (byte)(tom1 - 4), 255);

            verts.Add(new Vector3(x0, y, z00));
            verts.Add(new Vector3(x0, y, z01));
            verts.Add(new Vector3(x1, y, z11));
            verts.Add(new Vector3(x1, y, z10));

            for (int i = 0; i < 4; i++) norms.Add(Vector3.up);

            uvs.Add(new Vector2(uOff + dirU * (z00 / escalaU), faixa.v0));
            uvs.Add(new Vector2(uOff + dirU * (z01 / escalaU), faixa.v0));
            uvs.Add(new Vector2(uOff + dirU * (z11 / escalaU), faixa.v1));
            uvs.Add(new Vector2(uOff + dirU * (z10 / escalaU), faixa.v1));

            cores.Add(cor0);
            cores.Add(cor0);
            cores.Add(cor1);
            cores.Add(cor1);

            tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
            tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
        }

        private static byte TomAoBordaConves(float x, float xMax)
        {
            float frac = Mathf.Clamp01((Mathf.Abs(x) - xMax * 0.72f) / Mathf.Max(0.1f, xMax * 0.28f));
            return (byte)Mathf.RoundToInt(Mathf.Lerp(255f, 212f, frac));
        }

        /// <summary>
        /// Garante que a boca larga do canhão (raio ~0,40 vs botão da culatra ~0,15) sempre aponte para +Z.
        /// </summary>
        private static bool DetectarInversaoZCanhao(string caminhoFbx)
        {
            var imp = AssetImporter.GetAtPath(caminhoFbx) as ModelImporter;
            bool eraLegivel = imp != null && imp.isReadable;
            if (imp != null && !eraLegivel)
            {
                imp.isReadable = true;
                imp.SaveAndReimport();
            }

            try
            {
                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);
                if (fbx == null) return false;

                MeshFilter[] filtros = fbx.GetComponentsInChildren<MeshFilter>(true);
                Matrix4x4 invRaiz = fbx.transform.worldToLocalMatrix;
                float minZ = float.MaxValue, maxZ = float.MinValue;
                var pontos = new List<Vector3>(256);

                for (int f = 0; f < filtros.Length; f++)
                {
                    Mesh sm = filtros[f].sharedMesh;
                    if (sm == null) continue;
                    Matrix4x4 m = invRaiz * filtros[f].transform.localToWorldMatrix;
                    Vector3[] sv = sm.vertices;
                    for (int i = 0; i < sv.Length; i++)
                    {
                        Vector3 p = m.MultiplyPoint3x4(sv[i]);
                        pontos.Add(p);
                        if (p.z < minZ) minZ = p.z;
                        if (p.z > maxZ) maxZ = p.z;
                    }
                }

                float compZ = maxZ - minZ;
                if (pontos.Count == 0 || compZ < 1e-4f) return false;

                float faixa = compZ * 0.08f;
                float maxAbsXMinZ = 0f, maxAbsXMaxZ = 0f;
                for (int i = 0; i < pontos.Count; i++)
                {
                    Vector3 p = pontos[i];
                    float ax = Mathf.Abs(p.x);
                    if (p.z <= minZ + faixa && ax > maxAbsXMinZ) maxAbsXMinZ = ax;
                    if (p.z >= maxZ - faixa && ax > maxAbsXMaxZ) maxAbsXMaxZ = ax;
                }

                return maxAbsXMinZ > maxAbsXMaxZ;
            }
            finally
            {
                if (imp != null && !eraLegivel)
                {
                    imp.isReadable = false;
                    imp.SaveAndReimport();
                }
            }
        }

        private static Mesh AssarVelaT1ClaraRemendada()
        {
            string caminhoFbx = PastaKenneyNavio + "ship-small.fbx";
            return SalvarOuAtualizarMalhaAsset(PastaKenneyAssados + "VelaT1_ClaraRemendada.asset", "VelaT1_ClaraRemendada", mesh =>
            {
                var verts = new List<Vector3>(512);
                var norms = new List<Vector3>(512);
                var uvs = new List<Vector2>(512);
                var cores = new List<Color32>(512);
                var tris = new List<int>(1024);

                if (ExtrairSubmalhaVelaKenney(caminhoFbx, "sail-a", 5.45f, 4.00f, verts, norms, uvs, cores, tris))
                {
                    // Adiciona 3 remendos 3D sólidos sobre a barriga da vela clara (lona bege, areia e vermelho desbotado)
                    // para diferenciar de imediato o Tier 1 ("vela clara/remendada") do Tier 2.
                    AdicionarRemendoNaVela(verts, norms, uvs, cores, tris,
                        cx: -1.18f, cy: -1.32f, largura: 1.08f, altura: 0.86f, rotZ: 6f, uvCor: UvLonaRemendoAreia);
                    AdicionarRemendoNaVela(verts, norms, uvs, cores, tris,
                        cx: 1.06f, cy: -2.28f, largura: 1.18f, altura: 0.92f, rotZ: -7f, uvCor: UvLonaRemendoVerm);
                    AdicionarRemendoNaVela(verts, norms, uvs, cores, tris,
                        cx: -0.35f, cy: -2.92f, largura: 0.96f, altura: 0.72f, rotZ: 4f, uvCor: UvLonaRemendoBege);

                    // 4 amarrações de corda na verga superior.
                    float[] xsCorda = { -2.20f, -0.78f, 0.78f, 2.20f };
                    for (int i = 0; i < xsCorda.Length; i++)
                        AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                            new Vector3(xsCorda[i], 0.02f, 0f), new Vector3(0.11f, 0.24f, 0.24f), Quaternion.identity, UvCorda);
                }
                else
                {
                    // Fallback seguro se o FBX não estiver disponível.
                    ConstruirVelaProceduralSolida(verts, norms, uvs, cores, tris, 5.45f, 4.00f, UvLonaClara, UvLonaRemendoVerm);
                }

                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(cores);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
            });
        }

        private static Mesh AssarVelaKenneyExtraida(
            string fbxNavio, string subObjetoVela, string nomeAsset,
            float larguraAlvo, float alturaAlvo, bool adicionarFaixaVermelha)
        {
            string caminhoFbx = PastaKenneyNavio + fbxNavio + ".fbx";
            return SalvarOuAtualizarMalhaAsset(PastaKenneyAssados + nomeAsset + ".asset", nomeAsset, mesh =>
            {
                var verts = new List<Vector3>(640);
                var norms = new List<Vector3>(640);
                var uvs = new List<Vector2>(640);
                var cores = new List<Color32>(640);
                var tris = new List<int>(1280);

                if (ExtrairSubmalhaVelaKenney(caminhoFbx, subObjetoVela, larguraAlvo, alturaAlvo, verts, norms, uvs, cores, tris))
                {
                    // Amarrações de corda na verga superior.
                    float xOut = larguraAlvo * 0.39f;
                    float xIn = larguraAlvo * 0.14f;
                    float[] xs = { -xOut, -xIn, xIn, xOut };
                    for (int i = 0; i < xs.Length; i++)
                        AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                            new Vector3(xs[i], 0.02f, 0f), new Vector3(0.12f, 0.26f, 0.26f), Quaternion.identity, UvCorda);

                    // Faixa pirata vermelho-escuro discreta na vela de proa para reforçar identidade do Tier 2.
                    if (adicionarFaixaVermelha)
                    {
                        AdicionarRemendoNaVela(verts, norms, uvs, cores, tris,
                            cx: 0f, cy: -alturaAlvo * 0.66f, largura: larguraAlvo * 0.72f, altura: 0.42f, rotZ: 0f, uvCor: UvLonaRemendoVerm);
                    }
                }
                else
                {
                    ConstruirVelaProceduralSolida(verts, norms, uvs, cores, tris, larguraAlvo, alturaAlvo, UvLonaEscura, UvLonaRemendoVerm);
                }

                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(cores);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
            });
        }

        private static bool ExtrairSubmalhaVelaKenney(
            string caminhoFbx, string nomeSubObjeto, float larguraAlvo, float alturaAlvo,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color32> cores, List<int> tris)
        {
            var imp = AssetImporter.GetAtPath(caminhoFbx) as ModelImporter;
            bool eraLegivel = imp != null && imp.isReadable;
            if (imp != null && !eraLegivel)
            {
                imp.isReadable = true;
                imp.SaveAndReimport();
            }

            try
            {
                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);
                if (fbx == null)
                {
                    Debug.LogWarning($"{Marca} FBX Kenney não encontrado para extrair {nomeSubObjeto}: {caminhoFbx}");
                    return false;
                }

                MeshFilter[] filtros = fbx.GetComponentsInChildren<MeshFilter>(true);
                MeshFilter alvo = null;
                for (int i = 0; i < filtros.Length; i++)
                {
                    if (filtros[i].sharedMesh == null) continue;
                    string n = filtros[i].name;
                    if (string.Equals(n, nomeSubObjeto, StringComparison.OrdinalIgnoreCase)
                        || n.IndexOf(nomeSubObjeto, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        alvo = filtros[i];
                        break;
                    }
                }

                if (alvo == null)
                {
                    Debug.LogWarning($"{Marca} Sub-objeto '{nomeSubObjeto}' não encontrado em {caminhoFbx}.");
                    return false;
                }

                Mesh src = alvo.sharedMesh;
                Vector3[] sv = src.vertices;
                Vector3[] sn = src.normals;
                Vector2[] suv = src.uv;
                int[] st = src.triangles;
                if (sv == null || sv.Length == 0 || st == null || st.Length == 0) return false;

                Matrix4x4 mat = fbx.transform.worldToLocalMatrix * alvo.transform.localToWorldMatrix;
                Matrix4x4 matNorm = mat.inverse.transpose;
                bool temN = sn != null && sn.Length == sv.Length;
                bool temUv = suv != null && suv.Length == sv.Length;

                var tempV = new Vector3[sv.Length];
                var tempN = new Vector3[sv.Length];
                Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

                for (int i = 0; i < sv.Length; i++)
                {
                    Vector3 p = mat.MultiplyPoint3x4(sv[i]);
                    Vector3 n = temN ? matNorm.MultiplyVector(sn[i]) : Vector3.forward;
                    tempV[i] = p;
                    tempN[i] = n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.forward;
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }

                Vector3 dim = max - min;
                if (dim.x < 1e-4f || dim.y < 1e-4f) return false;

                // Garante que o enfunamento (e a caveira 3D) aponte para +Z (proa), independente da rotação do FBX.
                float midY = (min.y + max.y) * 0.5f;
                float somaZTopo = 0f, somaZMeio = 0f;
                int cntTopo = 0, cntMeio = 0;
                for (int i = 0; i < tempV.Length; i++)
                {
                    if (tempV[i].y >= max.y - dim.y * 0.12f) { somaZTopo += tempV[i].z; cntTopo++; }
                    if (Mathf.Abs(tempV[i].y - midY) <= dim.y * 0.22f) { somaZMeio += tempV[i].z; cntMeio++; }
                }
                float zTopo = cntTopo > 0 ? somaZTopo / cntTopo : (min.z + max.z) * 0.5f;
                float zMeio = cntMeio > 0 ? somaZMeio / cntMeio : zTopo;
                bool inverterZ = zMeio < zTopo;

                float centroX = (min.x + max.x) * 0.5f;
                // Pivô Y fica no centro da verga superior (logo abaixo da borda superior).
                float yVerga = max.y - dim.y * 0.045f;
                float sx = larguraAlvo / dim.x;
                float sy = alturaAlvo / dim.y;
                float sz = Mathf.Lerp(sx, sy, 0.5f);

                int baseIdx = verts.Count;
                var branco = new Color32(255, 255, 255, 255);
                for (int i = 0; i < tempV.Length; i++)
                {
                    Vector3 p = tempV[i];
                    float lx = (p.x - centroX) * sx;
                    float ly = (p.y - yVerga) * sy;
                    float lz = (p.z - zTopo) * sz;
                    Vector3 n = tempN[i];
                    if (inverterZ)
                    {
                        lx = -lx;
                        lz = -lz;
                        n = new Vector3(-n.x, n.y, -n.z);
                    }
                    verts.Add(new Vector3(lx, ly, lz));
                    norms.Add(n);
                    uvs.Add(temUv ? suv[i] : UvLonaClara);
                    cores.Add(branco);
                }

                bool inverterWinding = mat.determinant < 0f;
                for (int i = 0; i < st.Length; i += 3)
                {
                    if (inverterWinding)
                    {
                        tris.Add(baseIdx + st[i]);
                        tris.Add(baseIdx + st[i + 2]);
                        tris.Add(baseIdx + st[i + 1]);
                    }
                    else
                    {
                        tris.Add(baseIdx + st[i]);
                        tris.Add(baseIdx + st[i + 1]);
                        tris.Add(baseIdx + st[i + 2]);
                    }
                }

                return true;
            }
            finally
            {
                if (imp != null && !eraLegivel)
                {
                    imp.isReadable = false;
                    imp.SaveAndReimport();
                }
            }
        }

        /// <summary>
        /// Assenta um remendo 3D fino sobre a frente e o verso da vela existente, amostrando o Z real dos
        /// vértices da vela na região para evitar Z-fighting e flutuação.
        /// </summary>
        private static void AdicionarRemendoNaVela(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color32> cores, List<int> tris,
            float cx, float cy, float largura, float altura, float rotZ, Vector2 uvCor)
        {
            float zMaxFrente = 0.25f;
            float zMinTras = 0.05f;
            bool achou = false;
            float rx = largura * 0.65f + 0.35f;
            float ry = altura * 0.65f + 0.35f;

            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 v = verts[i];
                if (Mathf.Abs(v.x - cx) <= rx && Mathf.Abs(v.y - cy) <= ry)
                {
                    if (!achou)
                    {
                        zMaxFrente = v.z;
                        zMinTras = v.z;
                        achou = true;
                    }
                    else
                    {
                        if (v.z > zMaxFrente) zMaxFrente = v.z;
                        if (v.z < zMinTras) zMinTras = v.z;
                    }
                }
            }

            Quaternion rot = Quaternion.Euler(0f, 0f, rotZ);
            // Remendo frontal em relevo sutil sobre a barriga da vela.
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                new Vector3(cx, cy, zMaxFrente + 0.025f), new Vector3(largura, altura, 0.045f), rot, uvCor);
            // Remendo correspondente no verso para ler também visto de dentro do convés.
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                new Vector3(cx, cy, zMinTras - 0.025f), new Vector3(largura * 0.94f, altura * 0.94f, 0.040f), rot, uvCor);

            // 4 pontos de costura de corda nos cantos do remendo frontal.
            float hx = largura * 0.40f;
            float hy = altura * 0.38f;
            Vector3[] cantos =
            {
                new Vector3(-hx, -hy, 0.032f),
                new Vector3( hx, -hy, 0.032f),
                new Vector3(-hx,  hy, 0.032f),
                new Vector3( hx,  hy, 0.032f),
            };
            for (int i = 0; i < cantos.Length; i++)
            {
                Vector3 posCostura = new Vector3(cx, cy, zMaxFrente + 0.025f) + rot * cantos[i];
                AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                    posCostura, new Vector3(0.14f, 0.045f, 0.025f), rot * Quaternion.Euler(0f, 0f, i % 2 == 0 ? 38f : -38f), UvMadeiraVerga);
            }
        }

        private static Mesh AssarVelaRasgada(string nomeAsset, float largura, float altura, bool escuraComCaveira)
        {
            return SalvarOuAtualizarMalhaAsset(PastaKenneyAssados + nomeAsset + ".asset", nomeAsset, mesh =>
            {
                var verts = new List<Vector3>(320);
                var norms = new List<Vector3>(320);
                var uvs = new List<Vector2>(320);
                var cores = new List<Color32>(320);
                var tris = new List<int>(640);

                Vector2 uvPrincipal = escuraComCaveira ? UvLonaEscura : UvLonaClara;
                Vector2 uvDetalhe = escuraComCaveira ? UvLonaClara : UvLonaRemendoVerm;

                // Verga superior intacta (pivô em y = 0).
                AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                    Vector3.zero, new Vector3(largura * 1.04f, 0.16f, 0.16f), Quaternion.identity, UvMadeiraVerga);

                // 4 amarrações de corda na verga.
                float[] xsCorda = { -largura * 0.40f, -largura * 0.15f, largura * 0.15f, largura * 0.40f };
                for (int i = 0; i < xsCorda.Length; i++)
                    AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                        new Vector3(xsCorda[i], 0.01f, 0f), new Vector3(0.11f, 0.22f, 0.22f), Quaternion.identity, UvCorda);

                // 6 tiras/farrapos sólidos irregulares pendurados da verga (zero transparência, zero overdraw!).
                float[] posX = { -0.40f, -0.24f, -0.08f, 0.08f, 0.24f, 0.40f };
                float[] compRel = { 0.82f, 0.48f, 0.96f, 0.62f, 0.88f, 0.54f };
                float[] inclX = { -8f, 5f, -4f, 7f, -6f, 9f };
                float[] curvaZ = { 0.24f, 0.16f, 0.32f, 0.20f, 0.28f, 0.18f };

                for (int i = 0; i < posX.Length; i++)
                {
                    float cx = posX[i] * largura;
                    float wTopo = largura * 0.155f;
                    float comp = altura * compRel[i];
                    float zMid = curvaZ[i];
                    Quaternion rot = Quaternion.Euler(6f, 0f, inclX[i]);

                    // Parte superior do farrapo (cor principal da vela).
                    float hSup = comp * 0.64f;
                    AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                        new Vector3(cx, -0.10f - hSup * 0.5f, zMid * 0.55f),
                        new Vector3(wTopo, hSup, 0.055f), rot, uvPrincipal);

                    // Ponta rasgada e chamuscada (mais estreita e escura).
                    float hInf = comp * 0.40f;
                    AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                        new Vector3(cx + (i % 2 == 0 ? -0.08f : 0.08f), -0.10f - hSup - hInf * 0.42f, zMid * 0.85f),
                        new Vector3(wTopo * 0.52f, hInf, 0.048f), rot * Quaternion.Euler(4f, 0f, i % 2 == 0 ? -5f : 5f), UvLonaChamusco);

                    // Resto de remendo (T1) ou resto rasgado da caveira branca (T2) na tira central.
                    if (i == 2)
                    {
                        AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                            new Vector3(cx, -0.10f - hSup * 0.55f, zMid * 0.55f + 0.036f),
                            new Vector3(wTopo * 0.72f, 0.44f, 0.035f), rot, uvDetalhe);
                    }
                }

                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(cores);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
            });
        }

        private static void AssarBauKenney(out Mesh malhaBase, out Mesh malhaTampa, out Vector3 posDobradica)
        {
            string caminhoFbx = PastaKenneyNavio + "chest.fbx";
            posDobradica = new Vector3(0f, 0.34f, -0.31f);

            var imp = AssetImporter.GetAtPath(caminhoFbx) as ModelImporter;
            bool eraLegivel = imp != null && imp.isReadable;
            if (imp != null && !eraLegivel)
            {
                imp.isReadable = true;
                imp.SaveAndReimport();
            }

            Vector3 dobradicaCalculada = posDobradica;
            var baseV = new List<Vector3>(128);
            var baseN = new List<Vector3>(128);
            var baseUv = new List<Vector2>(128);
            var baseC = new List<Color32>(128);
            var baseT = new List<int>(256);

            var lidV = new List<Vector3>(128);
            var lidN = new List<Vector3>(128);
            var lidUv = new List<Vector2>(128);
            var lidC = new List<Color32>(128);
            var lidT = new List<int>(256);

            bool sucesso = false;
            try
            {
                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);
                if (fbx != null)
                {
                    MeshFilter[] filtros = fbx.GetComponentsInChildren<MeshFilter>(true);
                    Matrix4x4 invRaiz = fbx.transform.worldToLocalMatrix;

                    // 1. Mede os limites globais do baú completo, da base e da tampa separada.
                    Vector3 minTotal = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                    Vector3 maxTotal = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                    Vector3 minLid = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                    Vector3 maxLid = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                    float maxBaseY = float.MinValue;
                    bool achouLid = false;
                    bool achouBase = false;

                    for (int f = 0; f < filtros.Length; f++)
                    {
                        Mesh sm = filtros[f].sharedMesh;
                        if (sm == null) continue;
                        Matrix4x4 m = invRaiz * filtros[f].transform.localToWorldMatrix;
                        bool ehLid = filtros[f].name.IndexOf("lid", StringComparison.OrdinalIgnoreCase) >= 0;
                        Vector3[] sv = sm.vertices;
                        for (int i = 0; i < sv.Length; i++)
                        {
                            Vector3 p = m.MultiplyPoint3x4(sv[i]);
                            minTotal = Vector3.Min(minTotal, p);
                            maxTotal = Vector3.Max(maxTotal, p);
                            if (ehLid)
                            {
                                achouLid = true;
                                minLid = Vector3.Min(minLid, p);
                                maxLid = Vector3.Max(maxLid, p);
                            }
                            else
                            {
                                achouBase = true;
                                if (p.y > maxBaseY) maxBaseY = p.y;
                            }
                        }
                    }

                    Vector3 dim = maxTotal - minTotal;
                    if (achouLid && achouBase && dim.x > 1e-4f && dim.y > 1e-4f && dim.z > 1e-4f)
                    {
                        float cx = (minTotal.x + maxTotal.x) * 0.5f;
                        float cz = (minTotal.z + maxTotal.z) * 0.5f;
                        float minY = minTotal.y;

                        // Detecta o lado do fecho (parte baixa saliente da tampa) para garantir que a frente olhe para +Z.
                        float limiteFechoY = minLid.y + (maxLid.y - minLid.y) * 0.25f;
                        float somaZFecho = 0f;
                        int cntFecho = 0;
                        for (int f = 0; f < filtros.Length; f++)
                        {
                            Mesh sm = filtros[f].sharedMesh;
                            if (sm == null || filtros[f].name.IndexOf("lid", StringComparison.OrdinalIgnoreCase) < 0) continue;
                            Matrix4x4 m = invRaiz * filtros[f].transform.localToWorldMatrix;
                            Vector3[] sv = sm.vertices;
                            for (int i = 0; i < sv.Length; i++)
                            {
                                Vector3 p = m.MultiplyPoint3x4(sv[i]);
                                if (p.y <= limiteFechoY) { somaZFecho += p.z; cntFecho++; }
                            }
                        }
                        bool inverterZ = cntFecho > 0 && (somaZFecho / cntFecho) < cz;

                        // Proporções exatas para encaixar no BoxCollider(0.98, 0.70, 0.66) do ContainerSaqueNavio.
                        float sx = 0.96f / dim.x;
                        float sy = 0.72f / dim.y;
                        float sz = 0.66f / dim.z;

                        // Dobradiça traseira: no topo real da base e na borda traseira (-Z) da tampa.
                        float zTraseiroLid = inverterZ ? -(maxLid.z - cz) : (minLid.z - cz);
                        dobradicaCalculada = new Vector3(0f, (maxBaseY - minY) * sy, zTraseiroLid * sz);

                        var branco = new Color32(255, 255, 255, 255);
                        for (int f = 0; f < filtros.Length; f++)
                        {
                            Mesh sm = filtros[f].sharedMesh;
                            if (sm == null) continue;
                            Matrix4x4 m = invRaiz * filtros[f].transform.localToWorldMatrix;
                            Matrix4x4 mn = m.inverse.transpose;
                            bool inverterWinding = m.determinant < 0f;
                            bool ehLid = filtros[f].name.IndexOf("lid", StringComparison.OrdinalIgnoreCase) >= 0;

                            Vector3[] sv = sm.vertices;
                            Vector3[] sn = sm.normals;
                            Vector2[] suv = sm.uv;
                            int[] st = sm.triangles;
                            bool temN = sn != null && sn.Length == sv.Length;
                            bool temUv = suv != null && suv.Length == sv.Length;

                            List<Vector3> dv = ehLid ? lidV : baseV;
                            List<Vector3> dn = ehLid ? lidN : baseN;
                            List<Vector2> duv = ehLid ? lidUv : baseUv;
                            List<Color32> dc = ehLid ? lidC : baseC;
                            List<int> dt = ehLid ? lidT : baseT;

                            int baseIdx = dv.Count;
                            for (int i = 0; i < sv.Length; i++)
                            {
                                Vector3 p = m.MultiplyPoint3x4(sv[i]);
                                float lx = (p.x - cx) * sx;
                                float ly = (p.y - minY) * sy;
                                float lz = (p.z - cz) * sz;
                                Vector3 n = temN ? mn.MultiplyVector(sn[i]) : Vector3.up;
                                if (inverterZ)
                                {
                                    lx = -lx;
                                    lz = -lz;
                                    n = new Vector3(-n.x, n.y, -n.z);
                                }
                                Vector3 local = new Vector3(lx, ly, lz);
                                if (ehLid) local -= dobradicaCalculada;

                                n = new Vector3(n.x / sx, n.y / sy, n.z / sz);
                                dv.Add(local);
                                dn.Add(n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up);
                                duv.Add(temUv ? suv[i] : UvMadeiraVerga);
                                dc.Add(branco);
                            }

                            for (int i = 0; i < st.Length; i += 3)
                            {
                                if (inverterWinding)
                                {
                                    dt.Add(baseIdx + st[i]);
                                    dt.Add(baseIdx + st[i + 2]);
                                    dt.Add(baseIdx + st[i + 1]);
                                }
                                else
                                {
                                    dt.Add(baseIdx + st[i]);
                                    dt.Add(baseIdx + st[i + 1]);
                                    dt.Add(baseIdx + st[i + 2]);
                                }
                            }
                        }

                        sucesso = baseV.Count > 0 && lidV.Count > 0;
                    }
                }
            }
            finally
            {
                if (imp != null && !eraLegivel)
                {
                    imp.isReadable = false;
                    imp.SaveAndReimport();
                }
            }

            if (!sucesso)
            {
                malhaBase = null;
                malhaTampa = null;
                return;
            }

            posDobradica = dobradicaCalculada;
            malhaBase = SalvarOuAtualizarMalhaAsset(PastaKenneyAssados + "BauKenney_Base.asset", "BauKenney_Base", mesh =>
            {
                mesh.SetVertices(baseV);
                mesh.SetNormals(baseN);
                mesh.SetUVs(0, baseUv);
                mesh.SetColors(baseC);
                mesh.SetTriangles(baseT, 0);
                mesh.RecalculateBounds();
            });
            malhaTampa = SalvarOuAtualizarMalhaAsset(PastaKenneyAssados + "BauKenney_Tampa.asset", "BauKenney_Tampa", mesh =>
            {
                mesh.SetVertices(lidV);
                mesh.SetNormals(lidN);
                mesh.SetUVs(0, lidUv);
                mesh.SetColors(lidC);
                mesh.SetTriangles(lidT, 0);
                mesh.RecalculateBounds();
            });
        }

        private static Mesh AssarEnxarcia(
            string nomeAsset,
            float xBase, float yBase, float zBaseCentro, float aberturaZBase,
            float xTopo, float yTopo, float zTopoCentro, float aberturaZTopo)
        {
            return SalvarOuAtualizarMalhaAsset(PastaKenneyAssados + nomeAsset + ".asset", nomeAsset, mesh =>
            {
                var verts = new List<Vector3>(192);
                var norms = new List<Vector3>(192);
                var uvs = new List<Vector2>(192);
                var cores = new List<Color32>(192);
                var tris = new List<int>(384);

                for (int lado = -1; lado <= 1; lado += 2)
                {
                    // 3 cabos verticais inclinados de cada lado (proa, centro, popa) + 4 enfrechates (degraus horizontais).
                    float[] frac = { -1f, 0f, 1f };
                    var bases = new Vector3[3];
                    var topos = new Vector3[3];
                    for (int i = 0; i < 3; i++)
                    {
                        bases[i] = new Vector3(lado * xBase, yBase, zBaseCentro + frac[i] * aberturaZBase);
                        topos[i] = new Vector3(lado * xTopo, yTopo, zTopoCentro + frac[i] * aberturaZTopo);
                        AdicionarSegmentoCorda(verts, norms, uvs, cores, tris, bases[i], topos[i], 0.026f, UvCorda);
                    }

                    // 4 degraus de corda no terço médio-alto (bem acima da cabeça do jogador no convés).
                    float[] ts = { 0.34f, 0.52f, 0.70f, 0.86f };
                    for (int t = 0; t < ts.Length; t++)
                    {
                        Vector3 a = Vector3.Lerp(bases[0], topos[0], ts[t]);
                        Vector3 b = Vector3.Lerp(bases[2], topos[2], ts[t]);
                        AdicionarSegmentoCorda(verts, norms, uvs, cores, tris, a, b, 0.018f, UvCorda);
                    }
                }

                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(cores);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
            });
        }

        // ---------- Primitivas geométricas sólidas (para remendos, vela rasgada e enxárcias) ----------

        private static void ConstruirVelaProceduralSolida(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color32> cores, List<int> tris,
            float largura, float altura, Vector2 uvPrincipal, Vector2 uvFaixa)
        {
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris, Vector3.zero, new Vector3(largura * 1.04f, 0.16f, 0.16f), Quaternion.identity, UvMadeiraVerga);
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris, new Vector3(0f, -altura * 0.5f, 0.35f), new Vector3(largura, altura * 0.94f, 0.08f), Quaternion.identity, uvPrincipal);
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris, new Vector3(0f, -altura * 0.68f, 0.40f), new Vector3(largura * 0.96f, 0.45f, 0.04f), Quaternion.identity, uvFaixa);
        }

        private static void AdicionarSegmentoCorda(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color32> cores, List<int> tris,
            Vector3 inicio, Vector3 fim, float raio, Vector2 uv)
        {
            Vector3 dir = fim - inicio;
            float comp = dir.magnitude;
            if (comp < 1e-4f) return;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, dir / comp);
            Vector3 centro = (inicio + fim) * 0.5f;
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris, centro, new Vector3(raio * 2f, comp, raio * 2f), rot, uv);
        }

        private static void AdicionarCaixaSolida(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color32> cores, List<int> tris,
            Vector3 centro, Vector3 tamanho, Quaternion rot, Vector2 uv)
        {
            float hx = tamanho.x * 0.5f;
            float hy = tamanho.y * 0.5f;
            float hz = tamanho.z * 0.5f;
            var branco = new Color32(255, 255, 255, 255);

            // 6 faces independentes (normais nítidas para o shading toon).
            AdicionarFaceQuad(verts, norms, uvs, cores, tris, centro, rot, uv, branco, Vector3.forward,
                new Vector3(-hx, -hy, hz), new Vector3(hx, -hy, hz), new Vector3(hx, hy, hz), new Vector3(-hx, hy, hz));
            AdicionarFaceQuad(verts, norms, uvs, cores, tris, centro, rot, uv, branco, Vector3.back,
                new Vector3(hx, -hy, -hz), new Vector3(-hx, -hy, -hz), new Vector3(-hx, hy, -hz), new Vector3(hx, hy, -hz));
            AdicionarFaceQuad(verts, norms, uvs, cores, tris, centro, rot, uv, branco, Vector3.right,
                new Vector3(hx, -hy, hz), new Vector3(hx, -hy, -hz), new Vector3(hx, hy, -hz), new Vector3(hx, hy, hz));
            AdicionarFaceQuad(verts, norms, uvs, cores, tris, centro, rot, uv, branco, Vector3.left,
                new Vector3(-hx, -hy, -hz), new Vector3(-hx, -hy, hz), new Vector3(-hx, hy, hz), new Vector3(-hx, hy, -hz));
            AdicionarFaceQuad(verts, norms, uvs, cores, tris, centro, rot, uv, branco, Vector3.up,
                new Vector3(-hx, hy, hz), new Vector3(hx, hy, hz), new Vector3(hx, hy, -hz), new Vector3(-hx, hy, -hz));
            AdicionarFaceQuad(verts, norms, uvs, cores, tris, centro, rot, uv, branco, Vector3.down,
                new Vector3(-hx, -hy, -hz), new Vector3(hx, -hy, -hz), new Vector3(hx, -hy, hz), new Vector3(-hx, -hy, hz));
        }

        private static void AdicionarFaceQuad(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color32> cores, List<int> tris,
            Vector3 centro, Quaternion rot, Vector2 uv, Color32 cor, Vector3 normalLocal,
            Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
        {
            int b = verts.Count;
            Vector3 n = (rot * normalLocal).normalized;
            verts.Add(centro + rot * p0);
            verts.Add(centro + rot * p1);
            verts.Add(centro + rot * p2);
            verts.Add(centro + rot * p3);
            for (int i = 0; i < 4; i++) { norms.Add(n); uvs.Add(uv); cores.Add(cor); }
            tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
            tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
        }

        // ---------- Helpers de instanciação Kenney (0 MeshCollider, material Jogo/Toon único) ----------

        private static GameObject InstanciarKenney(
            string nomeFbx, Transform pai, string nomeObj, Material mat,
            Vector3 posLocal, Vector3 rotEuler, Vector3 escalaLocal, bool sombra = true)
        {
            string caminho = PastaKenneyNavio + nomeFbx + ".fbx";
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
            if (fbx == null)
            {
                Debug.LogWarning($"{Marca} FBX Kenney não encontrado ({caminho}).");
                return null;
            }

            var inst = (GameObject)Object.Instantiate(fbx);
            inst.name = nomeObj;
            inst.transform.SetParent(pai, false);
            inst.transform.localPosition = posLocal;
            inst.transform.localRotation = Quaternion.Euler(rotEuler);
            inst.transform.localScale = escalaLocal;
            PrepararRenderizadoresSemColisor(inst, mat, sombra);
            return inst;
        }

        private static GameObject InstanciarKenneyNormalizadoBox(
            string nomeFbx, Transform pai, string nomeObj, Material mat,
            Vector3 tamanhoAlvo, Vector3 posLocal, Vector3 rotEuler, bool sombra = true)
        {
            string caminho = PastaKenneyNavio + nomeFbx + ".fbx";
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
            if (fbx == null) return null;

            var container = new GameObject(nomeObj);
            container.transform.SetParent(pai, false);
            container.transform.localPosition = posLocal;
            container.transform.localRotation = Quaternion.Euler(rotEuler);

            var corpo = (GameObject)Object.Instantiate(fbx);
            corpo.name = "Malha";
            corpo.transform.SetParent(container.transform, false);
            corpo.transform.localPosition = Vector3.zero;
            corpo.transform.localRotation = Quaternion.identity;
            corpo.transform.localScale = Vector3.one;
            PrepararRenderizadoresSemColisor(corpo, mat, sombra);

            Bounds b = LimitesLocaisNavio(container);
            float sx = b.size.x > 1e-4f ? tamanhoAlvo.x / b.size.x : 1f;
            float sy = b.size.y > 1e-4f ? tamanhoAlvo.y / b.size.y : 1f;
            float sz = b.size.z > 1e-4f ? tamanhoAlvo.z / b.size.z : 1f;
            corpo.transform.localScale = new Vector3(sx, sy, sz);

            Bounds b2 = LimitesLocaisNavio(container);
            corpo.transform.localPosition = new Vector3(-b2.center.x, -b2.min.y, -b2.center.z);
            return container;
        }

        private static GameObject InstanciarKenneyNormalizadoUniforme(
            string nomeFbx, Transform pai, string nomeObj, Material mat,
            float alvo, bool usarAlturaY, Vector3 posLocal, Vector3 rotEuler, bool sombra = true)
        {
            string caminho = PastaKenneyNavio + nomeFbx + ".fbx";
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
            if (fbx == null) return null;

            var container = new GameObject(nomeObj);
            container.transform.SetParent(pai, false);
            container.transform.localPosition = posLocal;
            container.transform.localRotation = Quaternion.Euler(rotEuler);

            var corpo = (GameObject)Object.Instantiate(fbx);
            corpo.name = "Malha";
            corpo.transform.SetParent(container.transform, false);
            corpo.transform.localPosition = Vector3.zero;
            corpo.transform.localRotation = Quaternion.identity;
            corpo.transform.localScale = Vector3.one;
            PrepararRenderizadoresSemColisor(corpo, mat, sombra);

            Bounds b = LimitesLocaisNavio(container);
            float referencia = usarAlturaY ? b.size.y : Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (referencia > 1e-4f)
                corpo.transform.localScale = Vector3.one * (alvo / referencia);

            Bounds b2 = LimitesLocaisNavio(container);
            corpo.transform.localPosition = new Vector3(-b2.center.x, -b2.min.y, -b2.center.z);
            return container;
        }

        /// <summary>
        /// Instancia bandeira/flâmula Kenney preservando o pivô original do poste em X=0, Z=0 (assenta apenas Y=0).
        /// </summary>
        private static GameObject InstanciarKenneyBandeira(
            string nomeFbx, Transform pai, string nomeObj, Material mat,
            float alturaAlvo, Vector3 posLocal, Vector3 rotEuler, bool sombra = false)
        {
            string caminho = PastaKenneyNavio + nomeFbx + ".fbx";
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
            if (fbx == null) return null;

            var container = new GameObject(nomeObj);
            container.transform.SetParent(pai, false);
            container.transform.localPosition = posLocal;
            container.transform.localRotation = Quaternion.Euler(rotEuler);

            var corpo = (GameObject)Object.Instantiate(fbx);
            corpo.name = "Malha";
            corpo.transform.SetParent(container.transform, false);
            corpo.transform.localPosition = Vector3.zero;
            corpo.transform.localRotation = Quaternion.identity;
            corpo.transform.localScale = Vector3.one;
            PrepararRenderizadoresSemColisor(corpo, mat, sombra);

            Bounds b = LimitesLocaisNavio(container);
            if (b.size.y > 1e-4f)
                corpo.transform.localScale = Vector3.one * (alturaAlvo / b.size.y);

            Bounds b2 = LimitesLocaisNavio(container);
            corpo.transform.localPosition = new Vector3(0f, -b2.min.y, 0f);
            return container;
        }

        private static GameObject InstanciarMalhaKenneyAsset(
            Mesh malha, Transform pai, string nomeObj, Material mat,
            Vector3 posLocal, Vector3 rotEuler, Vector3 escalaLocal, bool sombra = true)
        {
            var obj = new GameObject(nomeObj);
            obj.transform.SetParent(pai, false);
            obj.transform.localPosition = posLocal;
            obj.transform.localRotation = Quaternion.Euler(rotEuler);
            obj.transform.localScale = escalaLocal;
            obj.AddComponent<MeshFilter>().sharedMesh = malha;
            var r = obj.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            return obj;
        }

        private static void PrepararRenderizadoresSemColisor(GameObject obj, Material mat, bool sombra)
        {
            foreach (Collider c in obj.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            foreach (Renderer r in obj.GetComponentsInChildren<Renderer>(true))
            {
                if (mat != null)
                {
                    var filtro = r.GetComponent<MeshFilter>();
                    int slots = filtro != null && filtro.sharedMesh != null && filtro.sharedMesh.subMeshCount > 0
                        ? filtro.sharedMesh.subMeshCount
                        : Math.Max(1, r.sharedMaterials.Length);
                    var mats = new Material[slots];
                    for (int i = 0; i < slots; i++) mats[i] = mat;
                    r.sharedMaterials = mats;
                }
                r.shadowCastingMode = sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
        }

        private static Bounds LimitesLocaisNavio(GameObject raiz)
        {
            MeshFilter[] filtros = raiz.GetComponentsInChildren<MeshFilter>(true);
            Matrix4x4 invRaiz = raiz.transform.worldToLocalMatrix;
            bool tem = false;
            Bounds total = new Bounds(Vector3.zero, Vector3.zero);

            for (int f = 0; f < filtros.Length; f++)
            {
                Mesh m = filtros[f].sharedMesh;
                if (m == null) continue;
                Bounds mb = m.bounds;
                Matrix4x4 mat = invRaiz * filtros[f].transform.localToWorldMatrix;
                Vector3 c = mb.center;
                Vector3 e = mb.extents;

                for (int ix = -1; ix <= 1; ix += 2)
                for (int iy = -1; iy <= 1; iy += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    Vector3 canto = mat.MultiplyPoint3x4(c + new Vector3(e.x * ix, e.y * iy, e.z * iz));
                    if (!tem) { total = new Bounds(canto, Vector3.zero); tem = true; }
                    else total.Encapsulate(canto);
                }
            }

            return total;
        }

        // ---------- Helpers de instanciação KayKit (A7: HalloweenBits + MedievalHexagon, KayKit_Pirata.mat) ----------

        private static GameObject InstanciarKayKitNormalizadoUniforme(
            PacoteKayKit pacote, string nomeFbx, Transform pai, string nomeObj, Material matKayKit,
            float alvo, bool usarAlturaY, Vector3 posLocal, Vector3 rotEuler,
            bool sombra = false, bool camadaDetalhe = false)
        {
            GameObject fbx = ImportarPacotesKayKit.CarregarFbx(pacote, nomeFbx);
            if (fbx == null) return null;

            var container = new GameObject(nomeObj);
            container.transform.SetParent(pai, false);
            container.transform.localPosition = posLocal;
            container.transform.localRotation = Quaternion.Euler(rotEuler);

            var corpo = (GameObject)Object.Instantiate(fbx);
            corpo.name = "Malha";
            corpo.transform.SetParent(container.transform, false);
            corpo.transform.localPosition = Vector3.zero;
            corpo.transform.localRotation = Quaternion.identity;
            corpo.transform.localScale = Vector3.one;
            PrepararRenderizadoresSemColisor(corpo, matKayKit, sombra);

            Bounds b = LimitesLocaisNavio(container);
            float referencia = usarAlturaY ? b.size.y : Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (referencia > 1e-4f)
                corpo.transform.localScale = Vector3.one * (alvo / referencia);

            Bounds b2 = LimitesLocaisNavio(container);
            corpo.transform.localPosition = new Vector3(-b2.center.x, -b2.min.y, -b2.center.z);

            if (camadaDetalhe) DefinirCamadaRecursiva(container, RaizIlha.CamadaDetalhe);
            return container;
        }

        /// <summary>
        /// Instancia prop KayKit pendurado (ex.: lantern_hanging) ancorando o topo (max.y) no ponto local.
        /// </summary>
        private static GameObject InstanciarKayKitPendurado(
            PacoteKayKit pacote, string nomeFbx, Transform pai, string nomeObj, Material matKayKit,
            float alturaAlvo, Vector3 posTopoLocal, Vector3 rotEuler,
            bool sombra = false, bool camadaDetalhe = true)
        {
            GameObject fbx = ImportarPacotesKayKit.CarregarFbx(pacote, nomeFbx);
            if (fbx == null) return null;

            var container = new GameObject(nomeObj);
            container.transform.SetParent(pai, false);
            container.transform.localPosition = posTopoLocal;
            container.transform.localRotation = Quaternion.Euler(rotEuler);

            var corpo = (GameObject)Object.Instantiate(fbx);
            corpo.name = "Malha";
            corpo.transform.SetParent(container.transform, false);
            corpo.transform.localPosition = Vector3.zero;
            corpo.transform.localRotation = Quaternion.identity;
            corpo.transform.localScale = Vector3.one;
            PrepararRenderizadoresSemColisor(corpo, matKayKit, sombra);

            Bounds b = LimitesLocaisNavio(container);
            if (b.size.y > 1e-4f)
                corpo.transform.localScale = Vector3.one * (alturaAlvo / b.size.y);

            Bounds b2 = LimitesLocaisNavio(container);
            corpo.transform.localPosition = new Vector3(-b2.center.x, -b2.max.y, -b2.center.z);

            if (camadaDetalhe) DefinirCamadaRecursiva(container, RaizIlha.CamadaDetalhe);
            return container;
        }

        private static void DefinirCamadaRecursiva(GameObject obj, int camada)
        {
            obj.layer = camada;
            Transform t = obj.transform;
            for (int i = 0; i < t.childCount; i++)
                DefinirCamadaRecursiva(t.GetChild(i).gameObject, camada);
        }

        // ---------- Acabamentos decorativos Kenney + A7 KayKit + Tochas por Tier (0 colisores, 0 luzes reais) ----------

        private static void AdicionarPilhaBalasCanhao(Transform pai, string nome, Material matKenney, Vector3 posLocal)
        {
            var grupo = new GameObject(nome);
            grupo.transform.SetParent(pai, false);
            grupo.transform.localPosition = posLocal;

            // Pirâmide compacta de 4 balas de canhão (3 na base + 1 no topo), sem sombra para economizar GPU.
            const float d = 0.21f;
            Vector3[] pos =
            {
                new Vector3(-d * 0.55f, 0f, -d * 0.45f),
                new Vector3( d * 0.55f, 0f, -d * 0.45f),
                new Vector3( 0f,        0f,  d * 0.50f),
                new Vector3( 0f,        d * 0.78f, 0f),
            };
            for (int i = 0; i < pos.Length; i++)
                InstanciarKenneyNormalizadoUniforme("cannon-ball", grupo.transform, "Bala_" + i, matKenney,
                    alvo: 0.22f, usarAlturaY: false, pos[i], Vector3.zero, sombra: false);
        }

        private static void MontarDecoracaoTier1(
            Transform raiz, Material matKenney, Material matKayKit, List<Transform> excluirCombinacao)
        {
            var deco = new GameObject("Decoracao_T1");
            deco.transform.SetParent(raiz, false);

            // 1. Acabamentos Kenney: pilhas de balas perto dos 2 canhões + flâmula clara no gurupés.
            AdicionarPilhaBalasCanhao(deco.transform, "Balas_Bombordo", matKenney, new Vector3(-1.38f, YConvesNavio, 1.66f));
            AdicionarPilhaBalasCanhao(deco.transform, "Balas_Estibordo", matKenney, new Vector3(1.38f, YConvesNavio, 1.66f));
            InstanciarKenneyBandeira("flag-pennant", deco.transform, "FlamulaProa_T1", matKenney,
                alturaAlvo: 1.55f, new Vector3(0f, 2.58f, 6.75f), new Vector3(0f, 90f, 0f), sombra: false);

            // 2. A7 no convés (KayKit_Pirata.mat, sombra=false -> tudo combina em 1 único lote no CombinadorIlha!).
            // Barris, caixotes e sacos do MedievalHexagon na proa (encostados nas bordas, corredor livre).
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.MedievalHexagon, "barrel", deco.transform, "BarrilProa_A7",
                matKayKit, alvo: 0.72f, usarAlturaY: true, new Vector3(-1.05f, YConvesNavio, 2.85f), new Vector3(0f, 20f, 0f));
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.MedievalHexagon, "sack", deco.transform, "SacoProa_A7",
                matKayKit, alvo: 0.48f, usarAlturaY: true, new Vector3(-0.82f, YConvesNavio, 3.35f), new Vector3(0f, -35f, 0f),
                camadaDetalhe: true);
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.MedievalHexagon, "crate_A_big", deco.transform, "CaixoteProaGrande_A7",
                matKayKit, alvo: 0.64f, usarAlturaY: true, new Vector3(1.02f, YConvesNavio, 2.75f), new Vector3(0f, -18f, 0f));
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.MedievalHexagon, "crate_A_small", deco.transform, "CaixoteProaPequeno_A7",
                matKayKit, alvo: 0.42f, usarAlturaY: true, new Vector3(1.00f, YConvesNavio + 0.63f, 2.75f), new Vector3(0f, 14f, 0f),
                camadaDetalhe: true);

            // Caveiras, ossos e lanternas sem luz real (HalloweenBits, camada 8 Detalhe).
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.HalloweenBits, "skull", deco.transform, "CaveiraProa_A7",
                matKayKit, alvo: 0.28f, usarAlturaY: true, new Vector3(-1.05f, YConvesNavio + 0.71f, 2.85f), new Vector3(0f, 145f, 0f),
                camadaDetalhe: true);
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.HalloweenBits, "bone_A", deco.transform, "OssoProaA_A7",
                matKayKit, alvo: 0.44f, usarAlturaY: false, new Vector3(-0.55f, YConvesNavio, 3.65f), new Vector3(0f, 38f, 0f),
                camadaDetalhe: true);
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.HalloweenBits, "bone_B", deco.transform, "OssoProaB_A7",
                matKayKit, alvo: 0.40f, usarAlturaY: false, new Vector3(-0.28f, YConvesNavio, 3.92f), new Vector3(0f, -52f, 0f),
                camadaDetalhe: true);

            // Tombadilho T1: 2 lanternas apoiadas (sem luz real), caveira e osso.
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.HalloweenBits, "lantern_standing", deco.transform, "LanternaPopaBom_A7",
                matKayKit, alvo: 0.44f, usarAlturaY: true, new Vector3(-1.68f, YTombadilhoNavio, -4.45f), new Vector3(0f, 25f, 0f),
                camadaDetalhe: true);
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.HalloweenBits, "lantern_standing", deco.transform, "LanternaPopaEst_A7",
                matKayKit, alvo: 0.44f, usarAlturaY: true, new Vector3(1.68f, YTombadilhoNavio, -4.45f), new Vector3(0f, -25f, 0f),
                camadaDetalhe: true);
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.HalloweenBits, "skull", deco.transform, "CaveiraPopa_A7",
                matKayKit, alvo: 0.26f, usarAlturaY: true, new Vector3(1.52f, YTombadilhoNavio, -4.08f), new Vector3(0f, -40f, 0f),
                camadaDetalhe: true);
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.HalloweenBits, "bone_C", deco.transform, "OssoPopaC_A7",
                matKayKit, alvo: 0.44f, usarAlturaY: false, new Vector3(-1.42f, YTombadilhoNavio, -4.22f), new Vector3(0f, 64f, 0f),
                camadaDetalhe: true);
            InstanciarKayKitPendurado(PacoteKayKit.HalloweenBits, "lantern_hanging", deco.transform, "LanternaCabine_A7",
                matKayKit, alturaAlvo: 0.48f, new Vector3(0f, YTombadilhoNavio - 0.02f, -2.36f), Vector3.zero,
                camadaDetalhe: true);

            // 3. Tochas de parede acesas flanqueando a porta da cabine (FORA da combinação — chama/halo animados).
            AdicionarTochaParedeNavio(raiz, new Vector3(-0.78f, 2.38f, -2.50f), Quaternion.identity, "TochaParede_PopaBom", matKayKit, excluirCombinacao);
            AdicionarTochaParedeNavio(raiz, new Vector3(0.78f, 2.38f, -2.50f), Quaternion.identity, "TochaParede_PopaEst", matKayKit, excluirCombinacao);
        }

        private static void MontarDecoracaoTier2(
            Transform raiz, Material matKenney, Material matKayKit, List<Transform> excluirCombinacao)
        {
            var deco = new GameObject("Decoracao_T2");
            deco.transform.SetParent(raiz, false);

            // 1. Acabamentos Kenney T2: 2 bandeiras piratas inclinadas na popa, bote no costado, balas e flâmula de proa.
            InstanciarKenneyBandeira("flag-pirate", deco.transform, "BandeiraPopa_Bombordo", matKenney,
                alturaAlvo: 2.35f, new Vector3(-2.18f, 3.68f, -7.25f), new Vector3(0f, 90f, -16f), sombra: false);
            InstanciarKenneyBandeira("flag-pirate", deco.transform, "BandeiraPopa_Estibordo", matKenney,
                alturaAlvo: 2.35f, new Vector3(2.18f, 3.68f, -7.25f), new Vector3(0f, 90f, -16f), sombra: false);

            // Bote a remo pendurado no costado externo estibordo do tombadilho (área sem canhão, escada ou atirador).
            InstanciarKenneyNormalizadoUniforme("boat-row-small", deco.transform, "BoteSalvaVidas", matKenney,
                alvo: 2.35f, usarAlturaY: false, new Vector3(3.20f, 2.25f, -5.25f), new Vector3(0f, 0f, -14f), sombra: true);

            // Pilhas de balas perto dos 3 canhões.
            AdicionarPilhaBalasCanhao(deco.transform, "Balas_EstProa", matKenney, new Vector3(2.08f, YConvesNavio, 3.02f));
            AdicionarPilhaBalasCanhao(deco.transform, "Balas_EstPopa", matKenney, new Vector3(2.08f, YConvesNavio, -0.82f));
            AdicionarPilhaBalasCanhao(deco.transform, "Balas_BomCentro", matKenney, new Vector3(-2.08f, YConvesNavio, 0.92f));

            // Caixote de garrafas e garrafa solta no canto estibordo do tombadilho (longe do Atirador em x=-1.95).
            InstanciarKenneyNormalizadoUniforme("crate-bottles", deco.transform, "CaixoteGarrafas_Tomb", matKenney,
                alvo: 0.72f, usarAlturaY: true, new Vector3(1.82f, YTombadilhoNavio, -6.55f), new Vector3(0f, -28f, 0f), sombra: false);
            InstanciarKenneyNormalizadoUniforme("bottle-large", deco.transform, "Garrafa_Tomb", matKenney,
                alvo: 0.34f, usarAlturaY: true, new Vector3(1.72f, YTombadilhoNavio, -5.82f), new Vector3(0f, 15f, 0f), sombra: false);

            // Flâmula pirata preta cravada na ponta do gurupés da proa.
            InstanciarKenneyBandeira("flag-pirate-pennant", deco.transform, "FlamulaProa_T2", matKenney,
                alturaAlvo: 1.75f, new Vector3(0f, 2.58f, 8.60f), new Vector3(0f, 90f, 0f), sombra: false);

            // 2. A7 no convés do T2 (KayKit_Pirata.mat, sombra=false -> tudo combina em 1 único lote!).
            // Peça de destaque única do T2 (no máximo 1): caixão decorado com esqueleto atrás do baú no tombadilho.
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.HalloweenBits, "coffin_decorated", deco.transform, "CaixaoPirata_Destaque",
                matKayKit, alvo: 1.85f, usarAlturaY: false, new Vector3(-0.25f, YTombadilhoNavio, -6.48f), new Vector3(0f, 86f, 0f));

            // Poste de caveira ameaçador na proa + caveiras e ossos (HalloweenBits).
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.HalloweenBits, "post_skull", deco.transform, "PosteCaveiraProa_A7",
                matKayKit, alvo: 1.38f, usarAlturaY: true, new Vector3(-1.05f, YConvesNavio, 4.95f), new Vector3(0f, 22f, 0f));
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.HalloweenBits, "skull", deco.transform, "CaveiraProa_A7",
                matKayKit, alvo: 0.30f, usarAlturaY: true, new Vector3(1.15f, YConvesNavio + 0.77f, 4.35f), new Vector3(0f, -145f, 0f),
                camadaDetalhe: true);
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.HalloweenBits, "skull", deco.transform, "CaveiraPopa_A7",
                matKayKit, alvo: 0.28f, usarAlturaY: true, new Vector3(0.70f, YTombadilhoNavio, -6.42f), new Vector3(0f, -25f, 0f),
                camadaDetalhe: true);
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.HalloweenBits, "bone_A", deco.transform, "OssoProaA_A7",
                matKayKit, alvo: 0.46f, usarAlturaY: false, new Vector3(-0.62f, YConvesNavio, 5.25f), new Vector3(0f, 40f, 0f),
                camadaDetalhe: true);
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.HalloweenBits, "bone_B", deco.transform, "OssoProaB_A7",
                matKayKit, alvo: 0.42f, usarAlturaY: false, new Vector3(-0.28f, YConvesNavio, 5.55f), new Vector3(0f, -48f, 0f),
                camadaDetalhe: true);
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.HalloweenBits, "bone_C", deco.transform, "OssoPopaC_A7",
                matKayKit, alvo: 0.46f, usarAlturaY: false, new Vector3(0.22f, YTombadilhoNavio, -5.92f), new Vector3(0f, 72f, 0f),
                camadaDetalhe: true);

            // Lanternas sem luz real no tombadilho e sob a borda da cabine (HalloweenBits, camada 8).
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.HalloweenBits, "lantern_standing", deco.transform, "LanternaPopaBom_A7",
                matKayKit, alvo: 0.46f, usarAlturaY: true, new Vector3(-2.05f, YTombadilhoNavio, -6.70f), new Vector3(0f, 20f, 0f),
                camadaDetalhe: true);
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.HalloweenBits, "lantern_standing", deco.transform, "LanternaPopaEst_A7",
                matKayKit, alvo: 0.46f, usarAlturaY: true, new Vector3(2.05f, YTombadilhoNavio, -6.70f), new Vector3(0f, -20f, 0f),
                camadaDetalhe: true);
            InstanciarKayKitPendurado(PacoteKayKit.HalloweenBits, "lantern_hanging", deco.transform, "LanternaCabineBom_A7",
                matKayKit, alturaAlvo: 0.50f, new Vector3(-0.65f, YTombadilhoNavio - 0.02f, -2.58f), Vector3.zero,
                camadaDetalhe: true);
            InstanciarKayKitPendurado(PacoteKayKit.HalloweenBits, "lantern_hanging", deco.transform, "LanternaCabineEst_A7",
                matKayKit, alturaAlvo: 0.50f, new Vector3(0.65f, YTombadilhoNavio - 0.02f, -2.58f), Vector3.zero,
                camadaDetalhe: true);

            // Barris, caixotes e sacos do MedievalHexagon na proa (encostados nas amuradas, corredor livre).
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.MedievalHexagon, "barrel", deco.transform, "BarrilProa1_A7",
                matKayKit, alvo: 0.78f, usarAlturaY: true, new Vector3(1.15f, YConvesNavio, 4.35f), new Vector3(0f, -15f, 0f));
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.MedievalHexagon, "barrel", deco.transform, "BarrilProa2_A7",
                matKayKit, alvo: 0.72f, usarAlturaY: true, new Vector3(1.42f, YConvesNavio, 3.65f), new Vector3(0f, 34f, 0f));
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.MedievalHexagon, "crate_A_big", deco.transform, "CaixoteProaA_A7",
                matKayKit, alvo: 0.68f, usarAlturaY: true, new Vector3(-1.18f, YConvesNavio, 4.15f), new Vector3(0f, 16f, 0f));
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.MedievalHexagon, "crate_A_small", deco.transform, "CaixoteProaPeq_A7",
                matKayKit, alvo: 0.44f, usarAlturaY: true, new Vector3(-1.16f, YConvesNavio + 0.67f, 4.15f), new Vector3(0f, -12f, 0f),
                camadaDetalhe: true);
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.MedievalHexagon, "crate_B_big", deco.transform, "CaixoteProaB_A7",
                matKayKit, alvo: 0.62f, usarAlturaY: true, new Vector3(0.92f, YConvesNavio, 5.05f), new Vector3(0f, -28f, 0f));
            InstanciarKayKitNormalizadoUniforme(PacoteKayKit.MedievalHexagon, "sack", deco.transform, "SacoProa_A7",
                matKayKit, alvo: 0.50f, usarAlturaY: true, new Vector3(0.78f, YConvesNavio, 4.45f), new Vector3(0f, 42f, 0f),
                camadaDetalhe: true);

            // 3. Tochas de parede acesas flanqueando a porta da cabine (FORA da combinação — chama/halo animados).
            AdicionarTochaParedeNavio(raiz, new Vector3(-0.88f, 2.42f, -2.72f), Quaternion.identity, "TochaParede_PopaBom", matKayKit, excluirCombinacao);
            AdicionarTochaParedeNavio(raiz, new Vector3(0.88f, 2.42f, -2.72f), Quaternion.identity, "TochaParede_PopaEst", matKayKit, excluirCombinacao);
        }

        private static void AdicionarTochaParedeNavio(
            Transform raiz, Vector3 posLocal, Quaternion rotLocal, string nome, Material matKayKit, List<Transform> excluirCombinacao)
        {
            GameObject tocha = MontarTochas.InstanciarTochaParede(raiz, posLocal, rotLocal, acesa: true, nome);
            if (tocha == null) return;

            // Unifica o suporte da tocha no mesmo KayKit_Pirata.mat do navio (sem alterar halo nem partículas).
            if (matKayKit != null)
            {
                foreach (MeshRenderer mr in tocha.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Material atual = mr.sharedMaterial;
                    if (atual != null && atual.shader != null && atual.shader.name == "Jogo/Toon")
                        mr.sharedMaterial = matKayKit;
                }
            }

            if (excluirCombinacao != null)
                excluirCombinacao.Add(tocha.transform);
        }
    }
}
