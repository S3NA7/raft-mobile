using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// M1-02 — Peças do Kenney Pirate Kit (CC0) integradas aos Navios Piratas Tier 1 e Tier 2:
    /// copia somente os FBX necessários de <c>Arte/Fontes/Pacotes/kenney_pirate-kit/Models/FBX format/</c>
    /// para <c>Assets/_Projeto/Modelos/Navio/Kenney/</c>, unifica tudo no shader <c>Jogo/Toon</c>
    /// (2 materiais por navio: casco em cor de vértice + peças Kenney com colormap), e assa as malhas
    /// normalizadas de velas (clara/remendada no T1; escuras com caveira 3D no T2; rasgadas sólidas sem
    /// transparência), baú articulado (base + tampa na dobradiça) e enxárcias em
    /// <c>Assets/_Projeto/Modelos/Navio/KenneyAssados/</c>.
    /// </summary>
    public static partial class MontarNavio
    {
        private const string PastaKenneyNavio = PastaModelos + "Kenney/";
        private const string PastaKenneyAssados = PastaModelos + "KenneyAssados/";
        private const string CaminhoTexturaKenneyExistente = Raiz + "/Modelos/Kenney/pirate-kit/Textures/colormap.png";
        private const string CaminhoTexturaKenneyLocal = PastaKenneyNavio + "Textures/colormap.png";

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
            "ship-pirate-large",
        };

        // Coordenadas UV verificadas no colormap.png do Kenney Pirate Kit (8 colunas × 4 linhas; v=0 na base).
        private static readonly Vector2 UvLonaClara = new Vector2(0.5625f, 0.125f);        // branco/creme claro
        private static readonly Vector2 UvLonaRemendoBege = new Vector2(0.0625f, 0.35f);   // creme-bege quente
        private static readonly Vector2 UvLonaRemendoAreia = new Vector2(0.9375f, 0.125f); // bege areia / lona gasta
        private static readonly Vector2 UvLonaRemendoVerm = new Vector2(0.5625f, 0.35f);   // vermelho pirata desbotado
        private static readonly Vector2 UvLonaEscura = new Vector2(0.3125f, 0.125f);       // cinza-chumbo pirata
        private static readonly Vector2 UvLonaChamusco = new Vector2(0.0625f, 0.125f);     // preto/chumbo escuro
        private static readonly Vector2 UvMadeiraVerga = new Vector2(0.8125f, 0.125f);     // madeira marrom quente
        private static readonly Vector2 UvCorda = new Vector2(0.9375f, 0.175f);            // corda bege

        private struct MalhasKenneyNavio
        {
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

        // ---------- Assamento das malhas Kenney (velas, baú articulado e enxárcias) ----------

        private static MalhasKenneyNavio PrepararMalhasKenneyNavio()
        {
            GarantirPastaAsset(Raiz + "/Modelos/Navio/KenneyAssados");

            var m = new MalhasKenneyNavio();
            m.VelaT1ClaraRemendada = AssarVelaT1ClaraRemendada();
            m.VelaT1Rasgada = AssarVelaRasgada("VelaT1_Rasgada", largura: 5.55f, altura: 3.15f, escuraComCaveira: false);
            m.VelaT2PrincipalCaveira = AssarVelaKenneyExtraida("ship-pirate-large", "sail-a", "VelaT2_PrincipalCaveira", larguraAlvo: 6.15f, alturaAlvo: 4.50f, adicionarFaixaVermelha: false);
            m.VelaT2ProaEscura = AssarVelaKenneyExtraida("ship-pirate-large", "sail-b", "VelaT2_ProaEscura", larguraAlvo: 6.05f, alturaAlvo: 4.35f, adicionarFaixaVermelha: true);
            m.VelaT2RasgadaPrincipal = AssarVelaRasgada("VelaT2_RasgadaPrincipal", largura: 6.15f, altura: 3.45f, escuraComCaveira: true);
            m.VelaT2RasgadaProa = AssarVelaRasgada("VelaT2_RasgadaProa", largura: 5.85f, altura: 3.15f, escuraComCaveira: true);
            AssarBauKenney(out m.BauBase, out m.BauTampa, out m.DobradicaBau);

            // Enxárcias saindo do corrimão da amurada (acima da cabeça do jogador) até o cesto da gávea.
            m.EnxarciaT1 = AssarEnxarcia("EnxarciaT1",
                xBase: 2.24f, yBase: 0.92f, zBaseCentro: 0f, aberturaZBase: 1.05f,
                xTopo: 0.56f, yTopo: 6.48f, zTopoCentro: 0f, aberturaZTopo: 0.28f);
            m.EnxarciaT2Principal = AssarEnxarcia("EnxarciaT2_Principal",
                xBase: 2.74f, yBase: 1.08f, zBaseCentro: -0.60f, aberturaZBase: 1.22f,
                xTopo: 0.62f, yTopo: 7.50f, zTopoCentro: -0.60f, aberturaZTopo: 0.30f);
            m.EnxarciaT2Proa = AssarEnxarcia("EnxarciaT2_Proa",
                xBase: 2.34f, yBase: 1.12f, zBaseCentro: 4.40f, aberturaZBase: 0.92f,
                xTopo: 0.50f, yTopo: 6.05f, zTopoCentro: 4.40f, aberturaZTopo: 0.24f);
            m.InverterZCanhao = DetectarInversaoZCanhao(PastaKenneyNavio + "cannon-mobile.fbx");

            return m;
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

        // ---------- Acabamentos decorativos Kenney por Tier (0 colisores, 0 luzes) ----------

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

        private static void MontarDecoracaoTier1(Transform raiz, Material matKenney)
        {
            var deco = new GameObject("DecoracaoKenney_T1");
            deco.transform.SetParent(raiz, false);

            // Pilhas de balas perto dos 2 canhões (encostadas na amurada, fora da caminhada).
            AdicionarPilhaBalasCanhao(deco.transform, "Balas_Bombordo", matKenney, new Vector3(-1.88f, 1.60f, 1.05f));
            AdicionarPilhaBalasCanhao(deco.transform, "Balas_Estibordo", matKenney, new Vector3(1.88f, 1.60f, 1.05f));

            // Props leves na proa (longe dos 3 containers de saque na popa e fora do corredor central).
            InstanciarKenneyNormalizadoUniforme("barrel", deco.transform, "BarrilProa_Deco", matKenney,
                alvo: 0.72f, usarAlturaY: true, new Vector3(-1.42f, 1.60f, 3.65f), new Vector3(0f, 18f, 0f), sombra: false);
            InstanciarKenneyNormalizadoUniforme("crate", deco.transform, "CaixoteProa_Deco", matKenney,
                alvo: 0.64f, usarAlturaY: true, new Vector3(1.40f, 1.60f, 3.55f), new Vector3(0f, -24f, 0f), sombra: false);

            // Flâmula clara cravada na cruz do gurupés da proa (pano voa em -Z; reforça leitura de Tier 1 à distância).
            InstanciarKenneyBandeira("flag-pennant", deco.transform, "FlamulaProa_T1", matKenney,
                alturaAlvo: 1.55f, new Vector3(0f, 3.16f, 7.04f), new Vector3(0f, 90f, 0f), sombra: false);
        }

        private static void MontarDecoracaoTier2(Transform raiz, Material matKenney)
        {
            var deco = new GameObject("DecoracaoKenney_T2");
            deco.transform.SetParent(raiz, false);

            // 1. Tombadilho destacado: 2 bandeiras piratas inclinadas para trás nos cantos de popa + coroamento de pranchas.
            InstanciarKenneyBandeira("flag-pirate", deco.transform, "BandeiraPopa_Bombordo", matKenney,
                alturaAlvo: 2.35f, new Vector3(-2.02f, 3.52f, -7.48f), new Vector3(0f, 90f, -16f), sombra: false);
            InstanciarKenneyBandeira("flag-pirate", deco.transform, "BandeiraPopa_Estibordo", matKenney,
                alturaAlvo: 2.35f, new Vector3(2.02f, 3.52f, -7.48f), new Vector3(0f, 90f, -16f), sombra: false);

            // Coroamento de madeira clara no parapeito da popa e na borda frontal do tombadilho (sem bloquear rampa x=-1.85).
            InstanciarKenneyNormalizadoBox("platform-planks", deco.transform, "CoroamentoTomb_Popa", matKenney,
                new Vector3(4.10f, 0.12f, 0.28f), new Vector3(0f, 3.52f, -7.52f), Vector3.zero, sombra: false);
            InstanciarKenneyNormalizadoBox("platform-planks", deco.transform, "BordaTomb_Frente", matKenney,
                new Vector3(3.45f, 0.14f, 0.26f), new Vector3(0.62f, YTombadilho - 0.04f, -3.92f), Vector3.zero, sombra: false);

            // Bote a remo pendurado no costado externo estibordo do tombadilho (área sem canhão, escada ou atirador).
            InstanciarKenneyNormalizadoUniforme("boat-row-small", deco.transform, "BoteSalvaVidas", matKenney,
                alvo: 2.35f, usarAlturaY: false, new Vector3(3.02f, 2.15f, -5.80f), new Vector3(0f, 0f, -14f), sombra: true);

            // 2. Enfeites de convés e tombadilho (fora da rampa x=-1.85, dos atiradores e dos containers de saque).
            AdicionarPilhaBalasCanhao(deco.transform, "Balas_EstProa", matKenney, new Vector3(2.15f, YConves, 1.92f));
            AdicionarPilhaBalasCanhao(deco.transform, "Balas_EstPopa", matKenney, new Vector3(2.22f, YConves, -3.02f));
            AdicionarPilhaBalasCanhao(deco.transform, "Balas_BomCentro", matKenney, new Vector3(-2.22f, YConves, 0.14f));

            // Caixote de garrafas no canto estibordo do tombadilho (ao lado do Baú do Capitão, longe do Atirador em x=-1.72).
            InstanciarKenneyNormalizadoUniforme("crate-bottles", deco.transform, "CaixoteGarrafas_Tomb", matKenney,
                alvo: 0.72f, usarAlturaY: true, new Vector3(1.56f, YTombadilho, -6.65f), new Vector3(0f, -28f, 0f), sombra: false);
            InstanciarKenneyNormalizadoUniforme("bottle-large", deco.transform, "Garrafa_Tomb", matKenney,
                alvo: 0.34f, usarAlturaY: true, new Vector3(1.46f, YTombadilho, -5.92f), new Vector3(0f, 15f, 0f), sombra: false);

            // Barril de suprimento encostado na proa a estibordo.
            InstanciarKenneyNormalizadoUniforme("barrel", deco.transform, "BarrilProa_Deco", matKenney,
                alvo: 0.76f, usarAlturaY: true, new Vector3(1.38f, YConves, 4.35f), new Vector3(0f, -15f, 0f), sombra: false);

            // Flâmula pirata preta cravada na cruz do gurupés da proa.
            InstanciarKenneyBandeira("flag-pirate-pennant", deco.transform, "FlamulaProa_T2", matKenney,
                alturaAlvo: 1.75f, new Vector3(0f, 3.36f, 8.40f), new Vector3(0f, 90f, 0f), sombra: false);
        }
    }
}
