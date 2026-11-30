using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// A8-03/A8-04: tinge arbustos, capim, árvores e árvores secas dos pacotes KayKit com as cores de cada ilha
    /// SEM criar material nem usar MaterialPropertyBlock. A malha é assada numa cópia: o UV0 vai para o pixel
    /// branco do atlas e a cor final mora na cor de vértice (base mais escura, topo mais claro). A cópia usa o
    /// mesmo <c>KayKit_&lt;Bioma&gt;.mat</c> dos outros objetos da ilha, então continua em até 4 materiais e o
    /// CombinadorIlha junta tudo no mesmo lote.
    /// </summary>
    public static class TingidorBioma
    {
        public enum Bioma { Savana, Caverna, Pirata, Vulcao }

        // Luminância linear média dos modelos originais (medida no Blender, por área, em 29/11/2026).
        private const float LuminanciaFolha = 0.235f;
        private const float LuminanciaMadeira = 0.14f;

        private static Texture2D atlas;
        private static DateTime atlasLidoEm;

        /// <summary>Coordenada do pixel branco na margem do atlas (o que mostra só a cor de vértice).</summary>
        public static Vector2 UvBranco
        {
            get
            {
                float b = (ImportarPacotesKayKit.TamanhoAtlas - 1.5f) / ImportarPacotesKayKit.TamanhoAtlas;
                return new Vector2(b, b);
            }
        }

        /// <summary>Cores-alvo (sRGB) da folhagem da ilha: base (perto do chão) e topo.</summary>
        public static void TonsFolhagem(Bioma bioma, out Color baseFolha, out Color topo)
        {
            switch (bioma)
            {
                case Bioma.Savana: // verde-oliva seco
                    baseFolha = new Color(0.30f, 0.31f, 0.16f); topo = new Color(0.56f, 0.55f, 0.30f); return;
                case Bioma.Pirata: // verde tropical fundo
                    baseFolha = new Color(0.09f, 0.27f, 0.17f); topo = new Color(0.22f, 0.50f, 0.29f); return;
                case Bioma.Caverna: // verde-musgo escuro
                    baseFolha = new Color(0.15f, 0.21f, 0.13f); topo = new Color(0.31f, 0.40f, 0.24f); return;
                default: // Vulcão: capim queimado
                    baseFolha = new Color(0.22f, 0.18f, 0.15f); topo = new Color(0.42f, 0.36f, 0.28f); return;
            }
        }

        /// <summary>Cores-alvo (sRGB) da madeira seca da ilha: desbotada (cinza-bege) na Savana, queimada no Vulcão.</summary>
        public static void TonsMadeiraSeca(Bioma bioma, out Color pe, out Color topo)
        {
            if (bioma == Bioma.Vulcao)
            {
                pe = new Color(0.20f, 0.17f, 0.16f); topo = new Color(0.36f, 0.31f, 0.28f);
                return;
            }
            pe = new Color(0.49f, 0.44f, 0.37f); topo = new Color(0.68f, 0.62f, 0.53f);
        }

        /// <summary>Verde dominante = folha. O resto (tronco, galho, flor) não é folha.</summary>
        public static bool EhFolha(Color original) => original.g > original.r * 1.08f && original.g > original.b * 1.08f;

        /// <summary>
        /// Cor final (linear) de um vértice de folhagem. <paramref name="altura01"/> = 0 no pé e 1 no topo.
        /// Mantém o claro-escuro que o modelo já tinha, mas no tom da ilha; o que não é folha fica como era.
        /// </summary>
        public static Color CorFolhagem(Color original, float altura01, Bioma bioma, float variacao)
        {
            if (!EhFolha(original)) return original.linear;
            TonsFolhagem(bioma, out Color baseFolha, out Color topo);
            return Aplicar(original, baseFolha, topo, altura01, LuminanciaFolha, variacao);
        }

        /// <summary>Cor final (linear) de um vértice de árvore seca, qualquer que seja a cor original.</summary>
        public static Color CorMadeiraSeca(Color original, float altura01, Bioma bioma, float variacao)
        {
            TonsMadeiraSeca(bioma, out Color pe, out Color topo);
            return Aplicar(original, pe, topo, altura01, LuminanciaMadeira, variacao);
        }

        private static Color Aplicar(Color original, Color pe, Color topo, float altura01, float luminanciaMedia, float variacao)
        {
            Color o = original.linear;
            float luminancia = 0.2126f * o.r + 0.7152f * o.g + 0.0722f * o.b;
            float relativa = Mathf.Clamp(luminancia / luminanciaMedia, 0.72f, 1.15f) * Mathf.Clamp(variacao, 0.85f, 1.15f);
            Color alvo = Color.Lerp(pe.linear, topo.linear, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(altura01)));
            return new Color(Mathf.Clamp01(alvo.r * relativa), Mathf.Clamp01(alvo.g * relativa), Mathf.Clamp01(alvo.b * relativa), 1f);
        }

        /// <summary>
        /// Assa uma cópia da malha com a folhagem no tom da ilha. A malha de entrada é a do FBX importado
        /// (UV já remapeado para o atlas). Reaproveita o asset em <paramref name="caminhoAsset"/> (mantém o GUID).
        /// </summary>
        public static Mesh AssarFolhagem(Mesh original, Bioma bioma, string caminhoAsset, int semente = 0)
            => Assar(original, caminhoAsset, semente, (cor, altura, variacao) => CorFolhagem(cor, altura, bioma, variacao));

        /// <summary>Como <see cref="AssarFolhagem"/>, mas pinta o modelo inteiro como madeira seca da ilha.</summary>
        public static Mesh AssarMadeiraSeca(Mesh original, Bioma bioma, string caminhoAsset, int semente = 0)
            => Assar(original, caminhoAsset, semente, (cor, altura, variacao) => CorMadeiraSeca(cor, altura, bioma, variacao));

        private static Mesh Assar(Mesh original, string caminhoAsset, int semente, Func<Color, float, float, Color> pintar)
        {
            if (original == null) throw new ArgumentNullException(nameof(original));
            if (string.IsNullOrEmpty(caminhoAsset) || !caminhoAsset.EndsWith(".asset", StringComparison.Ordinal))
                throw new ArgumentException("Informe um caminho .asset dentro de Assets/.", nameof(caminhoAsset));

            Texture2D paleta = CarregarAtlas();
            var vertices = new List<Vector3>();
            var normais = new List<Vector3>();
            var uvs = new List<Vector2>();
            var indices = new List<int>();
            Ler(original, vertices, normais, uvs, indices);

            Bounds limites = original.bounds;
            float pe = limites.min.y, altura = Mathf.Max(limites.size.y, 1e-4f);
            float variacao = 1f + (Mathf.Abs((semente * 73856093) % 1000) / 1000f - 0.5f) * 0.24f; // 0,88 a 1,12 por cópia
            bool linear = PlayerSettings.colorSpace == ColorSpace.Linear;
            var cores = new Color[vertices.Count];
            var uvBranco = new Vector2[vertices.Count];
            for (int i = 0; i < cores.Length; i++)
            {
                Color corOriginal = i < uvs.Count ? paleta.GetPixelBilinear(uvs[i].x, uvs[i].y) : Color.gray;
                Color final = pintar(corOriginal, (vertices[i].y - pe) / altura, variacao);
                cores[i] = linear ? final : final.gamma;
                cores[i].a = 1f;
                uvBranco[i] = UvBranco;
            }

            Mesh malha = AssetDatabase.LoadAssetAtPath<Mesh>(caminhoAsset);
            bool existente = malha != null;
            if (existente) malha.Clear(false);
            else malha = new Mesh();
            malha.name = Path.GetFileNameWithoutExtension(caminhoAsset);
            malha.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            malha.SetVertices(vertices);
            if (normais.Count == vertices.Count) malha.SetNormals(normais);
            malha.uv = uvBranco;
            malha.colors = cores;
            malha.SetTriangles(indices, 0);
            if (normais.Count != vertices.Count) malha.RecalculateNormals();
            malha.RecalculateBounds();

            if (existente) EditorUtility.SetDirty(malha);
            else
            {
                GarantirPasta(Path.GetDirectoryName(caminhoAsset).Replace('\\', '/'));
                AssetDatabase.CreateAsset(malha, caminhoAsset);
            }
            return malha;
        }

        /// <summary>Lê a malha mesmo sem Read/Write ligado (só no editor), juntando as submalhas numa lista de índices.</summary>
        private static void Ler(Mesh malha, List<Vector3> vertices, List<Vector3> normais, List<Vector2> uvs, List<int> indices)
        {
            using (Mesh.MeshDataArray dados = MeshUtility.AcquireReadOnlyMeshData(malha))
            {
                Mesh.MeshData d = dados[0];
                using (var v = new NativeArray<Vector3>(d.vertexCount, Allocator.Temp))
                {
                    d.GetVertices(v);
                    foreach (Vector3 p in v) vertices.Add(p);
                }
                if (d.HasVertexAttribute(VertexAttribute.Normal))
                    using (var n = new NativeArray<Vector3>(d.vertexCount, Allocator.Temp))
                    {
                        d.GetNormals(n);
                        foreach (Vector3 p in n) normais.Add(p);
                    }
                if (d.HasVertexAttribute(VertexAttribute.TexCoord0))
                    using (var u = new NativeArray<Vector2>(d.vertexCount, Allocator.Temp))
                    {
                        d.GetUVs(0, u);
                        foreach (Vector2 p in u) uvs.Add(p);
                    }
                for (int sub = 0; sub < d.subMeshCount; sub++)
                {
                    SubMeshDescriptor descricao = d.GetSubMesh(sub);
                    if (descricao.topology != MeshTopology.Triangles) continue;
                    using (var t = new NativeArray<int>(descricao.indexCount, Allocator.Temp))
                    {
                        d.GetIndices(t, sub); // já soma o baseVertex
                        foreach (int indice in t) indices.Add(indice);
                    }
                }
            }
        }

        private static Texture2D CarregarAtlas()
        {
            string absoluto = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ImportarPacotesKayKit.CaminhoAtlas));
            if (!File.Exists(absoluto))
                throw new FileNotFoundException("Atlas KayKit ausente: rode ImportarPacotesKayKit.GarantirImportados.", absoluto);
            DateTime modificado = File.GetLastWriteTimeUtc(absoluto);
            if (atlas != null && modificado == atlasLidoEm) return atlas;
            if (atlas != null) UnityEngine.Object.DestroyImmediate(atlas);
            atlas = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            if (!atlas.LoadImage(File.ReadAllBytes(absoluto))) throw new IOException("Atlas KayKit inválido: " + absoluto);
            atlas.wrapMode = TextureWrapMode.Clamp;
            atlasLidoEm = modificado;
            return atlas;
        }

        private static void GarantirPasta(string pasta)
        {
            if (string.IsNullOrEmpty(pasta) || AssetDatabase.IsValidFolder(pasta)) return;
            string pai = Path.GetDirectoryName(pasta).Replace('\\', '/');
            GarantirPasta(pai);
            AssetDatabase.CreateFolder(pai, Path.GetFileName(pasta));
        }
    }
}
