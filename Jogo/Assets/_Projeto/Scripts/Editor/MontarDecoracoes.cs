using System;
using System.Collections.Generic;
using System.Globalization;
using Jogo.Construcao;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Monta os prefabs das decorações livres da jangada (V1-02) em
    /// <c>Resources/Modelos/Decoracoes/&lt;id&gt;.prefab</c> a partir dos pacotes KayKit já importados
    /// (Dungeon e HalloweenBits). Cada prefab nasce apoiado em y = 0, centrado em x e z, com o material
    /// Jogo/Toon do pacote (com _BaseMap e GPU Instancing), sem colisores, luzes, scripts ou flags Static,
    /// e com sombras ligadas apenas quando a altura passa de 0,4 m.
    /// </summary>
    public static class MontarDecoracoes
    {
        private const string Marca = "[MontarDecoracoes]";
        private const string PastaSaida = "Assets/_Projeto/Resources/Modelos/Decoracoes";
        private const float AlturaMinimaSombra = 0.4f;
        private const float ToleranciaBase = 0.01f;

        private readonly struct SpecDecoracao
        {
            public readonly string Id;
            public readonly PacoteKayKit Pacote;
            public readonly string Modelo;
            public readonly float TamanhoBase;

            public SpecDecoracao(string id, PacoteKayKit pacote, string modelo, float tamanhoBase)
            {
                Id = id;
                Pacote = pacote;
                Modelo = modelo;
                TamanhoBase = tamanhoBase;
            }
        }

        private static readonly SpecDecoracao[] Especificacoes =
        {
            new SpecDecoracao("deco_barril", PacoteKayKit.Dungeon, "barrel_small", 0.55f),
            new SpecDecoracao("deco_caixote", PacoteKayKit.Dungeon, "box_small", 0.50f),
            new SpecDecoracao("deco_caixotes", PacoteKayKit.Dungeon, "crates_stacked", 0.95f),
            new SpecDecoracao("deco_mesa", PacoteKayKit.Dungeon, "table_small", 0.70f),
            new SpecDecoracao("deco_mesa_grande", PacoteKayKit.Dungeon, "table_medium", 1.30f),
            new SpecDecoracao("deco_cadeira", PacoteKayKit.Dungeon, "chair", 0.50f),
            new SpecDecoracao("deco_banco", PacoteKayKit.Dungeon, "stool", 0.48f),
            new SpecDecoracao("deco_estante", PacoteKayKit.Dungeon, "shelves", 1.00f),
            new SpecDecoracao("deco_velas", PacoteKayKit.Dungeon, "candle_triple", 0.22f),
            new SpecDecoracao("deco_garrafas", PacoteKayKit.Dungeon, "bottle_B_green", 0.14f),
            new SpecDecoracao("deco_lanterna", PacoteKayKit.HalloweenBits, "lantern_standing", 0.28f),
            new SpecDecoracao("deco_banco_longo", PacoteKayKit.HalloweenBits, "bench", 1.20f),
        };

        [MenuItem("Jogo/Montar decorações", priority = 48)]
        public static void Montar()
        {
            ImportarPacotesKayKit.GarantirImportados();
            MontarEstacoes.GarantirPasta(PastaSaida);

            Material materialPadrao = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesKayKit.CaminhoMatItens);
            if (materialPadrao == null)
                throw new InvalidOperationException($"{Marca} Material KayKit ausente: {ImportarPacotesKayKit.CaminhoMatItens}.");

            var montados = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < Especificacoes.Length; i++)
            {
                SpecDecoracao spec = Especificacoes[i];
                if (BancoDecoracoes.De(spec.Id) == null)
                    throw new InvalidOperationException($"{Marca} Id ausente em BancoDecoracoes: {spec.Id}");

                MontarUm(spec, materialPadrao);
                montados.Add(spec.Id);
            }

            IReadOnlyList<DecoracaoDefinicao> catalogo = BancoDecoracoes.Todas;
            for (int i = 0; i < catalogo.Count; i++)
            {
                if (!montados.Contains(catalogo[i].id))
                    throw new InvalidOperationException($"{Marca} Decoração do catálogo sem especificação no montador: {catalogo[i].id}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            FabricaDecoracao.LimparCache();
            Debug.Log($"{Marca} {Especificacoes.Length} decorações montadas e conferidas em {PastaSaida}");
        }

        private static void MontarUm(SpecDecoracao spec, Material materialPadrao)
        {
            GameObject fbx = ImportarPacotesKayKit.CarregarFbx(spec.Pacote, spec.Modelo);
            string caminhoPrefab = PastaSaida + "/" + spec.Id + ".prefab";

            var raiz = new GameObject("Decoracao " + spec.Id);
            GameObject prefabSalvo;
            try
            {
                GameObject objeto = Object.Instantiate(fbx, raiz.transform, false);
                objeto.name = spec.Modelo;

                LimparHierarquia(raiz);
                ImportarPacotesKayKit.AplicarMaterial(objeto, materialPadrao);

                Bounds limites = LimitesLocais(raiz);
                float maiorBase = Mathf.Max(limites.size.x, limites.size.z);
                if (maiorBase < 0.0001f)
                    throw new InvalidOperationException($"{Marca} Modelo sem volume horizontal: {spec.Pacote}/{spec.Modelo}");

                objeto.transform.localScale *= spec.TamanhoBase / maiorBase;
                limites = LimitesLocais(raiz);
                objeto.transform.localPosition -= new Vector3(limites.center.x, limites.min.y, limites.center.z);
                limites = LimitesLocais(raiz);

                ShadowCastingMode modoSombra = limites.size.y > AlturaMinimaSombra
                    ? ShadowCastingMode.On
                    : ShadowCastingMode.Off;
                foreach (Renderer renderer in raiz.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.shadowCastingMode = modoSombra;
                    renderer.receiveShadows = true;
                }

                prefabSalvo = PrefabUtility.SaveAsPrefabAsset(raiz, caminhoPrefab);
                if (prefabSalvo == null)
                    throw new InvalidOperationException($"{Marca} Não foi possível gravar o prefab: {caminhoPrefab}");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }

            ConferirERegistrar(spec, prefabSalvo);
        }

        private static void LimparHierarquia(GameObject raiz)
        {
            foreach (Collider colisor in raiz.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(colisor);
            foreach (Light luz in raiz.GetComponentsInChildren<Light>(true))
                Object.DestroyImmediate(luz);
            foreach (MonoBehaviour script in raiz.GetComponentsInChildren<MonoBehaviour>(true))
                Object.DestroyImmediate(script);
            foreach (Animator animador in raiz.GetComponentsInChildren<Animator>(true))
                Object.DestroyImmediate(animador);
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.isStatic = false;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            }
        }

        private static void ConferirERegistrar(SpecDecoracao spec, GameObject prefab)
        {
            if (prefab.GetComponentsInChildren<Collider>(true).Length > 0)
                throw new InvalidOperationException($"{Marca} Sobrou colisor em {spec.Id}");
            if (prefab.GetComponentsInChildren<Light>(true).Length > 0)
                throw new InvalidOperationException($"{Marca} Sobrou luz em {spec.Id}");
            if (prefab.GetComponentsInChildren<MonoBehaviour>(true).Length > 0)
                throw new InvalidOperationException($"{Marca} Sobrou script em {spec.Id}");

            foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
            {
                if (t.gameObject.isStatic || GameObjectUtility.GetStaticEditorFlags(t.gameObject) != 0)
                    throw new InvalidOperationException($"{Marca} Objeto marcado como Static em {spec.Id}: {t.name}");
            }

            Renderer[] renderers = prefab.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                throw new InvalidOperationException($"{Marca} Prefab sem Renderer em {spec.Id}");

            var nomesMateriais = new List<string>();
            for (int i = 0; i < renderers.Length; i++)
            {
                Material[] mats = renderers[i].sharedMaterials;
                if (mats == null || mats.Length == 0)
                    throw new InvalidOperationException($"{Marca} Renderer sem material em {spec.Id}: {renderers[i].name}");

                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null)
                        throw new InvalidOperationException($"{Marca} Material nulo em {spec.Id}: {renderers[i].name}");
                    if (mat.shader == null || mat.shader.name != "Jogo/Toon")
                        throw new InvalidOperationException($"{Marca} Material fora de Jogo/Toon em {spec.Id}: {mat.name} ({mat.shader?.name})");
                    if (!mat.HasProperty("_BaseMap") || mat.GetTexture("_BaseMap") == null)
                        throw new InvalidOperationException($"{Marca} Material sem _BaseMap em {spec.Id}: {mat.name}");
                    if (!mat.enableInstancing)
                        throw new InvalidOperationException($"{Marca} Material sem GPU Instancing em {spec.Id}: {mat.name}");
                    if (!nomesMateriais.Contains(mat.name))
                        nomesMateriais.Add(mat.name);
                }
            }

            int triangulos = ContarTriangulos(prefab);
            if (triangulos <= 0)
                throw new InvalidOperationException($"{Marca} Prefab sem triângulos em {spec.Id}");

            // Instancia na origem para medir o Renderer.bounds real do prefab salvo.
            Bounds limites;
            GameObject prova = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                limites = LimitesRenderers(prova);
            }
            finally
            {
                Object.DestroyImmediate(prova);
            }

            if (Mathf.Abs(limites.min.y) > ToleranciaBase)
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                    "{0} Base fora de y = 0 em {1}: min.y = {2:0.000}", Marca, spec.Id, limites.min.y));

            float largura = limites.size.x;
            float altura = limites.size.y;
            float profundidade = limites.size.z;
            float raio = 0.5f * Mathf.Sqrt(largura * largura + profundidade * profundidade);
            ShadowCastingMode sombraEsperada = altura > AlturaMinimaSombra ? ShadowCastingMode.On : ShadowCastingMode.Off;

            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "{0} {1} ({2}/{3}): {4:0.00} x {5:0.00} x {6:0.00} m | raio={7:0.00}f, altura={8:0.00}f | {9} tris | sombras={10} | mat={11}",
                Marca, spec.Id, spec.Pacote, spec.Modelo, largura, altura, profundidade, raio, altura,
                triangulos, sombraEsperada, string.Join(", ", nomesMateriais)));
        }

        private static Bounds LimitesLocais(GameObject raiz)
        {
            MeshFilter[] filtros = raiz.GetComponentsInChildren<MeshFilter>(true);
            bool iniciou = false;
            Bounds total = default;
            Matrix4x4 paraRaiz = raiz.transform.worldToLocalMatrix;

            for (int i = 0; i < filtros.Length; i++)
            {
                Mesh malha = filtros[i].sharedMesh;
                if (malha == null) continue;
                EncapsularCaixaTransformada(ref total, ref iniciou, malha.bounds,
                    paraRaiz * filtros[i].transform.localToWorldMatrix);
            }

            if (!iniciou)
            {
                SkinnedMeshRenderer[] peles = raiz.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < peles.Length; i++)
                {
                    if (peles[i].sharedMesh == null) continue;
                    EncapsularCaixaTransformada(ref total, ref iniciou, peles[i].localBounds,
                        paraRaiz * peles[i].transform.localToWorldMatrix);
                }
            }

            if (!iniciou)
                throw new InvalidOperationException($"{Marca} Modelo sem malha: {raiz.name}");
            return total;
        }

        private static void EncapsularCaixaTransformada(ref Bounds total, ref bool iniciou, Bounds local, Matrix4x4 matriz)
        {
            Vector3 min = local.min;
            Vector3 max = local.max;
            for (int ix = 0; ix < 2; ix++)
            {
                float x = ix == 0 ? min.x : max.x;
                for (int iy = 0; iy < 2; iy++)
                {
                    float y = iy == 0 ? min.y : max.y;
                    for (int iz = 0; iz < 2; iz++)
                    {
                        float z = iz == 0 ? min.z : max.z;
                        Vector3 ponto = matriz.MultiplyPoint3x4(new Vector3(x, y, z));
                        if (!iniciou)
                        {
                            total = new Bounds(ponto, Vector3.zero);
                            iniciou = true;
                        }
                        else
                        {
                            total.Encapsulate(ponto);
                        }
                    }
                }
            }
        }

        private static Bounds LimitesRenderers(GameObject objeto)
        {
            Renderer[] desenhos = objeto.GetComponentsInChildren<Renderer>(true);
            Bounds total = desenhos[0].bounds;
            for (int i = 1; i < desenhos.Length; i++)
                total.Encapsulate(desenhos[i].bounds);
            return total;
        }

        private static int ContarTriangulos(GameObject objeto)
        {
            int total = 0;
            MeshFilter[] filtros = objeto.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filtros.Length; i++)
            {
                Mesh malha = filtros[i].sharedMesh;
                if (malha == null) continue;
                for (int sub = 0; sub < malha.subMeshCount; sub++)
                {
                    if (malha.GetTopology(sub) == MeshTopology.Triangles)
                        total += (int)(malha.GetIndexCount(sub) / 3);
                }
            }
            return total;
        }
    }
}
