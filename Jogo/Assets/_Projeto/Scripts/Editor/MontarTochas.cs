using System;
using System.Collections.Generic;
using System.IO;
using Jogo.Interacao;
using Jogo.Itens;
using Jogo.Mundo;
using Jogo.Mundo.Caverna;
using Jogo.Mundo.Pirata;
using Jogo.Mundo.Savana;
using Jogo.Mundo.Vulcao;
using Jogo.Puzzles;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using static Jogo.Ferramentas.ImportarPacotesKayKit;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Bloco A (A2 + A7) — Montador central de tochas, chamas de partículas e luz falsa (sem Point Light):
    /// 1. Prefabs em <c>Resources/Modelos/Tochas/</c>:
    ///    - <c>TochaParede.prefab</c>: suporte <c>torch_mounted</c> (KayKit Dungeon) + chama de partículas (8–10) + faíscas (2–3) + halo aditivo;
    ///    - <c>TochaParedeApagada.prefab</c>: <c>torch_burnt</c> (KayKit RPGTools) inclinada na parede + <see cref="GatilhoBraseiro"/> (acende com a tocha da mão);
    ///    - <c>TochaApagadaChao.prefab</c>: <c>torch_burnt</c> (KayKit RPGTools) deitada no chão, decorativa, na camada 8 ("Detalhe");
    ///    - <c>TochaEquipada.prefab</c>: <c>torch</c> (KayKit RPGTools) em 1ª pessoa + chama de partículas + <see cref="LuzTocha"/> (única luz real da Caverna, sem sombra);
    ///    - <c>ChamaTocha.prefab</c> e <c>ChamaPequena.prefab</c> (velas e lanternas via <see cref="AdicionarChamaPequena"/>).
    /// 2. <see cref="AquecerVizinhos"/>: assa tom quente âmbar em cor de vértice nas malhas próximas às tochas acesas
    ///    antes do <see cref="CombinadorIlha"/>, legível nos perfis Alto, Médio e Baixo sem custo de GPU em runtime.
    ///
    /// Uso pelo terminal:
    ///   ferramentas\rodar-no-unity.ps1 -Metodo Jogo.Ferramentas.MontarTochas.Montar
    /// </summary>
    public static class MontarTochas
    {
        private const string Marca = "[MontarTochas]";
        private const string Raiz = "Assets/_Projeto";

        public const string PastaPrefabs = Raiz + "/Resources/Modelos/Tochas";
        public const string PastaMateriais = Raiz + "/Materiais/Tochas";
        private const string PastaMalhasAquecidas = PastaMateriais + "/MalhasAquecidas";

        public const string CaminhoPrefabTochaParede = PastaPrefabs + "/TochaParede.prefab";
        public const string CaminhoPrefabTochaParedeApagada = PastaPrefabs + "/TochaParedeApagada.prefab";
        public const string CaminhoPrefabTochaApagadaChao = PastaPrefabs + "/TochaApagadaChao.prefab";
        public const string CaminhoPrefabTochaEquipada = PastaPrefabs + "/TochaEquipada.prefab";
        public const string CaminhoPrefabChamaTocha = PastaPrefabs + "/ChamaTocha.prefab";
        public const string CaminhoPrefabChamaPequena = PastaPrefabs + "/ChamaPequena.prefab";

        private const string CaminhoMatHaloTocha = PastaMateriais + "/MatHaloTocha.mat";
        private const string CaminhoMatHaloTochaMao = PastaMateriais + "/MatHaloTochaMao.mat";
        private const string CaminhoMalhaHalo = PastaMateriais + "/MalhaHaloTocha.asset";
        private const string CaminhoShaderHalo = Raiz + "/Shaders/HaloAditivo.shader";
        private const string CaminhoItemTocha = Raiz + "/Resources/Itens/tocha.asset";

        // Encaixe exato no copo de torch_mounted.fbx (KayKit Dungeon).
        private static readonly Vector3 OffsetChamaTorchMounted = new Vector3(0f, 0.56f, 0.35f);
        private const float AlturaTochaParedeApagada = 0.68f;
        private const float InclinacaoParedeApagadaGraus = 26f;
        private const float AlturaTochaChao = 0.68f;
        private const float AlturaTochaMao = 0.62f;

        private const float RaioAquecimentoTocha = 4.8f;
        private const float RaioAquecimentoVela = 2.0f;

        private readonly struct FonteCalor
        {
            public readonly Vector3 PosicaoMundo;
            public readonly float Raio;
            public readonly float Peso;

            public FonteCalor(Vector3 posicaoMundo, float raio, float peso)
            {
                PosicaoMundo = posicaoMundo;
                Raio = raio;
                Peso = peso;
            }
        }

        [MenuItem("Jogo/Montar tochas (A2)", priority = 47)]
        public static void Montar()
        {
            ImportarPacotesKayKit.GarantirImportados();

            GarantirPasta(PastaPrefabs);
            GarantirPasta(PastaMateriais);

            MontarEfeitos.GarantirMateriaisChamaTocha(out Material matChama, out Material matFaisca);
            Material matHalo = ObterMaterialHalo(CaminhoMatHaloTocha, "MatHaloTocha",
                corBase: new Color(1.00f, 0.52f, 0.14f, 0.44f),
                corNucleo: new Color(1.00f, 0.90f, 0.56f, 1.00f),
                intensidade: 1.05f, queda: 2.5f, pesoNucleo: 0.46f);
            Material matHaloMao = ObterMaterialHalo(CaminhoMatHaloTochaMao, "MatHaloTochaMao",
                corBase: new Color(1.00f, 0.56f, 0.16f, 0.24f),
                corNucleo: new Color(1.00f, 0.92f, 0.62f, 1.00f),
                intensidade: 0.85f, queda: 2.8f, pesoNucleo: 0.42f);
            Mesh malhaHalo = ObterMalhaHalo();
            Material matItens = CarregarMaterialKayKitPadrao();

            CriarPrefabChamaTocha(matChama, matFaisca, malhaHalo, matHalo);
            CriarPrefabChamaPequena(matChama, malhaHalo, matHalo);
            CriarPrefabTochaParede(matItens, matChama, matFaisca, malhaHalo, matHalo);
            CriarPrefabTochaParedeApagada(matItens, matChama, matFaisca, malhaHalo, matHalo);
            CriarPrefabTochaApagadaChao(matItens);
            GameObject prefabEquipada = CriarPrefabTochaEquipada(matItens, matChama, matFaisca, malhaHalo, matHaloMao);

            VincularItemTocha(prefabEquipada);

            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} Prefabs de tochas, chamas de partículas e halos aditivos montados em {PastaPrefabs}.");
        }

        /// <summary>
        /// Garante que todos os prefabs em <c>Resources/Modelos/Tochas/</c> existam e estejam prontos;
        /// os montadores de ilha/navio chamam no início.
        /// </summary>
        public static void GarantirPrefabs()
        {
            GameObject prefabEquipada = AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoPrefabTochaEquipada);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoPrefabTochaParede) != null
                && AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoPrefabTochaParedeApagada) != null
                && AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoPrefabTochaApagadaChao) != null
                && prefabEquipada != null
                && AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoPrefabChamaTocha) != null
                && AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoPrefabChamaPequena) != null
                && AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatHaloTocha) != null
                && AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatHaloTochaMao) != null
                && AssetDatabase.LoadAssetAtPath<Mesh>(CaminhoMalhaHalo) != null
                && AssetDatabase.LoadAssetAtPath<Material>(MontarEfeitos.CaminhoMatChamaTocha) != null
                && AssetDatabase.LoadAssetAtPath<Material>(MontarEfeitos.CaminhoMatFaiscaTocha) != null)
            {
                VincularItemTocha(prefabEquipada);
                return;
            }

            Montar();
        }

        /// <summary>
        /// Instancia uma tocha de parede (acesa ou apagada acendível via <see cref="GatilhoBraseiro"/>),
        /// fora da combinação estática, com fase orgânica própria e material do bioma (≤ 4 materiais/ilha).
        /// </summary>
        public static GameObject InstanciarTochaParede(Transform pai, Vector3 posicaoLocal, Quaternion rotacaoLocal, bool acesa, string nome)
        {
            GarantirPrefabs();

            string caminho = acesa ? CaminhoPrefabTochaParede : CaminhoPrefabTochaParedeApagada;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
            if (prefab == null)
                throw new InvalidOperationException($"{Marca} Prefab não encontrado: {caminho}");

            GameObject obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pai);
            obj.name = string.IsNullOrEmpty(nome) ? (acesa ? "TochaParede" : "TochaParedeApagada") : nome;
            obj.transform.localPosition = posicaoLocal;
            obj.transform.localRotation = rotacaoLocal;
            obj.transform.localScale = Vector3.one;

            AplicarMaterialDoContexto(obj, pai);
            AjustarFaseHalo(obj, posicaoLocal);

            if (!acesa)
            {
                var gatilho = obj.GetComponent<GatilhoBraseiro>();
                if (gatilho != null)
                {
                    string prefixo = ObterIdBiomaContexto(pai);
                    string idLimpo = SanitizarId(obj.name);
                    var so = new SerializedObject(gatilho);
                    so.FindProperty("id").stringValue = $"{prefixo}/tocha/{idLimpo}";
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            LimparFlagsStatic(obj);
            return obj;
        }

        /// <summary>
        /// Instancia uma tocha queimada deitada no chão (<c>torch_burnt</c> do RPGTools), decorativa,
        /// na camada 8 ("Detalhe") e sem sombra.
        /// </summary>
        public static GameObject InstanciarTochaApagadaChao(Transform pai, Vector3 posicaoLocal, Quaternion rotacaoLocal, string nome)
        {
            GarantirPrefabs();

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoPrefabTochaApagadaChao);
            if (prefab == null)
                throw new InvalidOperationException($"{Marca} Prefab não encontrado: {CaminhoPrefabTochaApagadaChao}");

            GameObject obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pai);
            obj.name = string.IsNullOrEmpty(nome) ? "TochaApagadaChao" : nome;
            obj.transform.localPosition = posicaoLocal;
            obj.transform.localRotation = rotacaoLocal;
            obj.transform.localScale = Vector3.one;

            AplicarMaterialDoContexto(obj, pai);
            DefinirCamadaRecursiva(obj, RaizIlha.CamadaDetalhe);
            LimparFlagsStatic(obj);
            return obj;
        }

        /// <summary>
        /// Adiciona uma chama pequena de partículas (4–5 partículas, sem faíscas) + mini halo aditivo
        /// em um ponto de vela ou lanterna. Respeita a camada do ponto (ex.: camada 8 "Detalhe").
        /// </summary>
        public static void AdicionarChamaPequena(Transform ponto)
        {
            if (ponto == null) return;
            GarantirPrefabs();

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoPrefabChamaPequena);
            if (prefab == null)
                throw new InvalidOperationException($"{Marca} Prefab não encontrado: {CaminhoPrefabChamaPequena}");

            GameObject obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, ponto);
            obj.name = "ChamaPequena";
            obj.transform.localPosition = Vector3.zero;
            obj.transform.localRotation = Quaternion.identity;
            obj.transform.localScale = Vector3.one;

            DefinirCamadaRecursiva(obj, ponto.gameObject.layer);
            AjustarFaseHalo(obj, ponto.position);
            LimparFlagsStatic(obj);
        }

        /// <summary>
        /// Assa um tom quente âmbar na cor de vértice das malhas <c>Jogo/Toon</c> próximas às tochas acesas
        /// (e levemente perto de velas/lanternas) sob <paramref name="raizIlha"/>.
        /// Deve ser chamado ANTES de <see cref="CombinadorIlha.CombinarIlha"/>.
        /// Zero Point Light e zero custo em tempo de execução; legível no perfil Baixo.
        /// </summary>
        public static void AquecerVizinhos(Transform raizIlha)
        {
            if (raizIlha == null) return;

            var fontes = ColetarFontesCalorAtivas(raizIlha);
            if (fontes.Count == 0)
            {
                Debug.Log($"{Marca} AquecerVizinhos({raizIlha.name}): nenhuma tocha/vela acesa encontrada.");
                return;
            }

            string idBioma = SanitizarId(ObterIdBiomaContexto(raizIlha));
            string pastaDestino = PastaMalhasAquecidas + "/" + idBioma;
            GarantirPasta(pastaDestino);

            Color luzAmbar = CorLinear(0xFF, 0xAC, 0x42);

            MeshFilter[] filtros = raizIlha.GetComponentsInChildren<MeshFilter>(true);
            var candidatos = new List<MeshFilter>(64);

            for (int i = 0; i < filtros.Length; i++)
            {
                MeshFilter mf = filtros[i];
                if (!EhMalhaElegivelParaAquecer(mf, raizIlha)) continue;

                Bounds boundsMundo = TransformarLimites(mf.sharedMesh.bounds, mf.transform.localToWorldMatrix);
                if (!EstaNoRaioDeAlgumaFonte(boundsMundo, fontes)) continue;

                candidatos.Add(mf);
            }

            if (candidatos.Count == 0)
            {
                RemoverAssetsAntigos(pastaDestino, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                return;
            }

            // Libera leitura dos FBX originais em lote e restaura no finally.
            var fbxParaRestaurar = LiberarLeituraFbx(candidatos);
            var caminhosGerados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var contadorPorNome = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int malhasModificadas = 0;

            try
            {
                for (int c = 0; c < candidatos.Count; c++)
                {
                    MeshFilter mf = candidatos[c];
                    Mesh malhaOrig = mf.sharedMesh;
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (malhaOrig == null || mr == null || !malhaOrig.isReadable) continue;

                    Vector3[] verts = malhaOrig.vertices;
                    if (verts == null || verts.Length == 0) continue;

                    Vector3[] norms = malhaOrig.normals;
                    Vector2[] uvs = malhaOrig.uv;
                    Vector4[] tangs = malhaOrig.tangents;
                    Color[] coresOrig = malhaOrig.colors;
                    int subMeshCount = Math.Max(1, malhaOrig.subMeshCount);
                    int[][] subTris = new int[subMeshCount][];
                    for (int s = 0; s < subMeshCount; s++)
                        subTris[s] = malhaOrig.GetTriangles(s);

                    bool temNorms = norms != null && norms.Length == verts.Length;
                    bool temUvs = uvs != null && uvs.Length == verts.Length;
                    bool temTangs = tangs != null && tangs.Length == verts.Length;
                    bool temCores = coresOrig != null && coresOrig.Length == verts.Length;
                    bool ehTexturizado = mr.sharedMaterial != null && mr.sharedMaterial.GetTexture("_BaseMap") != null;
                    bool ehTerreno = mf.gameObject.name.StartsWith("Terreno_", StringComparison.Ordinal);

                    Matrix4x4 localParaMundo = mf.transform.localToWorldMatrix;
                    float det = localParaMundo.determinant;
                    Matrix4x4 normalParaMundo = Mathf.Abs(det) > 1e-10f ? localParaMundo.inverse.transpose : Matrix4x4.identity;

                    var coresNovas = new Color[verts.Length];
                    bool algumAquecido = false;
                    float intensidadeCorVertice = ehTerreno ? 0.84f : 0.74f;

                    for (int v = 0; v < verts.Length; v++)
                    {
                        Vector3 pMundo = localParaMundo.MultiplyPoint3x4(verts[v]);
                        Vector3 nMundo = temNorms
                            ? normalParaMundo.MultiplyVector(norms[v]).normalized
                            : Vector3.up;

                        float somaLuz = 0f;
                        for (int f = 0; f < fontes.Count; f++)
                        {
                            FonteCalor fonte = fontes[f];
                            Vector3 paraLuz = fonte.PosicaoMundo - pMundo;
                            float distQuad = paraLuz.sqrMagnitude;
                            float raioQuad = fonte.Raio * fonte.Raio;
                            if (distQuad >= raioQuad) continue;

                            float dist = Mathf.Sqrt(distQuad);
                            float frac = 1f - dist / fonte.Raio;
                            float queda = Mathf.Pow(frac, 1.55f);
                            Vector3 dir = dist > 1e-4f ? paraLuz / dist : Vector3.up;
                            float ndl = Mathf.Clamp01(Vector3.Dot(nMundo, dir) * 0.65f + 0.35f);
                            somaLuz += queda * ndl * fonte.Peso;
                        }

                        Color baseCor = temCores ? coresOrig[v] : Color.white;

                        if (somaLuz > 0.003f)
                        {
                            algumAquecido = true;
                            if (ehTexturizado)
                            {
                                // Preserva 100% a paleta fora do raio (Color.white) e aquece para âmbar dourado perto da chama.
                                float peso = Mathf.Clamp01(somaLuz * 1.10f);
                                float r = Mathf.Clamp01(baseCor.r + 0.12f * peso);
                                float g = Mathf.Clamp01(baseCor.g * Mathf.Lerp(1f, 0.84f, peso) + 0.03f * peso);
                                float b = Mathf.Clamp01(baseCor.b * Mathf.Lerp(1f, 0.46f, peso));
                                coresNovas[v] = new Color(r, g, b, baseCor.a);
                            }
                            else
                            {
                                float peso = Mathf.Clamp01(somaLuz * intensidadeCorVertice);
                                float r = Mathf.Clamp01(baseCor.r + luzAmbar.r * peso * 0.90f);
                                float g = Mathf.Clamp01(baseCor.g + luzAmbar.g * peso * 0.80f);
                                float b = Mathf.Clamp01(baseCor.b * (1f - peso * 0.42f) + luzAmbar.b * peso * 0.56f);
                                coresNovas[v] = new Color(r, g, b, baseCor.a);
                            }
                        }
                        else
                        {
                            coresNovas[v] = baseCor;
                        }
                    }

                    if (!algumAquecido) continue;

                    string nomeBase = SanitizarId(ObterNomeDescritivo(mf.transform, raizIlha));
                    contadorPorNome.TryGetValue(nomeBase, out int idx);
                    contadorPorNome[nomeBase] = idx + 1;
                    string sufixo = idx == 0 ? "" : "_" + idx;
                    string nomeMalha = "Aquecida_" + nomeBase + sufixo;
                    string caminhoAsset = pastaDestino + "/" + nomeMalha + ".asset";

                    var copia = new Mesh { name = nomeMalha };
                    copia.indexFormat = verts.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                    copia.vertices = verts;
                    if (temNorms) copia.normals = norms;
                    if (temUvs) copia.uv = uvs;
                    if (temTangs) copia.tangents = tangs;
                    copia.colors = coresNovas;
                    copia.subMeshCount = subMeshCount;
                    for (int s = 0; s < subMeshCount; s++)
                        copia.SetTriangles(subTris[s], s);
                    copia.RecalculateBounds();

                    Mesh assetSalvo = SalvarMalhaAssetMultiSubmesh(caminhoAsset, copia);
                    caminhosGerados.Add(caminhoAsset);

                    mf.sharedMesh = assetSalvo;
                    if (PrefabUtility.IsPartOfPrefabInstance(mf))
                        PrefabUtility.RecordPrefabInstancePropertyModifications(mf);

                    malhasModificadas++;
                }

                RemoverAssetsAntigos(pastaDestino, caminhosGerados);
            }
            finally
            {
                RestaurarLeituraFbx(fbxParaRestaurar);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} AquecerVizinhos({raizIlha.name}): {fontes.Count} fonte(s) ativa(s) -> {malhasModificadas} malha(s) aquecida(s).");
        }

        // ==================== Construção dos Prefabs ====================

        private static GameObject CriarPrefabChamaTocha(Material matChama, Material matFaisca, Mesh malhaHalo, Material matHalo)
        {
            var raiz = new GameObject("ChamaTocha");
            try
            {
                AnexarGrupoChamaCompleta(raiz.transform, matChama, matFaisca, malhaHalo, matHalo,
                    tamanhoHalo: 1.65f, offsetHalo: new Vector3(0f, 0.08f, 0.02f), naMao: false, out _, out _);

                LimparFlagsStatic(raiz);
                return SalvarPrefab(raiz, CaminhoPrefabChamaTocha);
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static GameObject CriarPrefabChamaPequena(Material matChama, Mesh malhaHalo, Material matHalo)
        {
            var raiz = new GameObject("ChamaPequena");
            try
            {
                var objChama = new GameObject("ChamaParticulas");
                objChama.transform.SetParent(raiz.transform, false);
                MontarEfeitos.ConfigurarSistemaChamaTocha(objChama, matChama, pequena: true, naMao: false);

                CriarObjetoHalo(raiz.transform, "HaloVela", new Vector3(0f, 0.05f, 0f),
                    tamanho: 0.48f, malhaHalo, matHalo, amplitude: 0.055f, velocidade: 3.8f, fase: 0f);

                LimparFlagsStatic(raiz);
                return SalvarPrefab(raiz, CaminhoPrefabChamaPequena);
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static GameObject CriarPrefabTochaParede(Material matItens, Material matChama, Material matFaisca,
            Mesh malhaHalo, Material matHalo)
        {
            GameObject fbx = ImportarPacotesKayKit.CarregarFbx(PacoteKayKit.Dungeon, "torch_mounted");

            var raiz = new GameObject("TochaParede");
            try
            {
                GameObject corpo = Object.Instantiate(fbx, raiz.transform, false);
                corpo.name = "Malha_KayKit";
                corpo.transform.localPosition = Vector3.zero;
                corpo.transform.localRotation = Quaternion.identity;
                corpo.transform.localScale = Vector3.one;
                AplicarMaterialMalha(corpo, matItens, sombra: false);

                var chama = new GameObject("ChamaTocha");
                chama.transform.SetParent(raiz.transform, false);
                chama.transform.localPosition = OffsetChamaTorchMounted;
                AnexarGrupoChamaCompleta(chama.transform, matChama, matFaisca, malhaHalo, matHalo,
                    tamanhoHalo: 1.65f, offsetHalo: new Vector3(0f, 0.08f, 0.02f), naMao: false, out _, out _);

                LimparFlagsStatic(raiz);
                return SalvarPrefab(raiz, CaminhoPrefabTochaParede);
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static GameObject CriarPrefabTochaParedeApagada(Material matItens, Material matChama, Material matFaisca,
            Mesh malhaHalo, Material matHalo)
        {
            GameObject fbx = ImportarPacotesKayKit.CarregarFbx(PacoteKayKit.RPGTools, "torch_burnt");

            var raiz = new GameObject("TochaParedeApagada");
            try
            {
                // Inclina torch_burnt para fora da parede (+Z), base ancorada em (0, 0, 0).
                var suporte = new GameObject("Malha_KayKit");
                suporte.transform.SetParent(raiz.transform, false);
                suporte.transform.localPosition = Vector3.zero;
                suporte.transform.localRotation = Quaternion.Euler(InclinacaoParedeApagadaGraus, 0f, 0f);
                suporte.transform.localScale = Vector3.one;

                float alturaFinal = InstanciarNormalizadoUniforme(fbx, suporte.transform, "Corpo", matItens,
                    AlturaTochaParedeApagada, sombra: false);

                // Calcula o ponto exato da ponta da tocha inclinada no espaço local da raiz.
                Vector3 posPonta = suporte.transform.localRotation * new Vector3(0f, alturaFinal * 0.90f, 0f);

                // Filho visual ligado pelo GatilhoBraseiro quando o jogador acende com a tocha da mão.
                var chamaAtivavel = new GameObject("ChamaAtivavel");
                chamaAtivavel.transform.SetParent(raiz.transform, false);
                chamaAtivavel.transform.localPosition = posPonta;
                AnexarGrupoChamaCompleta(chamaAtivavel.transform, matChama, matFaisca, malhaHalo, matHalo,
                    tamanhoHalo: 1.55f, offsetHalo: new Vector3(0f, 0.08f, 0.02f), naMao: false, out _, out _);
                chamaAtivavel.SetActive(false);

                var gatilho = raiz.AddComponent<GatilhoBraseiro>();
                var so = new SerializedObject(gatilho);
                so.FindProperty("id").stringValue = "tocha_parede_apagada";
                so.FindProperty("valorInicial").intValue = 0;
                so.FindProperty("itemExigido").stringValue = "tocha";
                so.FindProperty("permiteApagar").boolValue = false;
                so.FindProperty("visualChama").objectReferenceValue = chamaAtivavel;
                so.FindProperty("chaveRotuloApagado").stringValue = "puzzle.acender_tocha";
                so.FindProperty("chaveRotuloAceso").stringValue = "puzzle.tocha_acesa";
                so.ApplyModifiedPropertiesWithoutUndo();

                LimparFlagsStatic(raiz);
                return SalvarPrefab(raiz, CaminhoPrefabTochaParedeApagada);
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static GameObject CriarPrefabTochaApagadaChao(Material matItens)
        {
            GameObject fbx = ImportarPacotesKayKit.CarregarFbx(PacoteKayKit.RPGTools, "torch_burnt");

            var raiz = new GameObject("TochaApagadaChao");
            try
            {
                var deitada = new GameObject("Malha_KayKit");
                deitada.transform.SetParent(raiz.transform, false);
                deitada.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                InstanciarNormalizadoUniforme(fbx, deitada.transform, "Corpo", matItens,
                    AlturaTochaChao, sombra: false);

                // Assenta a tocha deitada exatamente sobre y = 0 sem flutuar.
                Bounds b = LimitesLocais(raiz);
                deitada.transform.localPosition = new Vector3(-b.center.x, -b.min.y - 0.008f, -b.center.z);

                DefinirCamadaRecursiva(raiz, RaizIlha.CamadaDetalhe);
                LimparFlagsStatic(raiz);
                return SalvarPrefab(raiz, CaminhoPrefabTochaApagadaChao);
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static GameObject CriarPrefabTochaEquipada(Material matItens, Material matChama, Material matFaisca,
            Mesh malhaHalo, Material matHaloMao)
        {
            GameObject fbx = ImportarPacotesKayKit.CarregarFbx(PacoteKayKit.RPGTools, "torch");

            var raiz = new GameObject("TochaEquipada");
            try
            {
                var malhaPai = new GameObject("Malha");
                malhaPai.transform.SetParent(raiz.transform, false);
                float alturaFinal = InstanciarNormalizadoUniforme(fbx, malhaPai.transform, "Malha_KayKit", matItens,
                    AlturaTochaMao, sombra: false);

                float yPonta = Mathf.Max(0.42f, alturaFinal * 0.90f);

                // O mesmo contrato de encaixe dos demais itens. O A8 usava 65%; em 30/11/2026 o Arthur achou pequena
                // duas vezes e ela voltou a 100%. Quem protege os botões e a mira é o limite da tela (EncaixarNaMao).
                var pega = new GameObject(Jogo.Jogador.FerramentasJogador.NomePega).transform;
                pega.SetParent(raiz.transform, false);
                pega.localPosition = new Vector3(0f, alturaFinal * .23f, 0f);
                pega.localScale = Vector3.one;

                var chama = new GameObject("ChamaTocha");
                chama.transform.SetParent(raiz.transform, false);
                chama.transform.localPosition = new Vector3(0f, yPonta, 0f);
                AnexarGrupoChamaCompleta(chama.transform, matChama, matFaisca, malhaHalo, matHaloMao,
                    tamanhoHalo: 0.56f, offsetHalo: new Vector3(0f, 0.06f, 0f), naMao: true,
                    out ParticleSystem psChama, out ParticleSystem psFaiscas);

                var principalChama = psChama.main;
                principalChama.simulationSpace = ParticleSystemSimulationSpace.Local;
                principalChama.scalingMode = ParticleSystemScalingMode.Hierarchy;
                var principalFaisca = psFaiscas.main;
                principalFaisca.simulationSpace = ParticleSystemSimulationSpace.Local;
                principalFaisca.scalingMode = ParticleSystemScalingMode.Hierarchy;

                // Única luz de verdade da Caverna (global no Jogo/Toon, sem Point Light e sem sombra).
                var luz = chama.AddComponent<LuzTocha>();
                var soLuz = new SerializedObject(luz);
                soLuz.FindProperty("cor").colorValue = new Color(1.00f, 0.70f, 0.34f, 1f);
                // É a única luz de verdade da Caverna: continua em 2,0. Quem evita a pele estourada perto da
                // chama é o Jogo/Toon, que reduz a luz da tocha só a menos de ~0,9 m dela.
                soLuz.FindProperty("intensidade").floatValue = 2.0f;
                soLuz.FindProperty("raio").floatValue = 16f;
                soLuz.FindProperty("deslocamentoLocal").vector3Value = Vector3.zero;
                soLuz.FindProperty("amplitudeCintilacao").floatValue = 0.09f;
                soLuz.FindProperty("velocidadeCintilacao").floatValue = 7.5f;
                soLuz.ApplyModifiedPropertiesWithoutUndo();

                var ctrl = raiz.AddComponent<ControladorTochaMao>();
                var soCtrl = new SerializedObject(ctrl);
                soCtrl.FindProperty("luzTocha").objectReferenceValue = luz;
                soCtrl.FindProperty("visualChama").objectReferenceValue = chama;
                SerializedProperty propPs = soCtrl.FindProperty("particulasChama");
                propPs.arraySize = 2;
                propPs.GetArrayElementAtIndex(0).objectReferenceValue = psChama;
                propPs.GetArrayElementAtIndex(1).objectReferenceValue = psFaiscas;
                soCtrl.ApplyModifiedPropertiesWithoutUndo();

                LimparFlagsStatic(raiz);
                return SalvarPrefab(raiz, CaminhoPrefabTochaEquipada);
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static void AnexarGrupoChamaCompleta(Transform pai, Material matChama, Material matFaisca,
            Mesh malhaHalo, Material matHalo, float tamanhoHalo, Vector3 offsetHalo, bool naMao,
            out ParticleSystem psChama, out ParticleSystem psFaiscas)
        {
            var objChama = new GameObject("ChamaParticulas");
            objChama.transform.SetParent(pai, false);
            psChama = MontarEfeitos.ConfigurarSistemaChamaTocha(objChama, matChama, pequena: false, naMao: naMao);

            var objFaiscas = new GameObject("FaiscasParticulas");
            objFaiscas.transform.SetParent(pai, false);
            objFaiscas.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            psFaiscas = MontarEfeitos.ConfigurarSistemaFaiscasTocha(objFaiscas, matFaisca, naMao: naMao);

            CriarObjetoHalo(pai, naMao ? "HaloTochaMao" : "HaloTocha", offsetHalo,
                tamanho: tamanhoHalo, malhaHalo, matHalo,
                amplitude: naMao ? 0.06f : 0.085f, velocidade: 4.6f, fase: 0f);
        }

        private static GameObject CriarObjetoHalo(Transform pai, string nome, Vector3 posLocal,
            float tamanho, Mesh malhaHalo, Material matHalo, float amplitude, float velocidade, float fase)
        {
            var obj = new GameObject(nome);
            obj.transform.SetParent(pai, false);
            obj.transform.localPosition = posLocal;
            obj.transform.localRotation = Quaternion.identity;
            obj.transform.localScale = Vector3.one * tamanho;

            obj.AddComponent<MeshFilter>().sharedMesh = malhaHalo;
            var r = obj.AddComponent<MeshRenderer>();
            r.sharedMaterial = matHalo;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;

            var comp = obj.AddComponent<HaloTochaBillboard>();
            var so = new SerializedObject(comp);
            so.FindProperty("amplitudeEscala").floatValue = amplitude;
            so.FindProperty("velocidadePulso").floatValue = velocidade;
            so.FindProperty("fase").floatValue = fase;
            so.ApplyModifiedPropertiesWithoutUndo();
            return obj;
        }

        // ==================== Materiais e Malha do Halo ====================

        private static Material ObterMaterialHalo(string caminho, string nome, Color corBase, Color corNucleo,
            float intensidade, float queda, float pesoNucleo)
        {
            Shader shader = Shader.Find("Jogo/HaloAditivo")
                ?? AssetDatabase.LoadAssetAtPath<Shader>(CaminhoShaderHalo);
            if (shader == null)
                throw new InvalidOperationException($"{Marca} Shader 'Jogo/HaloAditivo' não encontrado em {CaminhoShaderHalo}.");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (mat == null)
            {
                mat = new Material(shader) { name = nome };
                AssetDatabase.CreateAsset(mat, caminho);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_CorBase", corBase);
            mat.SetColor("_CorNucleo", corNucleo);
            mat.SetFloat("_Intensidade", intensidade);
            mat.SetFloat("_Queda", queda);
            mat.SetFloat("_PesoNucleo", pesoNucleo);
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Mesh ObterMalhaHalo()
        {
            var malha = new Mesh { name = "MalhaHaloTocha" };
            malha.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
            };
            malha.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            malha.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            malha.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            malha.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            malha.RecalculateBounds();
            return SalvarMalhaAssetMultiSubmesh(CaminhoMalhaHalo, malha);
        }

        private static Material CarregarMaterialKayKitPadrao()
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesKayKit.CaminhoMatItens)
                ?? AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesCC0.CaminhoMatKayKitCaverna);
            if (mat == null)
                throw new InvalidOperationException($"{Marca} Material KayKit não encontrado ({ImportarPacotesKayKit.CaminhoMatItens}).");
            return mat;
        }

        private static void VincularItemTocha(GameObject prefabTochaEquipada)
        {
            if (prefabTochaEquipada == null) return;
            var itemTocha = AssetDatabase.LoadAssetAtPath<ItemDefinicao>(CaminhoItemTocha);
            if (itemTocha == null) return;
            if (itemTocha.prefabVisual != prefabTochaEquipada)
            {
                itemTocha.prefabVisual = prefabTochaEquipada;
                EditorUtility.SetDirty(itemTocha);
            }
        }

        // ==================== Auxiliares de Instanciação e Contexto ====================

        private static void AplicarMaterialDoContexto(GameObject instancia, Transform pai)
        {
            Material matBioma = ResolverMaterialBioma(pai);
            if (matBioma == null) return;

            foreach (MeshRenderer r in instancia.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponent<HaloTochaBillboard>() != null) continue;
                var filtro = r.GetComponent<MeshFilter>();
                int slots = filtro != null && filtro.sharedMesh != null && filtro.sharedMesh.subMeshCount > 0
                    ? filtro.sharedMesh.subMeshCount
                    : Math.Max(1, r.sharedMaterials.Length);
                var mats = new Material[slots];
                for (int m = 0; m < slots; m++) mats[m] = matBioma;
                r.sharedMaterials = mats;
                if (PrefabUtility.IsPartOfPrefabInstance(r))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
        }

        private static Material ResolverMaterialBioma(Transform pai)
        {
            if (pai == null) return null;

            RaizIlha raizIlha = pai.GetComponentInParent<RaizIlha>(true);
            if (raizIlha != null && !string.IsNullOrEmpty(raizIlha.idBioma))
            {
                string caminho = raizIlha.idBioma.ToLowerInvariant() switch
                {
                    "caverna" => ImportarPacotesCC0.CaminhoMatKayKitCaverna,
                    "savana" => ImportarPacotesCC0.CaminhoMatKayKitSavana,
                    "pirata" => ImportarPacotesCC0.CaminhoMatKayKitPirata,
                    "vulcao" => ImportarPacotesCC0.CaminhoMatKayKitVulcao,
                    _ => null,
                };
                if (!string.IsNullOrEmpty(caminho))
                    return AssetDatabase.LoadAssetAtPath<Material>(caminho);
            }

            // Navios piratas usam KayKit_Pirata.mat (contrato, seção 1).
            Transform t = pai;
            while (t != null)
            {
                if (t.GetComponent("NavioPirata") != null || t.GetComponent("PlataformaNavio") != null)
                    return AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesCC0.CaminhoMatKayKitPirata);
                t = t.parent;
            }

            return null;
        }

        private static string ObterIdBiomaContexto(Transform contexto)
        {
            if (contexto != null)
            {
                RaizIlha raizIlha = contexto.GetComponentInParent<RaizIlha>(true);
                if (raizIlha != null && !string.IsNullOrEmpty(raizIlha.idBioma))
                    return raizIlha.idBioma;
                return contexto.root != null ? contexto.root.name : contexto.name;
            }
            return "ilha";
        }

        private static void AjustarFaseHalo(GameObject obj, Vector3 referencia)
        {
            float fase = referencia.x * 1.37f + referencia.y * 0.71f + referencia.z * 1.13f;
            if (Mathf.Abs(fase) < 0.01f) fase = 0.73f;

            foreach (HaloTochaBillboard halo in obj.GetComponentsInChildren<HaloTochaBillboard>(true))
            {
                var so = new SerializedObject(halo);
                so.FindProperty("fase").floatValue = fase;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // ==================== Auxiliares do AquecerVizinhos ====================

        private static List<FonteCalor> ColetarFontesCalorAtivas(Transform raizIlha)
        {
            var fontes = new List<FonteCalor>(16);
            HaloTochaBillboard[] halos = raizIlha.GetComponentsInChildren<HaloTochaBillboard>(includeInactive: false);

            for (int i = 0; i < halos.Length; i++)
            {
                HaloTochaBillboard halo = halos[i];
                if (halo == null || !halo.gameObject.activeInHierarchy) continue;

                // Garante que tochas/braseiros apagados não aqueçam as pedras antes de acender.
                GatilhoBraseiro braseiro = halo.GetComponentInParent<GatilhoBraseiro>();
                if (braseiro != null)
                {
                    var so = new SerializedObject(braseiro);
                    SerializedProperty propInit = so.FindProperty("valorInicial");
                    if (propInit != null && propInit.intValue == 0) continue;
                }

                bool ehPequena = halo.name.IndexOf("Vela", StringComparison.OrdinalIgnoreCase) >= 0
                    || (halo.transform.parent != null
                        && halo.transform.parent.name.IndexOf("ChamaPequena", StringComparison.OrdinalIgnoreCase) >= 0);

                float raio = ehPequena ? RaioAquecimentoVela : RaioAquecimentoTocha;
                float peso = ehPequena ? 0.40f : 1.00f;
                fontes.Add(new FonteCalor(halo.transform.position, raio, peso));
            }

            return fontes;
        }

        private static bool EhMalhaElegivelParaAquecer(MeshFilter mf, Transform raizIlha)
        {
            if (mf == null || mf.sharedMesh == null) return false;
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || !mr.enabled || !mr.gameObject.activeInHierarchy) return false;

            Material[] mats = mr.sharedMaterials;
            if (mats == null || mats.Length == 0) return false;
            for (int m = 0; m < mats.Length; m++)
            {
                Material mat = mats[m];
                if (mat == null || mat.shader == null || mat.shader.name != "Jogo/Toon") return false;
                if (mat.IsKeywordEnabled("_ONDULAR")) return false;
                if (mat.HasProperty("_UsarOndulacao") && mat.GetFloat("_UsarOndulacao") > 0.5f) return false;
            }

            Transform t = mf.transform;
            while (t != null && t != raizIlha)
            {
                GameObject go = t.gameObject;
                string n = go.name;

                if (n.IndexOf("Tocha", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                if (n.IndexOf("Chama", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                if (n.IndexOf("Halo", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                if (n.StartsWith("Agua", StringComparison.OrdinalIgnoreCase)) return false;
                if (n.StartsWith("RioLava", StringComparison.OrdinalIgnoreCase)) return false;
                if (n == "LavaCratera") return false;

                if (go.GetComponent<HaloTochaBillboard>() != null) return false;
                if (go.GetComponent<ParticleSystem>() != null) return false;
                if (go.GetComponent<IInteragivel>() != null) return false;
                if (go.GetComponent<Gatilho>() != null) return false;
                if (go.GetComponent<ControladorPuzzle>() != null) return false;
                if (go.GetComponent<Colecionavel>() != null) return false;
                if (go.GetComponent<RecompensaPuzzle>() != null) return false;
                if (go.GetComponent<ColetavelIlha>() != null) return false;
                if (go.GetComponent<ColetavelNucleoFarol>() != null) return false;
                if (go.GetComponent<BauSubmersoInteragivel>() != null) return false;
                if (go.GetComponent<ZonaCalor>() != null) return false;

                t = t.parent;
            }

            return true;
        }

        private static bool EstaNoRaioDeAlgumaFonte(Bounds boundsMundo, List<FonteCalor> fontes)
        {
            for (int i = 0; i < fontes.Count; i++)
            {
                float r = fontes[i].Raio + 0.5f;
                if (boundsMundo.SqrDistance(fontes[i].PosicaoMundo) <= r * r)
                    return true;
            }
            return false;
        }

        private static List<string> LiberarLeituraFbx(List<MeshFilter> candidatos)
        {
            var restaurar = new List<string>();
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < candidatos.Count; i++)
            {
                Mesh m = candidatos[i].sharedMesh;
                if (m == null || m.isReadable) continue;

                string caminho = AssetDatabase.GetAssetPath(m);
                if (string.IsNullOrEmpty(caminho) || !vistos.Add(caminho)) continue;

                var imp = AssetImporter.GetAtPath(caminho) as ModelImporter;
                if (imp != null && !imp.isReadable)
                {
                    imp.isReadable = true;
                    imp.SaveAndReimport();
                    restaurar.Add(caminho);
                }
            }

            return restaurar;
        }

        private static void RestaurarLeituraFbx(List<string> caminhos)
        {
            if (caminhos == null || caminhos.Count == 0) return;
            for (int i = 0; i < caminhos.Count; i++)
            {
                var imp = AssetImporter.GetAtPath(caminhos[i]) as ModelImporter;
                if (imp == null || !imp.isReadable) continue;
                imp.isReadable = false;
                imp.SaveAndReimport();
            }
        }

        private static string ObterNomeDescritivo(Transform alvo, Transform raizIlha)
        {
            // Usa o nome do objeto logo abaixo do Lote (ou do próprio objeto) para nomes legíveis.
            Transform atual = alvo;
            while (atual != null && atual.parent != null && atual.parent != raizIlha)
            {
                if (atual.parent.parent == raizIlha)
                    return atual.name;
                atual = atual.parent;
            }
            return alvo.name;
        }

        private static void RemoverAssetsAntigos(string pastaAssets, HashSet<string> manter)
        {
            string pastaAbsoluta = Path.GetFullPath(Path.Combine(Application.dataPath, "..", pastaAssets));
            if (!Directory.Exists(pastaAbsoluta)) return;

            string[] arquivos = Directory.GetFiles(pastaAbsoluta, "Aquecida_*.asset", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < arquivos.Length; i++)
            {
                string caminhoAsset = pastaAssets + "/" + Path.GetFileName(arquivos[i]);
                if (!manter.Contains(caminhoAsset))
                    AssetDatabase.DeleteAsset(caminhoAsset);
            }
        }

        // ==================== Utilitários de Malha, Prefab e Pasta ====================

        private static float InstanciarNormalizadoUniforme(GameObject fbx, Transform pai, string nome,
            Material mat, float alturaAlvo, bool sombra)
        {
            GameObject corpo = Object.Instantiate(fbx, pai, false);
            corpo.name = nome;
            corpo.transform.localPosition = Vector3.zero;
            corpo.transform.localRotation = Quaternion.identity;
            corpo.transform.localScale = Vector3.one;
            AplicarMaterialMalha(corpo, mat, sombra);

            Bounds b = LimitesLocais(pai.gameObject);
            float dimRef = b.size.y > 1e-4f ? b.size.y : Mathf.Max(b.size.x, b.size.z);
            float escala = dimRef > 1e-4f ? alturaAlvo / dimRef : 1f;
            corpo.transform.localScale = Vector3.one * escala;

            Bounds b2 = LimitesLocais(pai.gameObject);
            corpo.transform.localPosition = new Vector3(-b2.center.x, -b2.min.y, -b2.center.z);
            return b2.size.y > 1e-4f ? b2.size.y : alturaAlvo;
        }

        private static void AplicarMaterialMalha(GameObject corpo, Material mat, bool sombra)
        {
            foreach (Collider c in corpo.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            foreach (MeshRenderer desenho in corpo.GetComponentsInChildren<MeshRenderer>(true))
            {
                var filtro = desenho.GetComponent<MeshFilter>();
                int slots = filtro != null && filtro.sharedMesh != null && filtro.sharedMesh.subMeshCount > 0
                    ? filtro.sharedMesh.subMeshCount
                    : Math.Max(1, desenho.sharedMaterials.Length);
                var mats = new Material[slots];
                for (int m = 0; m < slots; m++) mats[m] = mat;
                desenho.sharedMaterials = mats;
                desenho.shadowCastingMode = sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                desenho.receiveShadows = true;
            }
        }

        private static GameObject SalvarPrefab(GameObject raiz, string caminho)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(raiz, caminho, out bool ok);
            if (!ok || prefab == null)
                throw new InvalidOperationException($"{Marca} Falha ao salvar prefab: {caminho}");
            return prefab;
        }

        private static Mesh SalvarMalhaAssetMultiSubmesh(string caminho, Mesh origem)
        {
            Mesh malha = AssetDatabase.LoadAssetAtPath<Mesh>(caminho);
            bool existe = malha != null;
            if (existe) malha.Clear(false);
            else malha = new Mesh();

            malha.name = origem.name;
            malha.indexFormat = origem.vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            malha.vertices = origem.vertices;
            if (origem.normals != null && origem.normals.Length == origem.vertexCount) malha.normals = origem.normals;
            if (origem.uv != null && origem.uv.Length == origem.vertexCount) malha.uv = origem.uv;
            if (origem.tangents != null && origem.tangents.Length == origem.vertexCount) malha.tangents = origem.tangents;
            if (origem.colors != null && origem.colors.Length == origem.vertexCount) malha.colors = origem.colors;
            malha.subMeshCount = origem.subMeshCount;
            for (int s = 0; s < origem.subMeshCount; s++)
                malha.SetTriangles(origem.GetTriangles(s), s);
            malha.RecalculateBounds();
            malha.Optimize();
            Object.DestroyImmediate(origem);

            if (existe) EditorUtility.SetDirty(malha);
            else AssetDatabase.CreateAsset(malha, caminho);
            return malha;
        }

        private static Bounds LimitesLocais(GameObject objeto)
        {
            var limites = new Bounds(Vector3.zero, Vector3.zero);
            bool primeiro = true;
            foreach (MeshFilter filtro in objeto.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filtro.sharedMesh == null) continue;
                Bounds b = filtro.sharedMesh.bounds;
                Matrix4x4 m = objeto.transform.worldToLocalMatrix * filtro.transform.localToWorldMatrix;
                Bounds local = TransformarLimites(b, m);
                if (primeiro) { limites = local; primeiro = false; }
                else limites.Encapsulate(local);
            }
            return limites;
        }

        private static Bounds TransformarLimites(Bounds b, Matrix4x4 m)
        {
            Vector3 centro = m.MultiplyPoint3x4(b.center);
            Vector3 e = new Vector3(
                Mathf.Abs(m.m00) * b.extents.x + Mathf.Abs(m.m01) * b.extents.y + Mathf.Abs(m.m02) * b.extents.z,
                Mathf.Abs(m.m10) * b.extents.x + Mathf.Abs(m.m11) * b.extents.y + Mathf.Abs(m.m12) * b.extents.z,
                Mathf.Abs(m.m20) * b.extents.x + Mathf.Abs(m.m21) * b.extents.y + Mathf.Abs(m.m22) * b.extents.z);
            return new Bounds(centro, e * 2f);
        }

        private static Color CorLinear(byte r, byte g, byte b)
        {
            var c = new Color(r / 255f, g / 255f, b / 255f, 1f);
            return PlayerSettings.colorSpace == ColorSpace.Linear ? c.linear : c;
        }

        private static void DefinirCamadaRecursiva(GameObject raiz, int camada)
        {
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = camada;
        }

        private static void LimparFlagsStatic(GameObject raiz)
        {
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.isStatic = false;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            }
        }

        private static string SanitizarId(string nome)
        {
            if (string.IsNullOrEmpty(nome)) return "item";
            char[] chars = nome.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-';
                if (!ok) chars[i] = '_';
            }
            return new string(chars);
        }

        private static void GarantirPasta(string caminho)
        {
            if (string.IsNullOrEmpty(caminho) || AssetDatabase.IsValidFolder(caminho)) return;
            int barra = caminho.LastIndexOf('/');
            if (barra <= 0) return;
            GarantirPasta(caminho.Substring(0, barra));
            AssetDatabase.CreateFolder(caminho.Substring(0, barra), caminho.Substring(barra + 1));
        }
    }
}
