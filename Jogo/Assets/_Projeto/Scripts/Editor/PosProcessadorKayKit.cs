using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Ferramentas
{
    /// <summary>UVs sempre partem do FBX original; reimportar nunca aplica o atlas duas vezes.</summary>
    public sealed class PosProcessadorKayKit : AssetPostprocessor
    {
        public override uint GetVersion() => 3; // 3: remapeamento só por UV (malha vazia ao reimportar sem leitura)

        public static bool EhOrganico(string caminho)
        {
            string nome = Path.GetFileNameWithoutExtension(caminho).ToLowerInvariant();
            return nome.StartsWith("rock") || nome.StartsWith("bush") || nome.StartsWith("tree")
                || nome.StartsWith("deadtree") || nome.StartsWith("hill") || nome.StartsWith("mountain")
                || nome.StartsWith("rubble") || nome.StartsWith("stone_");
        }

        private bool EhQuaternius => assetPath.StartsWith("Assets/_Projeto/Modelos/Quaternius/", StringComparison.Ordinal);

        private void OnPreprocessModel()
        {
            bool kaykit = assetPath.StartsWith(ImportarPacotesKayKit.PastaModelos + "/", StringComparison.Ordinal);
            if (!kaykit && !(EhQuaternius && EhOrganico(assetPath))) return;
            var importador = (ModelImporter)assetImporter;
            bool animacao = assetPath.Contains("/Animacoes/Rig_Medium/");
            bool personagem = ImportarPacotesKayKit.EhPersonagem(assetPath);
            importador.globalScale = 1f;
            importador.useFileScale = true;
            importador.importCameras = false;
            importador.importLights = false;
            importador.addCollider = false;
            importador.meshCompression = ModelImporterMeshCompression.Medium;
            // Os montadores antigos habilitam leitura temporariamente para assar malhas.
            // Não desfazer esse pedido durante SaveAndReimport.
            if (importador.userData != ImportarPacotesKayKit.Versao) importador.isReadable = false;
            importador.importNormals = EhOrganico(assetPath) ? ModelImporterNormals.Calculate : ModelImporterNormals.Import;
            if (EhOrganico(assetPath))
            {
                importador.normalSmoothingAngle = 50f;
                importador.normalSmoothingSource = ModelImporterNormalSmoothingSource.FromAngle;
            }
            if (kaykit)
            {
                // InPrefab permite ler a identidade de cada submaterial, sem extrair .mat do FBX.
                importador.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importador.materialLocation = ModelImporterMaterialLocation.InPrefab;
                importador.importAnimation = animacao;
                importador.animationType = personagem || animacao ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
                importador.optimizeGameObjects = personagem || animacao;
                importador.skinWeights = ModelImporterSkinWeights.Custom;
                importador.maxBonesPerVertex = 2;
                importador.minBoneWeight = .001f;
            }
        }

        private void OnPostprocessModel(GameObject raiz)
        {
            if (EhQuaternius)
            {
                if (EhOrganico(assetPath)) assetImporter.userData = ImportarPacotesKayKit.Versao;
                // Rochas Quaternius usam cor de vértice, não paleta UV. O pixel branco do gutter
                // conserva essa cor quando recebem Rocha_<Bioma>, que compartilha o atlas.
                if (!Path.GetFileName(assetPath).StartsWith("Rock", StringComparison.OrdinalIgnoreCase)) return;
                var vistas = new HashSet<Mesh>();
                foreach (MeshFilter filtro in raiz.GetComponentsInChildren<MeshFilter>(true))
                {
                    Mesh malha = filtro.sharedMesh;
                    if (malha == null || !vistas.Add(malha)) continue;
                    var uv = new Vector2[malha.vertexCount];
                    float branco = (ImportarPacotesKayKit.TamanhoAtlas - 1.5f) / ImportarPacotesKayKit.TamanhoAtlas;
                    for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(branco, branco);
                    malha.uv = uv;
                }
                return;
            }
            if (assetPath.Contains("/Animacoes/Rig_Medium/"))
            { assetImporter.userData = ImportarPacotesKayKit.Versao; return; }
            if (!ImportarPacotesKayKit.TentarPacote(assetPath, out PacoteKayKit pacote)) return;
            Material itens = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesKayKit.CaminhoMatItens);
            // Importação automática antes do comando de preparação: não carimbar modelo incompleto.
            if (itens == null)
            {
                assetImporter.userData = "";
                Debug.LogWarning("[ImportarPacotesKayKit] Materiais ainda ausentes; rode GarantirImportados: " + assetPath);
                return;
            }
            bool personagem = ImportarPacotesKayKit.EhPersonagem(assetPath);
            var processadas = new Dictionary<Mesh, Material[]>();
            foreach (Renderer renderer in raiz.GetComponentsInChildren<Renderer>(true))
            {
                if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) continue;
                Material[] originais = renderer.sharedMaterials;
                MeshFilter filtro = renderer.GetComponent<MeshFilter>();
                Mesh malha = renderer is SkinnedMeshRenderer pele ? pele.sharedMesh : filtro != null ? filtro.sharedMesh : null;
                if (malha == null) continue;
                if (personagem)
                {
                    var materiais = new Material[originais.Length];
                    for (int i = 0; i < materiais.Length; i++)
                    {
                        var paleta = ImportarPacotesKayKit.ObterPaleta(pacote, originais[i]);
                        materiais[i] = CarregarMaterialOriginal(paleta, true);
                    }
                    renderer.sharedMaterials = materiais;
                    if (renderer is SkinnedMeshRenderer skin)
                    { skin.quality = SkinQuality.Bone2; skin.updateWhenOffscreen = false; }
                    continue;
                }
                if (processadas.TryGetValue(malha, out Material[] prontos))
                { renderer.sharedMaterials = prontos; continue; }
                Vector2[] uv = malha.uv;
                bool fora = uv.Length != malha.vertexCount;
                foreach (Vector2 ponto in uv)
                    if (float.IsNaN(ponto.x) || float.IsNaN(ponto.y) || ponto.x < 0 || ponto.x > 1 || ponto.y < 0 || ponto.y > 1) { fora = true; break; }
                if (fora)
                {
                    var materiais = new Material[originais.Length];
                    for (int i = 0; i < materiais.Length; i++)
                        materiais[i] = CarregarMaterialOriginal(ImportarPacotesKayKit.ObterPaleta(pacote, originais[i]), false);
                    renderer.sharedMaterials = materiais;
                    processadas.Add(malha, materiais);
                    Debug.LogWarning("[ImportarPacotesKayKit] EXCEÇÃO UV fora de [0,1]: " + assetPath + " / " + malha.name
                        + ". Preservado material próprio. Use AplicarMaterial para não sobrescrevê-lo; contabilize o material extra na ilha.");
                    continue;
                }
                if (originais.Length != malha.subMeshCount)
                    throw new InvalidOperationException("Submateriais incompatíveis: " + assetPath + " / " + malha.name);
                RemapearParaAtlas(malha, uv, pacote, originais);
                // Um material (o atlas) por submalha: o CombinadorIlha junta tudo por material depois.
                var doAtlas = new Material[malha.subMeshCount];
                for (int i = 0; i < doAtlas.Length; i++) doAtlas[i] = itens;
                renderer.sharedMaterials = doAtlas;
                processadas.Add(malha, doAtlas);
            }
            assetImporter.userData = ImportarPacotesKayKit.Versao;
        }

        /// <summary>
        /// Leva o UV0 de cada submalha para a célula do atlas trocando SÓ as coordenadas de textura.
        /// Nada de CombineMeshes nem SetVertices: com a leitura desligada (montador reimportando) o Unity
        /// recusa os dois ("Cannot combine into mesh..." / "Not allowed to access vertices") e a malha ficava
        /// vazia. As submalhas continuam separadas (mapa = papel + madeira), todas com o material do atlas;
        /// um vértice compartilhado entre submalhas fica com a célula da primeira que o usa.
        /// </summary>
        private static void RemapearParaAtlas(Mesh malha, Vector2[] uv, PacoteKayKit pacote, Material[] originais)
        {
            var uvNovo = new Vector2[uv.Length];
            var feito = new bool[uv.Length];
            Rect primeira = ImportarPacotesKayKit.RetanguloCelula(ImportarPacotesKayKit.ObterPaleta(pacote, originais[0]).Celula);
            for (int sub = 0; sub < malha.subMeshCount; sub++)
            {
                Rect celula = sub == 0 ? primeira
                    : ImportarPacotesKayKit.RetanguloCelula(ImportarPacotesKayKit.ObterPaleta(pacote, originais[sub]).Celula);
                foreach (int indice in malha.GetTriangles(sub))
                {
                    if (feito[indice]) continue;
                    feito[indice] = true;
                    uvNovo[indice] = celula.position + Vector2.Scale(uv[indice], celula.size);
                }
            }
            for (int i = 0; i < uvNovo.Length; i++)
                if (!feito[i]) uvNovo[i] = primeira.position + Vector2.Scale(uv[i], primeira.size);
            malha.uv = uvNovo;
        }

        private static Material CarregarMaterialOriginal(ImportarPacotesKayKit.Paleta paleta, bool personagem)
        {
            string caminho = ImportarPacotesKayKit.CaminhoMaterialOriginal(paleta, personagem);
            return AssetDatabase.LoadAssetAtPath<Material>(caminho)
                ?? throw new InvalidOperationException("Material KayKit ausente: " + caminho + ". Rode GarantirImportados.");
        }
    }
}
