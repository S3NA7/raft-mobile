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

        private struct PontoPortinhola
        {
            public Vector3 PosicaoExterna;
            public int Lado;
            public float AnguloY;
        }

        private struct TrianguloCasco
        {
            public Vector3 P0, P1, P2;
            public Vector3 N0, N1, N2;
            public Vector2 Uv0, Uv1, Uv2;
            public Vector3 NormalFace;
        }

        private struct VerticeFatia
        {
            public Vector3 Pos;
            public Vector3 Norm;
        }

        private struct MalhasKenneyNavio
        {
            public Mesh CascoMadeiraT1;
            public Mesh CascoDetalhesT1;
            public Mesh ConvesMadeiraT1;
            public Vector3 PontaGurupesT1;
            public List<PontoPortinhola> PortinholasLateraisT1;

            public Mesh CascoMadeiraT2;
            public Mesh CascoDetalhesT2;
            public Mesh ConvesMadeiraT2;
            public Vector3 PontaGurupesT2;
            public List<PontoPortinhola> PortinholasLateraisT2;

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
            public bool InverterZCanhaoDeco;
        }

        // Escala de tábuas do casco (idêntica à madeira da jangada e do convés: 4 tábuas de 0,34 m = 1,36 m por ciclo V).
        private const float AlturaTabuaCasco = 0.34f;
        private const float AlturaCicloCasco = AlturaTabuaCasco * 4f;
        private const float EscalaUMadeiraCasco = 2.85f;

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

        // ---------- Assamento das malhas Kenney (cascos em tábuas pintadas, frisos, portinholas, velas, baú e enxárcias) ----------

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
                out m.CascoMadeiraT1,
                out m.CascoDetalhesT1,
                out m.ConvesMadeiraT1,
                out m.PontaGurupesT1,
                out m.PortinholasLateraisT1);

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
                out m.CascoMadeiraT2,
                out m.CascoDetalhesT2,
                out m.ConvesMadeiraT2,
                out m.PontaGurupesT2,
                out m.PortinholasLateraisT2);

            // Remove assets obsoletos da geração anterior (substituídos por _CascoMadeira e _CascoDetalhes).
            RemoverAssetSeExistir(PastaKenneyAssados + "NavioT1_CascoKenney.asset");
            RemoverAssetSeExistir(PastaKenneyAssados + "NavioT2_CascoKenney.asset");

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
            m.InverterZCanhaoDeco = DetectarInversaoZCanhao(PastaKenneyNavio + "cannon.fbx");

            return m;
        }

        private static void RemoverAssetSeExistir(string caminhoAsset)
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(caminhoAsset) != null)
                AssetDatabase.DeleteAsset(caminhoAsset);
        }

        // ---------- Assamento dos cascos curvos Kenney (A4 + A8-06: tábuas pintadas MadeiraJangada + frisos + portinholas) ----------

        private struct VerticeRawCasco
        {
            public Vector3 Pos;
            public Vector3 Norm;
            public Vector2 Uv;
        }

        // Faixas verticais para fatiamento do casco (cada ciclo de 1,36 m = 4 tábuas de 0,34 m em MadeiraCor.png, wrapV=Clamp).
        // Os cortes extras em -0,10 e +0,58 ficam DENTRO dos ciclos (t=0,75 e t=0,25) para nitidez da faixa molhada sem emenda na textura.
        private static readonly (float yMin, float yMax, float yCicloBase)[] IntervalosFatiaCasco =
        {
            (-2.48f, -1.12f, -2.48f),
            (-1.12f, -0.10f, -1.12f),
            (-0.10f,  0.24f, -1.12f),
            ( 0.24f,  0.58f,  0.24f),
            ( 0.58f,  1.60f,  0.24f),
            ( 1.60f,  2.96f,  1.60f),
            ( 2.96f,  4.32f,  2.96f),
        };

        private static void AssarCascoEConvesKenney(
            string nomeFbx, string prefixoAsset,
            float sx, float sz,
            float zPopaConvesOrig, float zQuebraProaOrig, float zBicoProaOrig,
            float zPopaTombOrig, float zTopoEscadaTombOrig,
            bool ehTier2,
            out Mesh malhaCascoMadeira, out Mesh malhaCascoDetalhes, out Mesh malhaConves,
            out Vector3 pontaGurupes, out List<PontoPortinhola> portinholasLaterais)
        {
            string caminhoFbx = PastaKenneyNavio + nomeFbx + ".fbx";
            var imp = AssetImporter.GetAtPath(caminhoFbx) as ModelImporter;
            bool eraLegivel = imp != null && imp.isReadable;
            if (imp != null && !eraLegivel)
            {
                imp.isReadable = true;
                imp.SaveAndReimport();
            }

            var trisCasco = new List<TrianguloCasco>(2048);
            bool extraiu = false;

            try
            {
                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);
                if (fbx != null)
                {
                    extraiu = ExtrairTriangulosCascoKenneySemMastros(fbx, sx, sz, ehTier2, trisCasco);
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

            portinholasLaterais = new List<PontoPortinhola>(8);
            pontaGurupes = new Vector3(0f, 2.52f, (zBicoProaOrig - ZEmbarqueKenneyOrig) * sz + 0.90f);

            if (extraiu && trisCasco.Count > 0)
            {
                var madVerts = new List<Vector3>(4096);
                var madNorms = new List<Vector3>(4096);
                var madUvs = new List<Vector2>(4096);
                var madCores = new List<Color32>(4096);
                var madTris = new List<int>(8192);

                var detVerts = new List<Vector3>(1536);
                var detNorms = new List<Vector3>(1536);
                var detUvs = new List<Vector2>(1536);
                var detCores = new List<Color32>(1536);
                var detTris = new List<int>(3072);

                float xMeioLarg = 1.98f * sx;
                float zPopaConves = (zPopaConvesOrig - ZEmbarqueKenneyOrig) * sz;
                float zQuebraProa = (zQuebraProaOrig - ZEmbarqueKenneyOrig) * sz;

                // 1. Separa a madeira do casco Kenney (recebe MadeiraJangada.mat em tábuas fatiadas com UV em metros e faixa molhada)
                //    dos detalhes não-madeira (vidros das janelas, porta escura da cabine e ferragens em NavioKenney.mat).
                EmitirCascoFatiadoEmTabuas(
                    trisCasco, sx, xMeioLarg, zPopaConves, zQuebraProa, ehTier2,
                    madVerts, madNorms, madUvs, madCores, madTris,
                    detVerts, detNorms, detUvs, detCores, detTris);

                // 2. Sobre-amurada em tábuas pintadas (madVerts) + portinholas superiores, cabeços e escotilha (detVerts).
                AdicionarDetalhesCombateCasco(
                    madVerts, madNorms, madUvs, madCores, madTris,
                    detVerts, detNorms, detUvs, detCores, detTris,
                    sx, sz, zPopaConvesOrig, zQuebraProaOrig, ehTier2);

                // 3. A8-06: frisos coloridos ao longo da amurada e proa (dourado no T1, vermelho no T2), contorno no castelo
                //    de popa, cintado inferior, roda de proa + gurupés real e portinholas laterais no costado (deslocamento >= 3,5 cm).
                AdicionarFrisosPortinholasEGurupes(
                    trisCasco, sx, sz, zPopaConvesOrig, zQuebraProaOrig, ehTier2,
                    madVerts, madNorms, madUvs, madCores, madTris,
                    detVerts, detNorms, detUvs, detCores, detTris,
                    out pontaGurupes, portinholasLaterais);

                malhaCascoMadeira = SalvarOuAtualizarMalhaAsset(
                    PastaKenneyAssados + prefixoAsset + "_CascoMadeira.asset",
                    prefixoAsset + "_CascoMadeira",
                    mesh =>
                    {
                        mesh.indexFormat = madVerts.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                        mesh.SetVertices(madVerts);
                        mesh.SetNormals(madNorms);
                        mesh.SetUVs(0, madUvs);
                        mesh.SetColors(madCores);
                        mesh.SetTriangles(madTris, 0);
                        mesh.RecalculateTangents();
                        mesh.RecalculateBounds();
                    });

                malhaCascoDetalhes = detTris.Count >= 3
                    ? SalvarOuAtualizarMalhaAsset(
                        PastaKenneyAssados + prefixoAsset + "_CascoDetalhes.asset",
                        prefixoAsset + "_CascoDetalhes",
                        mesh =>
                        {
                            mesh.indexFormat = detVerts.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                            mesh.SetVertices(detVerts);
                            mesh.SetNormals(detNorms);
                            mesh.SetUVs(0, detUvs);
                            mesh.SetColors(detCores);
                            mesh.SetTriangles(detTris, 0);
                            mesh.RecalculateBounds();
                        })
                    : null;
            }
            else
            {
                malhaCascoMadeira = null;
                malhaCascoDetalhes = null;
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

        private static bool ExtrairTriangulosCascoKenneySemMastros(
            GameObject fbx, float sx, float sz, bool ehTier2,
            List<TrianguloCasco> outTris)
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

            // 3. Converte os triângulos válidos para o espaço do prefab do navio (excluindo mastros e pisos do convés/tombadilho).
            for (int t = 0; t < rawTris.Count; t += 3)
            {
                int i0 = rawTris[t];
                int i1 = rawTris[t + 1];
                int i2 = rawTris[t + 2];

                int comp = RaizUf(paiUf, idPosPorVert[i0]);
                if (compDescartado.Contains(comp)) continue;

                Vector3 p0Orig = rawVerts[i0].Pos;
                Vector3 p1Orig = rawVerts[i1].Pos;
                Vector3 p2Orig = rawVerts[i2].Pos;

                Vector3 faceNormOrig = Vector3.Cross(p1Orig - p0Orig, p2Orig - p0Orig);
                if (faceNormOrig.sqrMagnitude > 1e-10f)
                {
                    faceNormOrig.Normalize();
                    if (faceNormOrig.y > 0.88f)
                    {
                        float cx = (p0Orig.x + p1Orig.x + p2Orig.x) / 3f;
                        float cz = (p0Orig.z + p1Orig.z + p2Orig.z) / 3f;
                        bool pisoConves = Mathf.Abs(p0Orig.y - YConvesKenneyOrig) < 0.04f
                            && Mathf.Abs(p1Orig.y - YConvesKenneyOrig) < 0.04f
                            && Mathf.Abs(p2Orig.y - YConvesKenneyOrig) < 0.04f
                            && Mathf.Abs(cx) < 1.88f;
                        bool pisoTomb = Mathf.Abs(p0Orig.y - YTombKenneyOrig) < 0.04f
                            && Mathf.Abs(p1Orig.y - YTombKenneyOrig) < 0.04f
                            && Mathf.Abs(p2Orig.y - YTombKenneyOrig) < 0.04f
                            && Mathf.Abs(cx) < 1.88f
                            && cz < -2.20f;
                        if (pisoConves || pisoTomb) continue;
                    }
                }

                TransformarVerticeCasco(rawVerts[i0], sx, sz, out Vector3 p0, out Vector3 n0);
                TransformarVerticeCasco(rawVerts[i1], sx, sz, out Vector3 p1, out Vector3 n1);
                TransformarVerticeCasco(rawVerts[i2], sx, sz, out Vector3 p2, out Vector3 n2);

                Vector3 fn = Vector3.Cross(p1 - p0, p2 - p0);
                if (fn.sqrMagnitude < 1e-10f) continue;
                fn.Normalize();

                outTris.Add(new TrianguloCasco
                {
                    P0 = p0, P1 = p1, P2 = p2,
                    N0 = n0, N1 = n1, N2 = n2,
                    Uv0 = rawVerts[i0].Uv, Uv1 = rawVerts[i1].Uv, Uv2 = rawVerts[i2].Uv,
                    NormalFace = fn,
                });
            }

            return outTris.Count > 0;
        }

        private static void TransformarVerticeCasco(VerticeRawCasco rv, float sx, float sz, out Vector3 pos, out Vector3 norm)
        {
            float x = rv.Pos.x * sx;
            float z = (rv.Pos.z - ZEmbarqueKenneyOrig) * sz;
            float syLocal = rv.Pos.y <= YConvesKenneyOrig ? EscalaYAbaixoConves : EscalaYAcimaConves;
            float y = rv.Pos.y <= YConvesKenneyOrig
                ? YConvesNavio - (YConvesKenneyOrig - rv.Pos.y) * EscalaYAbaixoConves
                : YConvesNavio + (rv.Pos.y - YConvesKenneyOrig) * EscalaYAcimaConves;

            Vector3 n = new Vector3(rv.Norm.x / sx, rv.Norm.y / syLocal, rv.Norm.z / sz);
            pos = new Vector3(x, y, z);
            norm = n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up;
        }

        /// <summary>
        /// Separa o casco Kenney em tábuas pintadas (<c>MadeiraJangada.mat</c>, com fatiamento horizontal para
        /// respeitar <c>wrapV = Clamp</c>, UV em metros sem esticar na curva da proa e faixa molhada escura na
        /// linha d'água) e detalhes originais não-madeira (vidros, porta escura e ferragens em <c>NavioKenney.mat</c>).
        /// </summary>
        private static void EmitirCascoFatiadoEmTabuas(
            List<TrianguloCasco> trisCasco, float sx, float xMeioLarg, float zPopaConves, float zQuebraProa, bool ehTier2,
            List<Vector3> madVerts, List<Vector3> madNorms, List<Vector2> madUvs, List<Color32> madCores, List<int> madTris,
            List<Vector3> detVerts, List<Vector3> detNorms, List<Vector2> detUvs, List<Color32> detCores, List<int> detTris)
        {
            var branco = new Color32(255, 255, 255, 255);
            var poliIn = new List<VerticeFatia>(6);
            var poliTmp = new List<VerticeFatia>(6);
            var poliOut = new List<VerticeFatia>(6);

            for (int t = 0; t < trisCasco.Count; t++)
            {
                TrianguloCasco tri = trisCasco[t];
                Vector2 uvMed = (tri.Uv0 + tri.Uv1 + tri.Uv2) / 3f;

                // No colormap.png do Kenney Pirate Kit (8×4, v=0 na base), as 3 colunas de madeira ficam em v < 0,27 e u >= 0,62.
                // Janelas azuis (u ~ 0,44), porta/aro escuro (u < 0,125) e ferragens continuam em NavioKenney.mat.
                bool ehMadeira = uvMed.y < 0.27f && uvMed.x >= 0.620f;
                if (!ehMadeira)
                {
                    int b = detVerts.Count;
                    detVerts.Add(tri.P0); detVerts.Add(tri.P1); detVerts.Add(tri.P2);
                    detNorms.Add(tri.N0); detNorms.Add(tri.N1); detNorms.Add(tri.N2);
                    detUvs.Add(tri.Uv0); detUvs.Add(tri.Uv1); detUvs.Add(tri.Uv2);
                    detCores.Add(branco); detCores.Add(branco); detCores.Add(branco);
                    detTris.Add(b); detTris.Add(b + 1); detTris.Add(b + 2);
                    continue;
                }

                // Bloco 5 (caramelo) ou 7 (bege) = acabamento/corrimão/degraus; bloco 6 (mogno) = costado principal.
                bool ehMadeiraClara = uvMed.x < 0.750f || uvMed.x >= 0.875f;
                Vector3 fn = tri.NormalFace;

                // Caso A: faces quase horizontais (degraus das escadas, topos de amurada, plataforma lateral).
                if (Mathf.Abs(fn.y) > 0.72f)
                {
                    EmitirTrianguloMadeiraHorizontal(
                        tri, sx, xMeioLarg, zPopaConves, zQuebraProa, ehTier2, ehMadeiraClara, t,
                        madVerts, madNorms, madUvs, madCores, madTris);
                    continue;
                }

                // Caso B: faces verticais/inclinadas (costado, proa curva, castelo de popa, espelho de popa, cabine).
                float minY = Mathf.Min(tri.P0.y, Mathf.Min(tri.P1.y, tri.P2.y));
                float maxY = Mathf.Max(tri.P0.y, Mathf.Max(tri.P1.y, tri.P2.y));
                float minX = Mathf.Min(tri.P0.x, Mathf.Min(tri.P1.x, tri.P2.x));
                float maxX = Mathf.Max(tri.P0.x, Mathf.Max(tri.P1.x, tri.P2.x));
                float cx = (tri.P0.x + tri.P1.x + tri.P2.x) / 3f;
                bool transversal = Mathf.Abs(fn.x) <= 0.28f || (minX < -0.08f && maxX > 0.08f);

                for (int k = 0; k < IntervalosFatiaCasco.Length; k++)
                {
                    var faixa = IntervalosFatiaCasco[k];
                    if (maxY <= faixa.yMin + 1e-4f || minY >= faixa.yMax - 1e-4f) continue;

                    poliIn.Clear();
                    poliIn.Add(new VerticeFatia { Pos = tri.P0, Norm = tri.N0 });
                    poliIn.Add(new VerticeFatia { Pos = tri.P1, Norm = tri.N1 });
                    poliIn.Add(new VerticeFatia { Pos = tri.P2, Norm = tri.N2 });

                    RecortarPoligonoEmY(poliIn, faixa.yMin, manterAcima: true, poliTmp);
                    if (poliTmp.Count < 3) continue;
                    RecortarPoligonoEmY(poliTmp, faixa.yMax, manterAcima: false, poliOut);
                    if (poliOut.Count < 3) continue;

                    int baseIdx = madVerts.Count;
                    for (int i = 0; i < poliOut.Count; i++)
                    {
                        VerticeFatia vf = poliOut[i];
                        float u = transversal
                            ? (vf.Pos.x / EscalaUMadeiraCasco)
                            : ((cx >= 0f ? 1f : -1f) * ComprimentoArcoBordo(vf.Pos.x, vf.Pos.z, xMeioLarg, zPopaConves, zQuebraProa) / EscalaUMadeiraCasco);

                        float tCiclo = Mathf.Clamp01((vf.Pos.y - faixa.yCicloBase) / AlturaCicloCasco);
                        float v = Mathf.Lerp(0.004f, 0.996f, tCiclo);

                        madVerts.Add(vf.Pos);
                        madNorms.Add(vf.Norm);
                        madUvs.Add(new Vector2(u, v));
                        madCores.Add(CorMadeiraCasco(vf.Pos.y, fn, ehTier2, ehMadeiraClara, k));
                    }

                    for (int i = 1; i < poliOut.Count - 1; i++)
                    {
                        Vector3 e1 = poliOut[i].Pos - poliOut[0].Pos;
                        Vector3 e2 = poliOut[i + 1].Pos - poliOut[0].Pos;
                        if (Vector3.Cross(e1, e2).sqrMagnitude < 1e-10f) continue;
                        madTris.Add(baseIdx);
                        madTris.Add(baseIdx + i);
                        madTris.Add(baseIdx + i + 1);
                    }
                }
            }
        }

        private static void EmitirTrianguloMadeiraHorizontal(
            TrianguloCasco tri, float sx, float xMeioLarg, float zPopaConves, float zQuebraProa,
            bool ehTier2, bool ehMadeiraClara, int indiceTri,
            List<Vector3> madVerts, List<Vector3> madNorms, List<Vector2> madUvs, List<Color32> madCores, List<int> madTris)
        {
            float minX = Mathf.Min(tri.P0.x, Mathf.Min(tri.P1.x, tri.P2.x));
            float maxX = Mathf.Max(tri.P0.x, Mathf.Max(tri.P1.x, tri.P2.x));
            float minZ = Mathf.Min(tri.P0.z, Mathf.Min(tri.P1.z, tri.P2.z));
            float maxZ = Mathf.Max(tri.P0.z, Mathf.Max(tri.P1.z, tri.P2.z));
            float spanX = maxX - minX;
            float spanZ = maxZ - minZ;
            float cx = (tri.P0.x + tri.P1.x + tri.P2.x) / 3f;
            float cz = (tri.P0.z + tri.P1.z + tri.P2.z) / 3f;

            bool correEmX = spanX > spanZ * 1.15f || (cz < zPopaConves + 0.25f && Mathf.Abs(cx) < 1.85f * sx);
            int idxFaixa = Mathf.Abs(Mathf.FloorToInt((correEmX ? cz : cx) / AlturaTabuaCasco) + indiceTri) & 3;
            var faixa = FaixasMadeiraJangada[idxFaixa];

            int baseIdx = madVerts.Count;
            Vector3[] ps = { tri.P0, tri.P1, tri.P2 };
            Vector3[] ns = { tri.N0, tri.N1, tri.N2 };

            for (int i = 0; i < 3; i++)
            {
                Vector3 p = ps[i];
                float u, tV;
                if (correEmX)
                {
                    u = p.x / EscalaUMadeiraCasco;
                    tV = spanZ > 1e-4f ? Mathf.Clamp01((p.z - minZ) / Mathf.Max(AlturaTabuaCasco, spanZ)) : 0.5f;
                }
                else
                {
                    u = ComprimentoArcoBordo(p.x, p.z, xMeioLarg, zPopaConves, zQuebraProa) / EscalaUMadeiraCasco;
                    tV = spanX > 1e-4f ? Mathf.Clamp01((p.x - minX) / Mathf.Max(AlturaTabuaCasco, spanX)) : 0.5f;
                }

                madVerts.Add(p);
                madNorms.Add(ns[i]);
                madUvs.Add(new Vector2(u, Mathf.Lerp(faixa.v0, faixa.v1, tV)));
                madCores.Add(CorMadeiraCasco(p.y, tri.NormalFace, ehTier2, ehMadeiraClara, idxFaixa));
            }

            madTris.Add(baseIdx);
            madTris.Add(baseIdx + 1);
            madTris.Add(baseIdx + 2);
        }

        /// <summary>
        /// Comprimento de arco aproximado em metros ao longo do contorno horizontal do casco (reto no meio,
        /// distância euclidiana real na diagonal da proa e eventual afilamento de popa): evita esticar tábuas na proa.
        /// </summary>
        private static float ComprimentoArcoBordo(float x, float z, float xMeioLarg, float zPopaConves, float zQuebraProa)
        {
            if (z > zQuebraProa)
            {
                float dz = z - zQuebraProa;
                float dx = Mathf.Max(0f, xMeioLarg - Mathf.Abs(x));
                return zQuebraProa + Mathf.Sqrt(dz * dz + dx * dx);
            }
            if (z < zPopaConves)
            {
                float dz = zPopaConves - z;
                float dx = Mathf.Max(0f, xMeioLarg - Mathf.Abs(x));
                return zPopaConves - Mathf.Sqrt(dz * dz + dx * dx);
            }
            return z;
        }

        private static void RecortarPoligonoEmY(List<VerticeFatia> entrada, float yPlano, bool manterAcima, List<VerticeFatia> saida)
        {
            saida.Clear();
            int n = entrada.Count;
            if (n < 3) return;

            for (int i = 0; i < n; i++)
            {
                VerticeFatia a = entrada[i];
                VerticeFatia b = entrada[(i + 1) % n];
                bool aDentro = manterAcima ? a.Pos.y >= yPlano - 1e-5f : a.Pos.y <= yPlano + 1e-5f;
                bool bDentro = manterAcima ? b.Pos.y >= yPlano - 1e-5f : b.Pos.y <= yPlano + 1e-5f;

                if (aDentro) saida.Add(a);

                if (aDentro != bDentro)
                {
                    float dy = b.Pos.y - a.Pos.y;
                    if (Mathf.Abs(dy) > 1e-6f)
                    {
                        float t = Mathf.Clamp01((yPlano - a.Pos.y) / dy);
                        Vector3 pos = Vector3.Lerp(a.Pos, b.Pos, t);
                        pos.y = yPlano;
                        Vector3 norm = Vector3.Lerp(a.Norm, b.Norm, t);
                        norm = norm.sqrMagnitude > 1e-8f ? norm.normalized : a.Norm;
                        saida.Add(new VerticeFatia { Pos = pos, Norm = norm });
                    }
                }
            }
        }

        /// <summary>
        /// Cor de vértice (em espaço LINEAR) aplicada sobre <c>MadeiraJangada.mat</c>:
        /// - T1: madeira natural quente; T2: madeira mais escura pirata;
        /// - Faixa escura na linha d'água (casco molhado abaixo de y = +0,58 m, saturando em y <= +0,12 m);
        /// - Contraste sutil entre costado principal e acabamentos/corrimãos/degraus.
        /// </summary>
        private static Color32 CorMadeiraCasco(float y, Vector3 normalFace, bool ehTier2, bool ehMadeiraClara, int indiceFaixa)
        {
            Color seca = ehTier2
                ? (ehMadeiraClara ? new Color(0.64f, 0.57f, 0.50f, 1f) : new Color(0.45f, 0.39f, 0.35f, 1f))
                : (ehMadeiraClara ? new Color(0.92f, 0.87f, 0.80f, 1f) : new Color(0.76f, 0.70f, 0.63f, 1f));

            Color molhada = ehTier2
                ? new Color(0.14f, 0.12f, 0.11f, 1f)
                : new Color(0.20f, 0.18f, 0.16f, 1f);

            // Faixa escura nítida na linha d'água (casco molhado) com transição suave até y = +0,58 m.
            float pesoSeco = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((y - 0.12f) / 0.46f));
            Color c = Color.Lerp(molhada, seca, pesoSeco);

            // Variação leve por faixa de tábuas e leitura de volume (topo mais iluminado, underside mais sombreado).
            float modFaixa = (indiceFaixa & 1) == 0 ? 1.03f : 0.96f;
            float modOrientacao = normalFace.y < -0.35f ? 0.78f : (normalFace.y > 0.72f ? 1.05f : 1.00f);
            float modAltura = y > 2.60f ? 1.05f : 1.00f;
            float fator = modFaixa * modOrientacao * modAltura;

            c = new Color(Mathf.Clamp01(c.r * fator), Mathf.Clamp01(c.g * fator), Mathf.Clamp01(c.b * fator), 1f);
            if (PlayerSettings.colorSpace != ColorSpace.Linear) c = c.gamma;

            return new Color32(
                (byte)Mathf.RoundToInt(c.r * 255f),
                (byte)Mathf.RoundToInt(c.g * 255f),
                (byte)Mathf.RoundToInt(c.b * 255f),
                255);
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
        /// Acrescenta a sobre-amurada em tábuas pintadas (<c>MadeiraJangada.mat</c>) com portinholas reais
        /// para os canhões funcionais no convés, molduras na cor do tier (dourado no T1, vermelho no T2),
        /// tampas basculadas, cabeços de amarração e escotilha rasa de carga.
        /// </summary>
        private static void AdicionarDetalhesCombateCasco(
            List<Vector3> madVerts, List<Vector3> madNorms, List<Vector2> madUvs, List<Color32> madCores, List<int> madTris,
            List<Vector3> detVerts, List<Vector3> detNorms, List<Vector2> detUvs, List<Color32> detCores, List<int> detTris,
            float sx, float sz, float zPopaConvesOrig, float zQuebraProaOrig, bool ehTier2)
        {
            Vector2 uvMadeiraDet = ehTier2 ? UvMadeiraEscura : UvMadeiraClara;
            Vector2 uvDestaque = ehTier2 ? UvLonaRemendoVerm : UvLatao;
            Vector2 uvCorrimaoDet = ehTier2 ? UvMadeiraVerga : UvCorda;

            float xCentroAmurada = 2.00f * sx;
            float espAmurada = 0.24f * sx;
            float yBaseSobre = 2.06f; // assenta dentro da amurada baixa Kenney (y = 2.10)
            float yTopoSobre = ehTier2 ? 2.58f : 2.48f;
            float zInicioReto = (zPopaConvesOrig - ZEmbarqueKenneyOrig) * sz + 0.12f;
            float zFimReto = (zQuebraProaOrig - ZEmbarqueKenneyOrig) * sz + (ehTier2 ? 0f : 0.06f);

            // Faixas abertas por bordo: embarque (z = 0) + portinholas reais dos canhões funcionais (+ posto de tiro no T2).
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

            ConstruirSobreAmuradaBordo(
                madVerts, madNorms, madUvs, madCores, madTris,
                detVerts, detNorms, detUvs, detCores, detTris,
                -1f, xCentroAmurada, espAmurada, yBaseSobre, yTopoSobre, zInicioReto, zFimReto,
                aberturasBom, ehTier2, uvMadeiraDet, uvDestaque);
            ConstruirSobreAmuradaBordo(
                madVerts, madNorms, madUvs, madCores, madTris,
                detVerts, detNorms, detUvs, detCores, detTris,
                +1f, xCentroAmurada, espAmurada, yBaseSobre, yTopoSobre, zInicioReto, zFimReto,
                aberturasEst, ehTier2, uvMadeiraDet, uvDestaque);

            // Cabeços de amarração ladeando a abertura de embarque (z = ±0.68).
            for (int lado = -1; lado <= 1; lado += 2)
            {
                float xPoste = lado * xCentroAmurada;
                for (int s = -1; s <= 1; s += 2)
                {
                    float zp = s * 0.68f;
                    AdicionarCaixaTabuaMadeira(madVerts, madNorms, madUvs, madCores, madTris,
                        new Vector3(xPoste, (yBaseSobre + yTopoSobre) * 0.5f + 0.05f, zp),
                        new Vector3(espAmurada * 1.12f, (yTopoSobre - yBaseSobre) + 0.14f, 0.14f),
                        ehTier2, ehMadeiraClara: true, indiceFaixa: 1);
                    AdicionarCaixaSolida(detVerts, detNorms, detUvs, detCores, detTris,
                        new Vector3(xPoste, yTopoSobre + 0.11f, zp),
                        new Vector3(espAmurada * 1.24f, 0.07f, 0.18f),
                        Quaternion.identity, UvFerro);
                }
            }

            // Escotilha de carga rasa no centro do convés (altura 0,05 m — não atrapalha a caminhada nem a prancha).
            float zEscotilha = ehTier2 ? 1.80f : 2.35f;
            float largEsc = ehTier2 ? 1.38f : 1.18f;
            float compEsc = ehTier2 ? 1.26f : 1.06f;
            AdicionarCaixaSolida(detVerts, detNorms, detUvs, detCores, detTris,
                new Vector3(0f, YConvesNavio + 0.025f, zEscotilha),
                new Vector3(largEsc, 0.05f, compEsc), Quaternion.identity, UvMadeiraEscura);
            AdicionarCaixaSolida(detVerts, detNorms, detUvs, detCores, detTris,
                new Vector3(0f, YConvesNavio + 0.036f, zEscotilha),
                new Vector3(largEsc - 0.20f, 0.04f, compEsc - 0.20f), Quaternion.identity, UvFerro);
            for (int r = -1; r <= 1; r++)
            {
                AdicionarCaixaSolida(detVerts, detNorms, detUvs, detCores, detTris,
                    new Vector3(0f, YConvesNavio + 0.052f, zEscotilha + r * (compEsc * 0.24f)),
                    new Vector3(largEsc - 0.18f, 0.024f, 0.075f), Quaternion.identity, uvCorrimaoDet);
            }
        }

        private static void ConstruirSobreAmuradaBordo(
            List<Vector3> madVerts, List<Vector3> madNorms, List<Vector2> madUvs, List<Color32> madCores, List<int> madTris,
            List<Vector3> detVerts, List<Vector3> detNorms, List<Vector2> detUvs, List<Color32> detCores, List<int> detTris,
            float lado, float xCentro, float esp, float yBase, float yTopo, float zMin, float zMax,
            List<(float z0, float z1, bool ehPortinhola, bool ehPosto)> aberturas,
            bool ehTier2, Vector2 uvMadeiraDet, Vector2 uvDestaque)
        {
            aberturas.Sort((a, b) => a.z0.CompareTo(b.z0));
            float x = lado * xCentro;
            float cursor = zMin;

            for (int i = 0; i < aberturas.Count; i++)
            {
                float a0 = Mathf.Clamp(aberturas[i].z0, zMin, zMax);
                float a1 = Mathf.Clamp(aberturas[i].z1, zMin, zMax);

                if (a0 - cursor > 0.08f)
                {
                    AdicionarTrechoSobreAmurada(
                        madVerts, madNorms, madUvs, madCores, madTris,
                        detVerts, detNorms, detUvs, detCores, detTris,
                        lado, x, esp, yBase, yTopo, cursor, a0, ehTier2, uvDestaque);
                }

                if (aberturas[i].ehPortinhola && a1 - a0 > 0.20f)
                {
                    // Portinhola superior do canhão funcional: ombreiras na cor do tier, verga em madeira pintada e tampa aberta.
                    float zMid = (a0 + a1) * 0.5f;
                    float largAbertura = a1 - a0;
                    float hAbertura = yTopo - yBase;

                    AdicionarCaixaSolida(detVerts, detNorms, detUvs, detCores, detTris,
                        new Vector3(x, (yBase + yTopo) * 0.5f, a0 + 0.035f),
                        new Vector3(esp * 1.12f, hAbertura + 0.06f, 0.075f), Quaternion.identity, uvDestaque);
                    AdicionarCaixaSolida(detVerts, detNorms, detUvs, detCores, detTris,
                        new Vector3(x, (yBase + yTopo) * 0.5f, a1 - 0.035f),
                        new Vector3(esp * 1.12f, hAbertura + 0.06f, 0.075f), Quaternion.identity, uvDestaque);

                    // Verga/corrimão superior em madeira pintada + friso fino na face externa.
                    AdicionarCaixaTabuaMadeira(madVerts, madNorms, madUvs, madCores, madTris,
                        new Vector3(x, yTopo + 0.02f, zMid),
                        new Vector3(esp * 1.16f, 0.11f, largAbertura + 0.06f), ehTier2, ehMadeiraClara: true, indiceFaixa: 2);
                    AdicionarCaixaSolida(detVerts, detNorms, detUvs, detCores, detTris,
                        new Vector3(x + lado * (esp * 0.58f + 0.015f), yTopo + 0.02f, zMid),
                        new Vector3(0.035f, 0.065f, largAbertura + 0.08f), Quaternion.identity, uvDestaque);

                    // Tampa da portinhola aberta para fora/cima (~68°) com 2 dobradiças de ferro.
                    Quaternion rotTampa = Quaternion.Euler(0f, 0f, -lado * 68f);
                    Vector3 centroTampa = new Vector3(x + lado * (esp * 0.5f + 0.24f), yTopo + 0.14f, zMid);
                    AdicionarCaixaSolida(detVerts, detNorms, detUvs, detCores, detTris,
                        centroTampa, new Vector3(0.06f, 0.52f, largAbertura - 0.12f), rotTampa, uvMadeiraDet);
                    for (int d = -1; d <= 1; d += 2)
                    {
                        AdicionarCaixaSolida(detVerts, detNorms, detUvs, detCores, detTris,
                            centroTampa + new Vector3(lado * 0.015f, 0.02f, d * (largAbertura * 0.24f)),
                            new Vector3(0.08f, 0.48f, 0.055f), rotTampa, UvFerro);
                    }
                }
                else if (aberturas[i].ehPosto && a1 - a0 > 0.20f)
                {
                    // Posto de tiro do atirador (T2): parapeito rebaixado em tábuas pintadas com ombreiras na cor do tier.
                    float yPosto = yBase + (yTopo - yBase) * 0.62f;
                    AdicionarTrechoSobreAmurada(
                        madVerts, madNorms, madUvs, madCores, madTris,
                        detVerts, detNorms, detUvs, detCores, detTris,
                        lado, x, esp, yBase, yPosto, a0, a1, ehTier2, uvDestaque);
                    AdicionarCaixaSolida(detVerts, detNorms, detUvs, detCores, detTris,
                        new Vector3(x, yPosto + 0.10f, a0 + 0.05f),
                        new Vector3(esp * 1.08f, 0.20f, 0.10f), Quaternion.identity, uvDestaque);
                    AdicionarCaixaSolida(detVerts, detNorms, detUvs, detCores, detTris,
                        new Vector3(x, yPosto + 0.10f, a1 - 0.05f),
                        new Vector3(esp * 1.08f, 0.20f, 0.10f), Quaternion.identity, uvDestaque);
                }

                cursor = Mathf.Max(cursor, a1);
            }

            if (zMax - cursor > 0.08f)
            {
                AdicionarTrechoSobreAmurada(
                    madVerts, madNorms, madUvs, madCores, madTris,
                    detVerts, detNorms, detUvs, detCores, detTris,
                    lado, x, esp, yBase, yTopo, cursor, zMax, ehTier2, uvDestaque);
            }
        }

        private static void AdicionarTrechoSobreAmurada(
            List<Vector3> madVerts, List<Vector3> madNorms, List<Vector2> madUvs, List<Color32> madCores, List<int> madTris,
            List<Vector3> detVerts, List<Vector3> detNorms, List<Vector2> detUvs, List<Color32> detCores, List<int> detTris,
            float lado, float x, float esp, float yBase, float yTopo, float z0, float z1,
            bool ehTier2, Vector2 uvDestaque)
        {
            float comp = z1 - z0;
            float zMid = (z0 + z1) * 0.5f;
            float alt = yTopo - yBase;

            // Prancha da sobre-amurada em madeira pintada (MadeiraJangada.mat).
            AdicionarCaixaTabuaMadeira(madVerts, madNorms, madUvs, madCores, madTris,
                new Vector3(x, (yBase + yTopo) * 0.5f, zMid),
                new Vector3(esp, alt, comp), ehTier2, ehMadeiraClara: false, indiceFaixa: 0);

            // Corrimão superior mais largo e claro em madeira pintada.
            AdicionarCaixaTabuaMadeira(madVerts, madNorms, madUvs, madCores, madTris,
                new Vector3(x, yTopo + 0.03f, zMid),
                new Vector3(esp * 1.18f, 0.09f, comp + 0.02f), ehTier2, ehMadeiraClara: true, indiceFaixa: 2);

            // Friso externo colorido sob o corrimão (deslocado >= 2,5 cm para fora, zero z-fighting).
            AdicionarCaixaSolida(detVerts, detNorms, detUvs, detCores, detTris,
                new Vector3(x + lado * (esp * 0.50f + 0.015f), yTopo - 0.055f, zMid),
                new Vector3(0.05f, 0.075f, comp + 0.02f), Quaternion.identity, uvDestaque);
        }

        // ---------- A8-06: Frisos, contorno do castelo de popa, portinholas laterais e gurupés ----------

        private static void AdicionarFrisosPortinholasEGurupes(
            List<TrianguloCasco> trisCasco, float sx, float sz,
            float zPopaConvesOrig, float zQuebraProaOrig, bool ehTier2,
            List<Vector3> madVerts, List<Vector3> madNorms, List<Vector2> madUvs, List<Color32> madCores, List<int> madTris,
            List<Vector3> detVerts, List<Vector3> detNorms, List<Vector2> detUvs, List<Color32> detCores, List<int> detTris,
            out Vector3 pontaGurupes, List<PontoPortinhola> portinholasLaterais)
        {
            // Mede os extremos reais da malha Kenney em Z.
            float zMinPopa = float.MaxValue;
            float zMaxProa = float.MinValue;
            for (int i = 0; i < trisCasco.Count; i++)
            {
                TrianguloCasco tri = trisCasco[i];
                zMinPopa = Mathf.Min(zMinPopa, Mathf.Min(tri.P0.z, Mathf.Min(tri.P1.z, tri.P2.z)));
                zMaxProa = Mathf.Max(zMaxProa, Mathf.Max(tri.P0.z, Mathf.Max(tri.P1.z, tri.P2.z)));
            }

            float zPopaConves = (zPopaConvesOrig - ZEmbarqueKenneyOrig) * sz;
            float zQuebraProa = (zQuebraProaOrig - ZEmbarqueKenneyOrig) * sz;
            float xMaxCasco = 2.22f * sx; // ignora a sacada de embarque lateral em z ≈ 0 (x ~ 2,45 * sx)

            // T1: friso dourado (latão) + acento madeira escura; T2: friso vermelho pirata + acento latão nos cantos.
            Vector2 uvFriso = ehTier2 ? UvLonaRemendoVerm : UvLatao;
            Vector2 uvAcento = ehTier2 ? UvLatao : UvMadeiraEscura;
            Vector2 uvCintadoEscuro = UvMadeiraEscura;

            // 1. Cintado inferior escuro em y = 0,64 m (logo acima da faixa molhada escura, acompanhando todo o casco).
            var zAmostrasCasco = ConstruirAmostrasZ(zMinPopa + 0.14f, zMaxProa - 0.14f, zQuebraProa, 24);
            ConstruirFrisoHorizontalBordo(trisCasco, zAmostrasCasco, yAlvo: 0.64f, xMaxCasco, meiaAltura: 0.045f,
                espFora: 0.036f, espDentro: 0.06f, uvCintadoEscuro, detVerts, detNorms, detUvs, detCores, detTris);

            // 2. Friso principal colorido na linha do cintado/convés (y = 1,46 m), interrompido apenas na abertura da escada/sacada (|z| < 0,78).
            var zFrisoTras = ConstruirAmostrasZ(zMinPopa + 0.12f, -0.78f, zPopaConves, 10);
            var zFrisoFrente = ConstruirAmostrasZ(0.78f, zMaxProa - 0.10f, zQuebraProa, 14);
            ConstruirFrisoHorizontalBordo(trisCasco, zFrisoTras, yAlvo: 1.46f, xMaxCasco, meiaAltura: 0.068f,
                espFora: 0.048f, espDentro: 0.06f, uvFriso, detVerts, detNorms, detUvs, detCores, detTris);
            ConstruirFrisoHorizontalBordo(trisCasco, zFrisoFrente, yAlvo: 1.46f, xMaxCasco, meiaAltura: 0.068f,
                espFora: 0.048f, espDentro: 0.06f, uvFriso, detVerts, detNorms, detUvs, detCores, detTris);

            // Filete fino de contraste logo abaixo do friso principal (dá cara de moldura trabalhada).
            ConstruirFrisoHorizontalBordo(trisCasco, zFrisoTras, yAlvo: 1.36f, xMaxCasco, meiaAltura: 0.024f,
                espFora: 0.032f, espDentro: 0.05f, uvCintadoEscuro, detVerts, detNorms, detUvs, detCores, detTris);
            ConstruirFrisoHorizontalBordo(trisCasco, zFrisoFrente, yAlvo: 1.36f, xMaxCasco, meiaAltura: 0.024f,
                espFora: 0.032f, espDentro: 0.05f, uvCintadoEscuro, detVerts, detNorms, detUvs, detCores, detTris);

            // 3. Friso superior da amurada da proa (acompanhando a borda curva da proa de zQuebraProa até o bico).
            var zAmuradaProa = ConstruirAmostrasZ(zQuebraProa + 0.04f, zMaxProa - 0.10f, (zQuebraProa + zMaxProa) * 0.5f, 10);
            ConstruirFrisoTopoAmuradaBordo(trisCasco, zAmuradaProa, recuoY: 0.12f, xMinFiltro: 0.15f, xMaxCasco: xMaxCasco, meiaAltura: 0.055f,
                espFora: 0.046f, espDentro: 0.06f, uvFriso, detVerts, detNorms, detUvs, detCores, detTris);

            // 4. Contorno completo no castelo de popa (rampa lateral + topo lateral + faixa do tombadilho + espelho de popa + frente da cabine).
            //    xMinFiltro = 1,25 * sx ignora timão/estruturas centrais do tombadilho, pegando só a borda externa real.
            var zCasteloPopa = ConstruirAmostrasZ(zMinPopa + 0.10f, zPopaConves + 0.14f, zPopaConves - 0.85f, 14);
            ConstruirFrisoTopoAmuradaBordo(trisCasco, zCasteloPopa, recuoY: 0.14f, xMinFiltro: 1.25f * sx, xMaxCasco: xMaxCasco, meiaAltura: 0.062f,
                espFora: 0.050f, espDentro: 0.06f, uvFriso, detVerts, detNorms, detUvs, detCores, detTris);

            // Segunda faixa horizontal contornando o castelo de popa logo acima das janelas (y = 2,92 m).
            var zCasteloMedio = ConstruirAmostrasZ(zMinPopa + 0.10f, zPopaConves - 0.25f, (zMinPopa + zPopaConves) * 0.5f, 8);
            ConstruirFrisoHorizontalBordo(trisCasco, zCasteloMedio, yAlvo: 2.92f, xMaxCasco, meiaAltura: 0.048f,
                espFora: 0.044f, espDentro: 0.06f, uvFriso, detVerts, detNorms, detUvs, detCores, detTris);

            // Contorno completo no espelho de popa (barras horizontais + pilastras de canto + brasão/ornamento).
            AdicionarContornoEspelhoPopa(trisCasco, zMinPopa, sx, ehTier2, uvFriso, uvAcento,
                detVerts, detNorms, detUvs, detCores, detTris);

            // Friso discreto na parede frontal do castelo de popa (acima da porta da cabine, entre as tochas, y = 2,92 m).
            float zFrenteCabine = zPopaConves - 0.06f;
            AdicionarCaixaSolida(detVerts, detNorms, detUvs, detCores, detTris,
                new Vector3(0f, YTombadilhoNavio - 0.07f, zFrenteCabine + 0.04f),
                new Vector3(1.66f * sx, 0.085f, 0.07f), Quaternion.identity, uvFriso);

            // 5. Portinholas laterais no costado (y = 1,04 m, abaixo do convés 1,60 m e longe da escada em z = 0).
            //    T1: 2 por bordo (4 total); T2: 3 por bordo (6 total). Os canhões Kenney (cannon.fbx) saem delas.
            float[] zsPortinholas = ehTier2
                ? new[] { -1.72f, 1.42f, 2.68f }
                : new[] { -1.62f, 1.35f };
            const float yPortinhola = 1.04f;
            const float largPortinhola = 0.54f;
            const float altPortinhola = 0.44f;

            for (int i = 0; i < zsPortinholas.Length; i++)
            {
                float zp = zsPortinholas[i];
                if (!AmostrarXExternoCasco(trisCasco, zp, yPortinhola, xMaxCasco, out float xExt, out Vector3 normExt))
                    continue;

                // Ângulo da parede externa no plano XZ (quase perpendicular a X nas laterais retas).
                Vector2 nXZ = new Vector2(Mathf.Abs(normExt.x), normExt.z);
                if (nXZ.sqrMagnitude < 1e-4f) nXZ = Vector2.right;
                else nXZ.Normalize();
                float desvioGraus = Mathf.Clamp(Mathf.Atan2(-nXZ.y, nXZ.x) * Mathf.Rad2Deg, -18f, 18f);

                for (int lado = -1; lado <= 1; lado += 2)
                {
                    float rotY = lado > 0 ? (90f + desvioGraus) : (-90f - desvioGraus);
                    Vector3 posExt = new Vector3(lado * xExt, yPortinhola, zp);

                    AdicionarPortinholaCostado(
                        detVerts, detNorms, detUvs, detCores, detTris,
                        posExt, lado, rotY, largPortinhola, altPortinhola,
                        ehTier2 ? UvMadeiraEscura : UvMadeiraClara, uvFriso, uvAcento);

                    portinholasLaterais.Add(new PontoPortinhola
                    {
                        PosicaoExterna = posExt,
                        Lado = lado,
                        AnguloY = rotY,
                    });
                }
            }

            // 6. Roda de proa (viga frontal no bico) + Gurupés inclinado em madeira pintada sustentando a flâmula de proa.
            float yTopoBico = AmostrarYTopoBorda(trisCasco, zMaxProa - 0.12f, xMinFiltro: 0.10f, fallbackY: 2.38f);
            AdicionarCaixaSolida(detVerts, detNorms, detUvs, detCores, detTris,
                new Vector3(0f, (0.35f + yTopoBico) * 0.5f, zMaxProa + 0.03f),
                new Vector3(0.22f, Mathf.Max(1.40f, yTopoBico - 0.35f), 0.14f), Quaternion.identity, uvCintadoEscuro);
            AdicionarCaixaSolida(detVerts, detNorms, detUvs, detCores, detTris,
                new Vector3(0f, 1.46f, zMaxProa + 0.06f),
                new Vector3(0.32f, 0.16f, 0.12f), Quaternion.identity, uvFriso);
            AdicionarCaixaSolida(detVerts, detNorms, detUvs, detCores, detTris,
                new Vector3(0f, yTopoBico - 0.12f, zMaxProa + 0.06f),
                new Vector3(0.30f, 0.14f, 0.12f), Quaternion.identity, uvFriso);

            // Gurupés inclinado saindo do bico real da proa (resolve a flâmula flutuando no mar!).
            float compGurupes = ehTier2 ? 1.55f : 1.25f;
            Vector3 inicioGurupes = new Vector3(0f, yTopoBico - 0.18f, zMaxProa - 0.42f);
            Vector3 fimGurupes = new Vector3(0f, yTopoBico + 0.36f, zMaxProa + compGurupes);
            AdicionarVigaMadeiraInclinada(madVerts, madNorms, madUvs, madCores, madTris,
                inicioGurupes, fimGurupes, raio: 0.085f, ehTier2);

            // 2 cintas de ferro/destaque abraçando o gurupés + escora sob o bico.
            Vector3 dirGurupes = (fimGurupes - inicioGurupes).normalized;
            Quaternion rotGurupes = Quaternion.FromToRotation(Vector3.forward, dirGurupes);
            AdicionarCaixaSolida(detVerts, detNorms, detUvs, detCores, detTris,
                Vector3.Lerp(inicioGurupes, fimGurupes, 0.28f), new Vector3(0.21f, 0.21f, 0.09f), rotGurupes, UvFerro);
            AdicionarCaixaSolida(detVerts, detNorms, detUvs, detCores, detTris,
                Vector3.Lerp(inicioGurupes, fimGurupes, 0.88f), new Vector3(0.19f, 0.19f, 0.09f), rotGurupes, uvFriso);
            AdicionarSegmentoCorda(detVerts, detNorms, detUvs, detCores, detTris,
                new Vector3(0f, 1.38f, zMaxProa + 0.02f), Vector3.Lerp(inicioGurupes, fimGurupes, 0.78f), 0.024f, UvCorda);

            pontaGurupes = fimGurupes + new Vector3(0f, 0.04f, -0.06f);
        }

        private static void AdicionarPortinholaCostado(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color32> cores, List<int> tris,
            Vector3 posExt, int lado, float rotY, float larguraZ, float alturaY,
            Vector2 uvMadeira, Vector2 uvMoldura, Vector2 uvAcento)
        {
            // Sistema local da portinhola: +Z aponta para FORA do casco (perpendicular ao costado).
            Quaternion rot = Quaternion.Euler(0f, rotY, 0f);
            Vector3 fora = rot * Vector3.forward;
            Vector3 direita = rot * Vector3.right;
            Vector3 cima = Vector3.up;

            // 1. Interior escuro da abertura (1,6 cm para fora do costado — zero z-fighting!).
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                posExt + fora * 0.016f, new Vector3(larguraZ - 0.04f, alturaY - 0.04f, 0.024f), rot, UvFerro);

            // 2. Moldura 3D (4 batentes sobressaindo 6 cm para fora e penetrando 4 cm no casco).
            const float espBatente = 0.07f;
            const float profMoldura = 0.10f;
            Vector3 centroMoldura = posExt + fora * 0.02f;
            // Batente superior e inferior
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                centroMoldura + cima * (alturaY * 0.5f + espBatente * 0.35f),
                new Vector3(larguraZ + espBatente * 1.6f, espBatente, profMoldura), rot, uvMoldura);
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                centroMoldura - cima * (alturaY * 0.5f + espBatente * 0.35f),
                new Vector3(larguraZ + espBatente * 1.6f, espBatente, profMoldura), rot, uvMoldura);
            // Batentes laterais (esquerdo e direito)
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                centroMoldura - direita * (larguraZ * 0.5f + espBatente * 0.35f),
                new Vector3(espBatente, alturaY, profMoldura), rot, uvMoldura);
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                centroMoldura + direita * (larguraZ * 0.5f + espBatente * 0.35f),
                new Vector3(espBatente, alturaY, profMoldura), rot, uvMoldura);

            // 4 cantoneiras/pregos discretos na cor de acento
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            {
                AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                    posExt + fora * 0.068f
                        + direita * (sx * (larguraZ * 0.5f + espBatente * 0.35f))
                        + cima * (sy * (alturaY * 0.5f + espBatente * 0.35f)),
                    new Vector3(0.055f, 0.055f, 0.028f), rot, uvAcento);
            }

            // 3. Tampa basculada aberta para cima (~68°), presa acima do batente superior (não colide com o friso em y=1,46).
            Quaternion rotTampa = rot * Quaternion.Euler(-68f, 0f, 0f);
            Vector3 posTampa = posExt + cima * (alturaY * 0.5f + espBatente + 0.06f) + fora * 0.19f;
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                posTampa, new Vector3(larguraZ - 0.04f, 0.34f, 0.045f), rotTampa, uvMadeira);
            for (int d = -1; d <= 1; d += 2)
            {
                AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                    posTampa + direita * (d * larguraZ * 0.25f) + fora * 0.01f,
                    new Vector3(0.045f, 0.31f, 0.058f), rotTampa, UvFerro);
            }
        }

        private static void AdicionarContornoEspelhoPopa(
            List<TrianguloCasco> trisCasco, float zMinPopa, float sx, bool ehTier2,
            Vector2 uvFriso, Vector2 uvAcento,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color32> cores, List<int> tris)
        {
            float xMax = 2.25f * sx;
            float zAmostra = zMinPopa + 0.18f;
            float yTopo = AmostrarYTopoBorda(trisCasco, zAmostra, xMinFiltro: 1.25f * sx, fallbackY: 3.66f);

            float xTopo = AmostrarXExternoCasco(trisCasco, zAmostra, yTopo - 0.18f, xMax, out float xt, out _) ? xt : 1.72f * sx;
            float xMedio = AmostrarXExternoCasco(trisCasco, zAmostra, 2.92f, xMax, out float xm, out _) ? xm : 1.72f * sx;
            float xBase = AmostrarXExternoCasco(trisCasco, zAmostra, 1.46f, xMax, out float xb, out _) ? xb : 1.56f * sx;

            float zSup = AmostrarZTraseiroPopa(trisCasco, yTopo - 0.16f, fallbackZ: zMinPopa);
            float zMed = AmostrarZTraseiroPopa(trisCasco, 2.92f, fallbackZ: zMinPopa);
            float zInf = AmostrarZTraseiroPopa(trisCasco, 1.46f, fallbackZ: zMinPopa + 0.15f);

            // Barra superior do castelo de popa (deslocada >= 5 cm para trás do espelho — zero z-fighting).
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                new Vector3(0f, yTopo - 0.14f, zSup - 0.025f),
                new Vector3(xTopo * 2f + 0.10f, 0.125f, 0.11f), Quaternion.identity, uvFriso);

            // Coroamento discreto no topo da popa.
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                new Vector3(0f, yTopo + 0.03f, zSup + 0.04f),
                new Vector3(xTopo * 1.32f, 0.075f, 0.18f), Quaternion.identity, uvAcento);

            // Barra média na altura do tombadilho (y = 2,92 m).
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                new Vector3(0f, 2.92f, zMed - 0.025f),
                new Vector3(xMedio * 2f + 0.08f, 0.095f, 0.10f), Quaternion.identity, uvFriso);

            // Barra inferior ligando o cintado dos dois bordos (y = 1,46 m).
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                new Vector3(0f, 1.46f, zInf - 0.025f),
                new Vector3(xBase * 2f + 0.08f, 0.12f, 0.10f), Quaternion.identity, uvFriso);

            // 2 pilastras verticais de contorno nas quinas da popa (acompanhando a inclinação do espelho).
            for (int lado = -1; lado <= 1; lado += 2)
            {
                Vector3 pInf = new Vector3(lado * (xBase + 0.01f), 1.46f, zInf - 0.025f);
                Vector3 pSup = new Vector3(lado * (xTopo + 0.01f), yTopo - 0.14f, zSup - 0.025f);
                Vector3 dir = pSup - pInf;
                float comp = dir.magnitude;
                if (comp > 0.1f)
                {
                    Quaternion rot = Quaternion.FromToRotation(Vector3.up, dir / comp);
                    AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                        (pInf + pSup) * 0.5f, new Vector3(0.11f, comp, 0.11f), rot, uvFriso);
                }
            }

            // Placa/ornamento central do castelo de popa (latão dourado emoldurado), amostrado na altura exata.
            float yPlaca = (yTopo - 0.14f + 2.92f) * 0.5f;
            float zPlaca = AmostrarZTraseiroPopa(trisCasco, yPlaca, fallbackZ: Mathf.Min(zSup, zMed)) - 0.030f;
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                new Vector3(0f, yPlaca, zPlaca),
                new Vector3(ehTier2 ? 1.05f : 0.85f, 0.34f, 0.07f), Quaternion.identity, UvMadeiraEscura);
            AdicionarCaixaSolida(verts, norms, uvs, cores, tris,
                new Vector3(0f, yPlaca, zPlaca - 0.022f),
                new Vector3(ehTier2 ? 0.86f : 0.68f, 0.22f, 0.055f), Quaternion.identity, UvLatao);
        }

        private static List<float> ConstruirAmostrasZ(float zInicio, float zFim, float zChave, int passos)
        {
            var lista = new List<float>(passos + 2);
            if (zFim <= zInicio + 0.05f) return lista;
            for (int i = 0; i <= passos; i++)
            {
                float z = Mathf.Lerp(zInicio, zFim, (float)i / passos);
                lista.Add(z);
            }
            if (zChave > zInicio + 0.08f && zChave < zFim - 0.08f)
            {
                bool jaPerto = false;
                for (int i = 0; i < lista.Count; i++)
                    if (Mathf.Abs(lista[i] - zChave) < 0.08f) { jaPerto = true; break; }
                if (!jaPerto)
                {
                    lista.Add(zChave);
                    lista.Sort();
                }
            }
            return lista;
        }

        private static void ConstruirFrisoHorizontalBordo(
            List<TrianguloCasco> trisCasco, List<float> zs, float yAlvo, float xMaxCasco,
            float meiaAltura, float espFora, float espDentro, Vector2 uv,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color32> cores, List<int> tris)
        {
            var ptsDir = new List<Vector3>(zs.Count);
            for (int i = 0; i < zs.Count; i++)
            {
                if (AmostrarXExternoCasco(trisCasco, zs[i], yAlvo, xMaxCasco, out float xExt, out _))
                    ptsDir.Add(new Vector3(xExt, yAlvo, zs[i]));
            }
            if (ptsDir.Count < 2) return;

            EmitirPolilinhaFrisoBordo(ptsDir, +1f, meiaAltura, espFora, espDentro, uv, verts, norms, uvs, cores, tris);

            var ptsEsq = new List<Vector3>(ptsDir.Count);
            for (int i = 0; i < ptsDir.Count; i++)
                ptsEsq.Add(new Vector3(-ptsDir[i].x, ptsDir[i].y, ptsDir[i].z));
            EmitirPolilinhaFrisoBordo(ptsEsq, -1f, meiaAltura, espFora, espDentro, uv, verts, norms, uvs, cores, tris);
        }

        private static void ConstruirFrisoTopoAmuradaBordo(
            List<TrianguloCasco> trisCasco, List<float> zs, float recuoY, float xMinFiltro, float xMaxCasco,
            float meiaAltura, float espFora, float espDentro, Vector2 uv,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color32> cores, List<int> tris)
        {
            var ptsDir = new List<Vector3>(zs.Count);
            for (int i = 0; i < zs.Count; i++)
            {
                float z = zs[i];
                float yTopo = AmostrarYTopoBorda(trisCasco, z, xMinFiltro, fallbackY: -100f);
                if (yTopo < 1.50f) continue;
                float yAmostra = yTopo - recuoY;
                if (AmostrarXExternoCasco(trisCasco, z, yAmostra, xMaxCasco, out float xExt, out _))
                    ptsDir.Add(new Vector3(xExt, yAmostra, z));
            }
            if (ptsDir.Count < 2) return;

            EmitirPolilinhaFrisoBordo(ptsDir, +1f, meiaAltura, espFora, espDentro, uv, verts, norms, uvs, cores, tris);

            var ptsEsq = new List<Vector3>(ptsDir.Count);
            for (int i = 0; i < ptsDir.Count; i++)
                ptsEsq.Add(new Vector3(-ptsDir[i].x, ptsDir[i].y, ptsDir[i].z));
            EmitirPolilinhaFrisoBordo(ptsEsq, -1f, meiaAltura, espFora, espDentro, uv, verts, norms, uvs, cores, tris);
        }

        /// <summary>
        /// Extruda uma polilinha 3D ao longo do costado num friso prismático fechado (sem frestas nas curvas),
        /// penetrando <paramref name="espDentro"/> no casco e sobressaindo <paramref name="espFora"/> (&gt;= 1 cm).
        /// </summary>
        private static void EmitirPolilinhaFrisoBordo(
            List<Vector3> pts, float lado, float meiaAltura, float espFora, float espDentro, Vector2 uv,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color32> cores, List<int> tris)
        {
            int n = pts.Count;
            if (n < 2) return;

            var fora = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 tang = i == 0 ? (pts[1] - pts[0])
                    : (i == n - 1 ? (pts[n - 1] - pts[n - 2]) : (pts[i + 1] - pts[i - 1]));
                Vector3 tangXZ = new Vector3(tang.x, 0f, tang.z);
                if (tangXZ.sqrMagnitude < 1e-6f) tangXZ = Vector3.forward;
                else tangXZ.Normalize();

                // Perpendicular horizontal apontando para fora do bordo (lado = +1 estibordo, -1 bombordo).
                Vector3 nFora = new Vector3(tangXZ.z, 0f, -tangXZ.x);
                if (nFora.x * lado < 0f) nFora = -nFora;
                fora[i] = nFora.normalized;
            }

            // 4 cantos da seção transversal em cada ponto k: [0]=extInf, [1]=extSup, [2]=intSup, [3]=intInf.
            var sec = new Vector3[n, 4];
            for (int i = 0; i < n; i++)
            {
                Vector3 p = pts[i];
                Vector3 f = fora[i];
                sec[i, 0] = p + f * espFora + Vector3.down * meiaAltura;
                sec[i, 1] = p + f * espFora + Vector3.up * meiaAltura;
                sec[i, 2] = p - f * espDentro + Vector3.up * meiaAltura;
                sec[i, 3] = p - f * espDentro + Vector3.down * meiaAltura;
            }

            var branco = new Color32(255, 255, 255, 255);
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 fMed = (fora[i] + fora[i + 1]).normalized;
                // Face externa
                AdicionarQuadComNormal(verts, norms, uvs, cores, tris,
                    sec[i, 0], sec[i, 1], sec[i + 1, 1], sec[i + 1, 0], fMed, uv, branco);
                // Face superior
                AdicionarQuadComNormal(verts, norms, uvs, cores, tris,
                    sec[i, 1], sec[i, 2], sec[i + 1, 2], sec[i + 1, 1], Vector3.up, uv, branco);
                // Face inferior
                AdicionarQuadComNormal(verts, norms, uvs, cores, tris,
                    sec[i, 3], sec[i, 0], sec[i + 1, 0], sec[i + 1, 3], Vector3.down, uv, branco);
            }

            // Tampas nas duas extremidades
            Vector3 tIni = (pts[0] - pts[1]).normalized;
            AdicionarQuadComNormal(verts, norms, uvs, cores, tris,
                sec[0, 0], sec[0, 3], sec[0, 2], sec[0, 1], tIni, uv, branco);
            Vector3 tFim = (pts[n - 1] - pts[n - 2]).normalized;
            AdicionarQuadComNormal(verts, norms, uvs, cores, tris,
                sec[n - 1, 0], sec[n - 1, 1], sec[n - 1, 2], sec[n - 1, 3], tFim, uv, branco);
        }

        private static void AdicionarQuadComNormal(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color32> cores, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normalAlvo, Vector2 uv, Color32 cor)
        {
            Vector3 nGeo = Vector3.Cross(b - a, c - a);
            if (nGeo.sqrMagnitude < 1e-10f) return;
            nGeo.Normalize();
            bool inverter = Vector3.Dot(nGeo, normalAlvo) < 0f;
            Vector3 nFinal = inverter ? -nGeo : nGeo;

            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            for (int i = 0; i < 4; i++) { norms.Add(nFinal); uvs.Add(uv); cores.Add(cor); }

            if (inverter)
            {
                tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 1);
                tris.Add(idx); tris.Add(idx + 3); tris.Add(idx + 2);
            }
            else
            {
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
                tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
            }
        }

        /// <summary>
        /// Intersecta os triângulos reais do casco Kenney no plano (z = zAlvo, y = yAlvo) no lado +X e
        /// devolve o maior x externo (limitado por xMaxCasco para ignorar a sacada de embarque).
        /// </summary>
        private static bool AmostrarXExternoCasco(
            List<TrianguloCasco> tris, float zAlvo, float yAlvo, float xMaxCasco,
            out float xExt, out Vector3 normalExt)
        {
            xExt = 0f;
            normalExt = Vector3.right;
            bool achou = false;

            float[] offsetsZ = { 0f, 0.04f, -0.04f };
            for (int o = 0; o < offsetsZ.Length && !achou; o++)
            {
                float z = zAlvo + offsetsZ[o];
                for (int i = 0; i < tris.Count; i++)
                {
                    TrianguloCasco t = tris[i];
                    if (t.NormalFace.x < 0.05f) continue; // só faces externas do lado +X
                    float maxX = Mathf.Max(t.P0.x, Mathf.Max(t.P1.x, t.P2.x));
                    if (maxX <= 0.05f) continue;
                    float minZ = Mathf.Min(t.P0.z, Mathf.Min(t.P1.z, t.P2.z));
                    float maxZ = Mathf.Max(t.P0.z, Mathf.Max(t.P1.z, t.P2.z));
                    if (z < minZ - 1e-4f || z > maxZ + 1e-4f) continue;
                    float minY = Mathf.Min(t.P0.y, Mathf.Min(t.P1.y, t.P2.y));
                    float maxY = Mathf.Max(t.P0.y, Mathf.Max(t.P1.y, t.P2.y));
                    if (yAlvo < minY - 1e-4f || yAlvo > maxY + 1e-4f) continue;

                    if (IntersecaoTrianguloEmZY(t.P0, t.P1, t.P2, z, yAlvo, out float xHit)
                        && xHit > 0.05f && xHit <= xMaxCasco && xHit > xExt)
                    {
                        xExt = xHit;
                        normalExt = t.NormalFace;
                        achou = true;
                    }
                }
            }

            return achou;
        }

        private static bool IntersecaoTrianguloEmZY(Vector3 a, Vector3 b, Vector3 c, float z, float y, out float xHit)
        {
            xHit = 0f;
            Vector3 q0 = Vector3.zero, q1 = Vector3.zero;
            int count = 0;
            ColetarCruzamentoZ(a, b, z, ref q0, ref q1, ref count);
            ColetarCruzamentoZ(b, c, z, ref q0, ref q1, ref count);
            ColetarCruzamentoZ(c, a, z, ref q0, ref q1, ref count);
            if (count < 2) return false;

            float yMin = Mathf.Min(q0.y, q1.y);
            float yMax = Mathf.Max(q0.y, q1.y);
            if (y < yMin - 1e-4f || y > yMax + 1e-4f) return false;

            float dy = q1.y - q0.y;
            float t = Mathf.Abs(dy) > 1e-6f ? Mathf.Clamp01((y - q0.y) / dy) : 0.5f;
            xHit = Mathf.Lerp(q0.x, q1.x, t);
            return true;
        }

        private static void ColetarCruzamentoZ(Vector3 a, Vector3 b, float z, ref Vector3 q0, ref Vector3 q1, ref int count)
        {
            float da = a.z - z;
            float db = b.z - z;
            if ((da < -1e-5f && db < -1e-5f) || (da > 1e-5f && db > 1e-5f)) return;
            float denom = b.z - a.z;
            Vector3 p = Mathf.Abs(denom) > 1e-6f ? Vector3.Lerp(a, b, Mathf.Clamp01((z - a.z) / denom)) : a;
            if (count == 0) { q0 = p; count = 1; }
            else if ((p - q0).sqrMagnitude > 1e-8f) { q1 = p; count = 2; }
        }

        private static float AmostrarYTopoBorda(List<TrianguloCasco> tris, float zAlvo, float xMinFiltro, float fallbackY)
        {
            float melhorY = float.MinValue;
            for (int i = 0; i < tris.Count; i++)
            {
                TrianguloCasco t = tris[i];
                float minZ = Mathf.Min(t.P0.z, Mathf.Min(t.P1.z, t.P2.z));
                float maxZ = Mathf.Max(t.P0.z, Mathf.Max(t.P1.z, t.P2.z));
                if (zAlvo < minZ - 0.08f || zAlvo > maxZ + 0.08f) continue;

                Vector3 q0 = Vector3.zero, q1 = Vector3.zero;
                int count = 0;
                ColetarCruzamentoZ(t.P0, t.P1, zAlvo, ref q0, ref q1, ref count);
                ColetarCruzamentoZ(t.P1, t.P2, zAlvo, ref q0, ref q1, ref count);
                ColetarCruzamentoZ(t.P2, t.P0, zAlvo, ref q0, ref q1, ref count);
                if (count >= 1)
                {
                    if (Mathf.Abs(q0.x) >= xMinFiltro && q0.y > melhorY) melhorY = q0.y;
                    if (count >= 2 && Mathf.Abs(q1.x) >= xMinFiltro && q1.y > melhorY) melhorY = q1.y;
                }
            }
            return melhorY > -50f ? melhorY : fallbackY;
        }

        private static float AmostrarZTraseiroPopa(List<TrianguloCasco> tris, float yAlvo, float fallbackZ)
        {
            float menorZ = float.MaxValue;
            for (int i = 0; i < tris.Count; i++)
            {
                TrianguloCasco t = tris[i];
                if (t.NormalFace.z > -0.25f) continue;
                float minY = Mathf.Min(t.P0.y, Mathf.Min(t.P1.y, t.P2.y));
                float maxY = Mathf.Max(t.P0.y, Mathf.Max(t.P1.y, t.P2.y));
                if (yAlvo < minY - 1e-4f || yAlvo > maxY + 1e-4f) continue;

                // Interseção exata das arestas com o plano horizontal y = yAlvo para acompanhar o caimento do espelho de popa.
                Vector3 q0 = Vector3.zero, q1 = Vector3.zero;
                int count = 0;
                ColetarCruzamentoY(t.P0, t.P1, yAlvo, ref q0, ref q1, ref count);
                ColetarCruzamentoY(t.P1, t.P2, yAlvo, ref q0, ref q1, ref count);
                ColetarCruzamentoY(t.P2, t.P0, yAlvo, ref q0, ref q1, ref count);
                if (count >= 1 && q0.z < menorZ) menorZ = q0.z;
                if (count >= 2 && q1.z < menorZ) menorZ = q1.z;
            }
            return menorZ < 100f ? menorZ : fallbackZ;
        }

        private static void ColetarCruzamentoY(Vector3 a, Vector3 b, float y, ref Vector3 q0, ref Vector3 q1, ref int count)
        {
            float da = a.y - y;
            float db = b.y - y;
            if ((da < -1e-5f && db < -1e-5f) || (da > 1e-5f && db > 1e-5f)) return;
            float denom = b.y - a.y;
            Vector3 p = Mathf.Abs(denom) > 1e-6f ? Vector3.Lerp(a, b, Mathf.Clamp01((y - a.y) / denom)) : a;
            if (count == 0) { q0 = p; count = 1; }
            else if ((p - q0).sqrMagnitude > 1e-8f) { q1 = p; count = 2; }
        }

        /// <summary>
        /// Caixa sólida em madeira pintada (<c>MadeiraJangada.mat</c>) com tábuas correndo ao longo do maior eixo
        /// horizontal e V confinado em uma faixa de tábua (compatível com <c>wrapV = Clamp</c>).
        /// </summary>
        private static void AdicionarCaixaTabuaMadeira(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color32> cores, List<int> tris,
            Vector3 centro, Vector3 tamanho, bool ehTier2, bool ehMadeiraClara, int indiceFaixa)
        {
            float hx = tamanho.x * 0.5f;
            float hy = tamanho.y * 0.5f;
            float hz = tamanho.z * 0.5f;
            var faixa = FaixasMadeiraJangada[indiceFaixa & 3];
            Color32 corLat = CorMadeiraCasco(centro.y, Vector3.right, ehTier2, ehMadeiraClara, indiceFaixa);
            Color32 corTopo = CorMadeiraCasco(centro.y + hy, Vector3.up, ehTier2, ehMadeiraClara, indiceFaixa);
            Color32 corFundo = CorMadeiraCasco(centro.y - hy, Vector3.down, ehTier2, ehMadeiraClara, indiceFaixa);

            float uZ0 = (centro.z - hz) / EscalaUMadeiraCasco;
            float uZ1 = (centro.z + hz) / EscalaUMadeiraCasco;
            float uX0 = (centro.x - hx) / EscalaUMadeiraCasco;
            float uX1 = (centro.x + hx) / EscalaUMadeiraCasco;

            // Laterais +X e -X (tábuas ao longo de Z)
            AdicionarFaceTabuaQuad(verts, norms, uvs, cores, tris, Vector3.right, corLat,
                new Vector3(centro.x + hx, centro.y - hy, centro.z + hz), new Vector2(uZ1, faixa.v0),
                new Vector3(centro.x + hx, centro.y - hy, centro.z - hz), new Vector2(uZ0, faixa.v0),
                new Vector3(centro.x + hx, centro.y + hy, centro.z - hz), new Vector2(uZ0, faixa.v1),
                new Vector3(centro.x + hx, centro.y + hy, centro.z + hz), new Vector2(uZ1, faixa.v1));

            AdicionarFaceTabuaQuad(verts, norms, uvs, cores, tris, Vector3.left, corLat,
                new Vector3(centro.x - hx, centro.y - hy, centro.z - hz), new Vector2(uZ0, faixa.v0),
                new Vector3(centro.x - hx, centro.y - hy, centro.z + hz), new Vector2(uZ1, faixa.v0),
                new Vector3(centro.x - hx, centro.y + hy, centro.z + hz), new Vector2(uZ1, faixa.v1),
                new Vector3(centro.x - hx, centro.y + hy, centro.z - hz), new Vector2(uZ0, faixa.v1));

            // Frente +Z e Trás -Z (tábuas ao longo de X)
            AdicionarFaceTabuaQuad(verts, norms, uvs, cores, tris, Vector3.forward, corLat,
                new Vector3(centro.x - hx, centro.y - hy, centro.z + hz), new Vector2(uX0, faixa.v0),
                new Vector3(centro.x + hx, centro.y - hy, centro.z + hz), new Vector2(uX1, faixa.v0),
                new Vector3(centro.x + hx, centro.y + hy, centro.z + hz), new Vector2(uX1, faixa.v1),
                new Vector3(centro.x - hx, centro.y + hy, centro.z + hz), new Vector2(uX0, faixa.v1));

            AdicionarFaceTabuaQuad(verts, norms, uvs, cores, tris, Vector3.back, corLat,
                new Vector3(centro.x + hx, centro.y - hy, centro.z - hz), new Vector2(uX1, faixa.v0),
                new Vector3(centro.x - hx, centro.y - hy, centro.z - hz), new Vector2(uX0, faixa.v0),
                new Vector3(centro.x - hx, centro.y + hy, centro.z - hz), new Vector2(uX0, faixa.v1),
                new Vector3(centro.x + hx, centro.y + hy, centro.z - hz), new Vector2(uX1, faixa.v1));

            // Topo +Y e Fundo -Y (tábuas ao longo de Z)
            AdicionarFaceTabuaQuad(verts, norms, uvs, cores, tris, Vector3.up, corTopo,
                new Vector3(centro.x - hx, centro.y + hy, centro.z + hz), new Vector2(uZ1, faixa.v0),
                new Vector3(centro.x + hx, centro.y + hy, centro.z + hz), new Vector2(uZ1, faixa.v1),
                new Vector3(centro.x + hx, centro.y + hy, centro.z - hz), new Vector2(uZ0, faixa.v1),
                new Vector3(centro.x - hx, centro.y + hy, centro.z - hz), new Vector2(uZ0, faixa.v0));

            AdicionarFaceTabuaQuad(verts, norms, uvs, cores, tris, Vector3.down, corFundo,
                new Vector3(centro.x - hx, centro.y - hy, centro.z - hz), new Vector2(uZ0, faixa.v0),
                new Vector3(centro.x + hx, centro.y - hy, centro.z - hz), new Vector2(uZ0, faixa.v1),
                new Vector3(centro.x + hx, centro.y - hy, centro.z + hz), new Vector2(uZ1, faixa.v1),
                new Vector3(centro.x - hx, centro.y - hy, centro.z + hz), new Vector2(uZ1, faixa.v0));
        }

        private static void AdicionarVigaMadeiraInclinada(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color32> cores, List<int> tris,
            Vector3 inicio, Vector3 fim, float raio, bool ehTier2)
        {
            Vector3 eixo = fim - inicio;
            float comp = eixo.magnitude;
            if (comp < 0.05f) return;
            Vector3 dir = eixo / comp;
            Quaternion rot = Quaternion.FromToRotation(Vector3.forward, dir);
            Vector3 centro = (inicio + fim) * 0.5f;
            float hz = comp * 0.5f;
            var faixa = FaixasMadeiraJangada[1];
            Color32 cor = CorMadeiraCasco(centro.y, Vector3.up, ehTier2, ehMadeiraClara: false, indiceFaixa: 1);
            float uLen = comp / EscalaUMadeiraCasco;

            Vector3[] ladosN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down };
            Vector3[,] quadLocal =
            {
                { new Vector3( raio, -raio, -hz), new Vector3( raio,  raio, -hz), new Vector3( raio,  raio,  hz), new Vector3( raio, -raio,  hz) },
                { new Vector3(-raio, -raio,  hz), new Vector3(-raio,  raio,  hz), new Vector3(-raio,  raio, -hz), new Vector3(-raio, -raio, -hz) },
                { new Vector3(-raio,  raio, -hz), new Vector3(-raio,  raio,  hz), new Vector3( raio,  raio,  hz), new Vector3( raio,  raio, -hz) },
                { new Vector3(-raio, -raio,  hz), new Vector3(-raio, -raio, -hz), new Vector3( raio, -raio, -hz), new Vector3( raio, -raio,  hz) },
            };

            for (int f = 0; f < 4; f++)
            {
                Vector3 n = (rot * ladosN[f]).normalized;
                Vector3 p0 = centro + rot * quadLocal[f, 0];
                Vector3 p1 = centro + rot * quadLocal[f, 1];
                Vector3 p2 = centro + rot * quadLocal[f, 2];
                Vector3 p3 = centro + rot * quadLocal[f, 3];
                bool uNoEixo02 = f >= 2;
                AdicionarFaceTabuaQuad(verts, norms, uvs, cores, tris, n, cor,
                    p0, new Vector2(0f, faixa.v0),
                    p1, new Vector2(uNoEixo02 ? uLen : 0f, uNoEixo02 ? faixa.v0 : faixa.v1),
                    p2, new Vector2(uLen, faixa.v1),
                    p3, new Vector2(uNoEixo02 ? 0f : uLen, uNoEixo02 ? faixa.v1 : faixa.v0));
            }

            // Tampa na ponta dianteira do gurupés
            AdicionarFaceTabuaQuad(verts, norms, uvs, cores, tris, dir, cor,
                centro + rot * new Vector3(-raio, -raio, hz), new Vector2(0f, faixa.v0),
                centro + rot * new Vector3( raio, -raio, hz), new Vector2(0.1f, faixa.v0),
                centro + rot * new Vector3( raio,  raio, hz), new Vector2(0.1f, faixa.v1),
                centro + rot * new Vector3(-raio,  raio, hz), new Vector2(0f, faixa.v1));
        }

        private static void AdicionarFaceTabuaQuad(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color32> cores, List<int> tris,
            Vector3 normalAlvo, Color32 cor,
            Vector3 p0, Vector2 uv0, Vector3 p1, Vector2 uv1, Vector3 p2, Vector2 uv2, Vector3 p3, Vector2 uv3)
        {
            Vector3 nGeo = Vector3.Cross(p1 - p0, p2 - p0);
            if (nGeo.sqrMagnitude < 1e-10f) return;
            nGeo.Normalize();
            bool inverter = Vector3.Dot(nGeo, normalAlvo) < 0f;
            Vector3 nFinal = inverter ? -nGeo : nGeo;

            int b = verts.Count;
            verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
            uvs.Add(uv0); uvs.Add(uv1); uvs.Add(uv2); uvs.Add(uv3);
            for (int i = 0; i < 4; i++) { norms.Add(nFinal); cores.Add(cor); }

            if (inverter)
            {
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
            }
            else
            {
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }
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
                        YConvesNavio, k, xMeioLarg, escalaU, ehTier2 ? 17 : 7, ehTier2);
                }

                // Parte afilada na proa (trapézio acompanhando a curva exata da proa).
                if (zMax0 > zRetoMax + 0.01f || zMax1 > zRetoMax + 0.01f)
                {
                    float za0 = Mathf.Max(zRetoMax, zPopaConves);
                    float zb0 = Mathf.Max(za0 + 0.01f, zMax0);
                    float zb1 = Mathf.Max(za0 + 0.01f, zMax1);
                    AdicionarQuadTabuaConves(verts, norms, uvs, cores, tris,
                        x0, x1, za0, zb0, za0, zb1,
                        YConvesNavio, k, xMeioLarg, escalaU, ehTier2 ? 17 : 7, ehTier2);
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
                    YTombadilhoNavio, k + 3, xMeioLarg, escalaU, ehTier2 ? 29 : 13, ehTier2);

                // Faixa central entre as duas escadas (|x| <= 0.84 * sx).
                float cx0 = Mathf.Max(x0, -xMeioCentro);
                float cx1 = Mathf.Min(x1, xMeioCentro);
                if (cx1 - cx0 > 0.02f)
                {
                    AdicionarQuadTabuaConves(verts, norms, uvs, cores, tris,
                        cx0, cx1, zTopoEscada, zFrenteTomb, zTopoEscada, zFrenteTomb,
                        YTombadilhoNavio, k + 3, xMeioLarg, escalaU, ehTier2 ? 29 : 13, ehTier2);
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
            float y, int indiceTabua, float xMaxBorda, float escalaU, int semente, bool ehTier2)
        {
            int b = verts.Count;
            var faixa = FaixasMadeiraJangada[(indiceTabua + semente) & 3];
            float uOff = ((indiceTabua * 0.37f + semente * 0.13f) % 1f);
            float dirU = (indiceTabua & 1) == 0 ? 1f : -1f;

            // T1: madeira natural clara da jangada; T2: madeira levemente mais envelhecida/escura combinando com o casco.
            float fatorTier = ehTier2 ? 0.78f : 1.00f;
            byte tom0 = (byte)Mathf.RoundToInt(TomAoBordaConves(x0, xMaxBorda) * fatorTier);
            byte tom1 = (byte)Mathf.RoundToInt(TomAoBordaConves(x1, xMaxBorda) * fatorTier);
            var cor0 = new Color32(tom0, (byte)Mathf.Max(0, tom0 - (ehTier2 ? 6 : 2)), (byte)Mathf.Max(0, tom0 - (ehTier2 ? 12 : 4)), 255);
            var cor1 = new Color32(tom1, (byte)Mathf.Max(0, tom1 - (ehTier2 ? 6 : 2)), (byte)Mathf.Max(0, tom1 - (ehTier2 ? 12 : 4)), 255);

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

        /// <summary>
        /// A8-06: instancia um canhão decorativo do Kenney Pirate Kit (<c>cannon.fbx</c>) saindo pela portinhola
        /// lateral do costado (sem colisor, sem PontoFracoNavio, sem AlvoCombate; entra na combinação por material).
        /// </summary>
        private static void InstanciarCanhaoDecorativoPortinhola(
            Transform pai, string nomeObj, Material matKenney, PontoPortinhola portinhola,
            float comprimentoAlvo, bool inverterZ)
        {
            string caminho = PastaKenneyNavio + "cannon.fbx";
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
            if (fbx == null) return;

            var container = new GameObject(nomeObj);
            container.transform.SetParent(pai, false);
            Quaternion rot = Quaternion.Euler(0f, portinhola.AnguloY, 0f);
            Vector3 fora = rot * Vector3.forward;
            // Posiciona a culatra embutida na espessura do casco e projeta ~50 cm do cano para fora da portinhola.
            container.transform.localPosition = portinhola.PosicaoExterna + fora * 0.08f + Vector3.down * 0.02f;
            container.transform.localRotation = rot;

            var corpo = (GameObject)Object.Instantiate(fbx);
            corpo.name = "Malha";
            corpo.transform.SetParent(container.transform, false);
            corpo.transform.localPosition = Vector3.zero;
            corpo.transform.localRotation = inverterZ ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            corpo.transform.localScale = Vector3.one;
            PrepararRenderizadoresSemColisor(corpo, matKenney, sombra: false);

            Bounds b = LimitesLocaisNavio(container);
            float maior = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (maior > 1e-4f)
                corpo.transform.localScale = Vector3.one * (comprimentoAlvo / maior);

            Bounds b2 = LimitesLocaisNavio(container);
            corpo.transform.localPosition = new Vector3(-b2.center.x, -b2.center.y, -b2.center.z);
        }

        private static void AdicionarCanhoesDecorativosLaterais(
            Transform pai, Material matKenney, List<PontoPortinhola> portinholas, float comprimentoAlvo, bool inverterZ)
        {
            if (portinholas == null || portinholas.Count == 0) return;
            for (int i = 0; i < portinholas.Count; i++)
            {
                PontoPortinhola pt = portinholas[i];
                string sufixoLado = pt.Lado > 0 ? "Est" : "Bom";
                InstanciarCanhaoDecorativoPortinhola(
                    pai, $"CanhaoDeco_{sufixoLado}_{i}", matKenney, pt, comprimentoAlvo, inverterZ);
            }
        }

        private static void MontarDecoracaoTier1(
            Transform raiz, Material matKenney, Material matKayKit, MalhasKenneyNavio malhasKenney,
            List<Transform> excluirCombinacao)
        {
            var deco = new GameObject("Decoracao_T1");
            deco.transform.SetParent(raiz, false);

            // 1. Acabamentos Kenney: canhões decorativos nas portinholas laterais (A8-06), pilhas de balas e flâmula no gurupés real.
            AdicionarCanhoesDecorativosLaterais(
                deco.transform, matKenney, malhasKenney.PortinholasLateraisT1,
                comprimentoAlvo: 0.92f, inverterZ: malhasKenney.InverterZCanhaoDeco);
            AdicionarPilhaBalasCanhao(deco.transform, "Balas_Bombordo", matKenney, new Vector3(-1.38f, YConvesNavio, 1.66f));
            AdicionarPilhaBalasCanhao(deco.transform, "Balas_Estibordo", matKenney, new Vector3(1.38f, YConvesNavio, 1.66f));
            InstanciarKenneyBandeira("flag-pennant", deco.transform, "FlamulaProa_T1", matKenney,
                alturaAlvo: 1.45f, malhasKenney.PontaGurupesT1, new Vector3(0f, 90f, 0f), sombra: false);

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
            Transform raiz, Material matKenney, Material matKayKit, MalhasKenneyNavio malhasKenney,
            List<Transform> excluirCombinacao)
        {
            var deco = new GameObject("Decoracao_T2");
            deco.transform.SetParent(raiz, false);

            // 1. Acabamentos Kenney T2: canhões decorativos nas portinholas laterais (A8-06), 2 bandeiras na popa, bote no costado, balas e flâmula no gurupés real.
            AdicionarCanhoesDecorativosLaterais(
                deco.transform, matKenney, malhasKenney.PortinholasLateraisT2,
                comprimentoAlvo: 0.98f, inverterZ: malhasKenney.InverterZCanhaoDeco);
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

            // Flâmula pirata preta cravada na ponta do gurupés real da proa.
            InstanciarKenneyBandeira("flag-pirate-pennant", deco.transform, "FlamulaProa_T2", matKenney,
                alturaAlvo: 1.65f, malhasKenney.PontaGurupesT2, new Vector3(0f, 90f, 0f), sombra: false);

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
