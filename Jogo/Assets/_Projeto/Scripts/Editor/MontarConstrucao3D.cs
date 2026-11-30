using System;
using System.IO;
using System.Text;
using Jogo.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// V1-02: configura os FBX gerados por ferramentas/blender/modelar_construcao.py
    /// (com isReadable ligado para o combinador 3D, sem materiais embutidos e tangentes MikkTSpace)
    /// e gera os prefabs em Resources/Modelos/Construcao/&lt;tipo&gt;.prefab usando os mesmos
    /// materiais da Parede.prefab atual, BoxColliders simples e nada marcado como Static.
    /// </summary>
    public static class MontarConstrucao3D
    {
        private const string PastaModelos = "Assets/_Projeto/Modelos/Construcao";
        private const string CaminhoFbxMeiaParede = "Assets/_Projeto/Modelos/Jangada/Parede.fbx";
        private const string CaminhoPrefabParedeAtual = "Assets/_Projeto/Resources/Modelos/Jangada/Parede.prefab";
        private const string CaminhoMaterialMadeira = "Assets/_Projeto/Materiais/MadeiraJangada.mat";
        private const string CaminhoMaterialCorda = "Assets/_Projeto/Materiais/CordaJangada.mat";
        private const string PastaPrefabs = "Assets/_Projeto/Resources/Modelos/Construcao";

        // Posição da dobradiça da folha dentro de porta.prefab (borda esquerda do vão de 0,90 m).
        private static readonly Vector3 PosicaoDobradicaFolha = new Vector3(-0.445f, 0f, 0f);

        private readonly struct SpecPeca
        {
            public readonly string tipo;
            public readonly string caminhoFbx;
            public readonly string caminhoFolhaFbx;

            public SpecPeca(string tipo, string caminhoFbx, string caminhoFolhaFbx = null)
            {
                this.tipo = tipo;
                this.caminhoFbx = caminhoFbx;
                this.caminhoFolhaFbx = caminhoFolhaFbx;
            }
        }

        private static readonly SpecPeca[] Pecas =
        {
            new SpecPeca(TiposPeca.Pilar, PastaModelos + "/Pilar.fbx"),
            new SpecPeca(TiposPeca.Piso, PastaModelos + "/Piso.fbx"),
            new SpecPeca(TiposPeca.Parede, PastaModelos + "/Parede.fbx"),
            new SpecPeca(TiposPeca.MeiaParede, CaminhoFbxMeiaParede),
            new SpecPeca(TiposPeca.Janela, PastaModelos + "/Janela.fbx"),
            new SpecPeca(TiposPeca.Porta, PastaModelos + "/Porta.fbx", PastaModelos + "/FolhaPorta.fbx"),
            new SpecPeca(TiposPeca.Cerca, PastaModelos + "/Cerca.fbx"),
            new SpecPeca(TiposPeca.Escada, PastaModelos + "/Escada.fbx"),
            new SpecPeca(TiposPeca.EscadaMao, PastaModelos + "/EscadaMao.fbx"),
            new SpecPeca(TiposPeca.Telhado, PastaModelos + "/Telhado.fbx"),
            new SpecPeca(TiposPeca.TelhadoInclinado, PastaModelos + "/TelhadoInclinado.fbx"),
        };

        [MenuItem("Jogo/Montar construção 3D", priority = 48)]
        public static void Montar()
        {
            AssetDatabase.Refresh();
            MontarEstacoes.GarantirPasta(PastaPrefabs);
            ObterMateriaisDaJangada(out Material madeira, out Material corda);

            var resumo = new StringBuilder();
            resumo.Append("[MontarConstrucao3D] Prefabs montados em ").Append(PastaPrefabs).Append(':');
            int totalTriangulos = 0;

            foreach (SpecPeca spec in Pecas)
            {
                GameObject modelo = PrepararECarregarFbx(spec.caminhoFbx);
                GameObject modeloFolha = string.IsNullOrEmpty(spec.caminhoFolhaFbx)
                    ? null
                    : PrepararECarregarFbx(spec.caminhoFolhaFbx);

                int triangulos = MontarPrefab(spec.tipo, modelo, modeloFolha, madeira, corda);
                totalTriangulos += triangulos;
                resumo.Append('\n').Append("  - ").Append(spec.tipo).Append(": ").Append(triangulos).Append(" triângulos");
            }

            AssetDatabase.SaveAssets();
            resumo.Append('\n').Append("Total: ").Append(Pecas.Length).Append(" prefabs, ")
                .Append(totalTriangulos).Append(" triângulos somados.");
            Debug.Log(resumo.ToString());
        }

        private static void ObterMateriaisDaJangada(out Material madeira, out Material corda)
        {
            madeira = null;
            corda = null;

            GameObject paredeAtual = AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoPrefabParedeAtual);
            if (paredeAtual != null)
            {
                MeshRenderer renderer = paredeAtual.GetComponentInChildren<MeshRenderer>(true);
                if (renderer != null && renderer.sharedMaterials != null)
                {
                    if (renderer.sharedMaterials.Length > 0) madeira = renderer.sharedMaterials[0];
                    if (renderer.sharedMaterials.Length > 1) corda = renderer.sharedMaterials[1];
                }
            }

            if (madeira == null) madeira = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMaterialMadeira);
            if (corda == null) corda = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMaterialCorda);

            if (madeira == null || corda == null)
            {
                throw new InvalidOperationException(
                    "[MontarConstrucao3D] Materiais da jangada ausentes (esperados os de " + CaminhoPrefabParedeAtual
                    + ": " + CaminhoMaterialMadeira + " e " + CaminhoMaterialCorda + "). "
                    + "Rode 'Jogo/Montar peças da jangada (Blender)' primeiro.");
            }
        }

        private static GameObject PrepararECarregarFbx(string caminhoFbx)
        {
            var importador = AssetImporter.GetAtPath(caminhoFbx) as ModelImporter;
            if (importador == null)
            {
                throw new FileNotFoundException(
                    "[MontarConstrucao3D] FBX não encontrado: " + caminhoFbx
                    + ". Rode primeiro o script ferramentas/blender/modelar_construcao.py no Blender.",
                    caminhoFbx);
            }

            bool precisaReimportar =
                !importador.isReadable
                || importador.materialImportMode != ModelImporterMaterialImportMode.None
                || importador.importTangents != ModelImporterTangents.CalculateMikk
                || importador.importCameras
                || importador.importLights
                || importador.animationType != ModelImporterAnimationType.None
                || importador.addCollider
                || !Mathf.Approximately(importador.globalScale, 1f)
                || !importador.useFileScale;

            if (precisaReimportar)
            {
                importador.isReadable = true; // o CombinadorConstrucao3D lê as malhas em runtime
                importador.materialImportMode = ModelImporterMaterialImportMode.None;
                importador.importTangents = ModelImporterTangents.CalculateMikk;
                importador.importCameras = false;
                importador.importLights = false;
                importador.animationType = ModelImporterAnimationType.None;
                importador.addCollider = false;
                importador.globalScale = 1f;
                importador.useFileScale = true;
                importador.SaveAndReimport();
            }

            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);
            if (modelo == null)
            {
                throw new InvalidOperationException("[MontarConstrucao3D] Falha ao carregar malha de " + caminhoFbx);
            }
            return modelo;
        }

        private static int MontarPrefab(string tipo, GameObject modelo, GameObject modeloFolha,
            Material madeira, Material corda)
        {
            var raiz = new GameObject(tipo);
            try
            {
                var corpo = (GameObject)PrefabUtility.InstantiatePrefab(modelo, raiz.transform);
                corpo.transform.localPosition = Vector3.zero;
                corpo.transform.localRotation = Quaternion.identity;
                corpo.transform.localScale = Vector3.one;
                AplicarMateriaisESombras(corpo, madeira, corda);

                if (modeloFolha != null)
                {
                    var noFolha = new GameObject("Folha");
                    noFolha.transform.SetParent(raiz.transform, false);
                    noFolha.transform.localPosition = PosicaoDobradicaFolha;
                    noFolha.transform.localRotation = Quaternion.identity;
                    noFolha.transform.localScale = Vector3.one;

                    var malhaFolha = (GameObject)PrefabUtility.InstantiatePrefab(modeloFolha, noFolha.transform);
                    malhaFolha.transform.localPosition = Vector3.zero;
                    malhaFolha.transform.localRotation = Quaternion.identity;
                    malhaFolha.transform.localScale = Vector3.one;
                    AplicarMateriaisESombras(malhaFolha, madeira, corda);

                    AdicionarCaixa(noFolha, new Vector3(0.44f, 1.02f, 0f), new Vector3(0.88f, 2.02f, 0.08f));
                }

                AdicionarColisores(raiz, tipo);
                RemoverMeshCollidersEDesligarStatic(raiz);

                int triangulos = ContarEValidarMalhas(raiz, tipo);
                string caminhoPrefab = PastaPrefabs + "/" + tipo + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(raiz, caminhoPrefab);
                return triangulos;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(raiz);
            }
        }

        private static void AplicarMateriaisESombras(GameObject objeto, Material madeira, Material corda)
        {
            foreach (MeshRenderer desenho in objeto.GetComponentsInChildren<MeshRenderer>(true))
            {
                int slots = Mathf.Max(1, desenho.sharedMaterials.Length);
                var materiais = new Material[slots];
                for (int i = 0; i < slots; i++)
                {
                    materiais[i] = i == 1 ? corda : madeira;
                }
                desenho.sharedMaterials = materiais;
                desenho.shadowCastingMode = ShadowCastingMode.On;
                desenho.receiveShadows = true;
            }
        }

        private static void AdicionarColisores(GameObject raiz, string tipo)
        {
            const float celula = MedidasJangada.Celula;       // 1,5 m
            const float altura = MedidasJangada.AlturaAndar;  // 2,4 m

            switch (tipo)
            {
                case TiposPeca.Pilar:
                    AdicionarCaixa(raiz, new Vector3(0f, altura * 0.5f, 0f), new Vector3(0.24f, altura, 0.24f));
                    break;

                case TiposPeca.Piso:
                    AdicionarCaixa(raiz, new Vector3(0f, -0.06f, 0f), new Vector3(celula, 0.12f, celula));
                    break;

                case TiposPeca.Parede:
                    AdicionarCaixa(raiz, new Vector3(0f, altura * 0.5f, 0f), new Vector3(celula, altura, 0.16f));
                    break;

                case TiposPeca.MeiaParede:
                    AdicionarCaixa(raiz, new Vector3(0f, 0.6f, 0f), new Vector3(celula, 1.2f, 0.16f));
                    break;

                case TiposPeca.Janela:
                    // Quatro caixas simples ao redor do vão de 0,72 × 0,80 m (bloqueia o corpo, libera a mira).
                    AdicionarCaixa(raiz, new Vector3(0f, 0.525f, 0f), new Vector3(celula, 1.05f, 0.16f));
                    AdicionarCaixa(raiz, new Vector3(0f, 2.125f, 0f), new Vector3(celula, 0.55f, 0.16f));
                    AdicionarCaixa(raiz, new Vector3(-0.555f, 1.45f, 0f), new Vector3(0.39f, 0.80f, 0.16f));
                    AdicionarCaixa(raiz, new Vector3(0.555f, 1.45f, 0f), new Vector3(0.39f, 0.80f, 0.16f));
                    break;

                case TiposPeca.Porta:
                    // Batente com vão livre de 0,90 × 2,04 m; o colisor da folha fica no filho "Folha".
                    AdicionarCaixa(raiz, new Vector3(-0.60f, altura * 0.5f, 0f), new Vector3(0.30f, altura, 0.16f));
                    AdicionarCaixa(raiz, new Vector3(0.60f, altura * 0.5f, 0f), new Vector3(0.30f, altura, 0.16f));
                    AdicionarCaixa(raiz, new Vector3(0f, 2.22f, 0f), new Vector3(0.90f, 0.36f, 0.16f));
                    break;

                case TiposPeca.Cerca:
                    AdicionarCaixa(raiz, new Vector3(0f, 0.425f, 0f), new Vector3(celula, 0.85f, 0.14f));
                    break;

                case TiposPeca.Escada:
                    // Cinco caixas simples em degrau subindo para +Z local (nenhuma MeshCollider).
                    const int passos = 5;
                    float passoZ = celula / passos;
                    float passoY = altura / passos;
                    for (int i = 0; i < passos; i++)
                    {
                        float zCentro = -celula * 0.5f + (i + 0.5f) * passoZ;
                        float yCentro = 0.18f + i * passoY;
                        AdicionarCaixa(raiz, new Vector3(0f, yCentro, zCentro), new Vector3(celula, 0.36f, passoZ));
                    }
                    break;

                case TiposPeca.EscadaMao:
                    // Encostada na borda +Z local (até 0,35 m dela).
                    AdicionarCaixa(raiz, new Vector3(0f, altura * 0.5f, 0.63f), new Vector3(0.62f, altura, 0.22f));
                    break;

                case TiposPeca.Telhado:
                    AdicionarCaixa(raiz, new Vector3(0f, -0.09f, 0f), new Vector3(celula, 0.18f, celula));
                    break;

                case TiposPeca.TelhadoInclinado:
                    // Quatro caixas simples acompanhando a inclinação de 0 a +1,2 m em +Z local.
                    const int faixas = 4;
                    float dz = celula / faixas;
                    float dy = 1.2f / faixas;
                    for (int i = 0; i < faixas; i++)
                    {
                        float zCentro = -celula * 0.5f + (i + 0.5f) * dz;
                        float yCentro = 0.06f + i * dy;
                        AdicionarCaixa(raiz, new Vector3(0f, yCentro, zCentro), new Vector3(celula, 0.24f, dz));
                    }
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Tipo de peça desconhecido.");
            }
        }

        private static void AdicionarCaixa(GameObject alvo, Vector3 centro, Vector3 tamanho)
        {
            var caixa = alvo.AddComponent<BoxCollider>();
            caixa.center = centro;
            caixa.size = tamanho;
        }

        private static void RemoverMeshCollidersEDesligarStatic(GameObject raiz)
        {
            foreach (MeshCollider mc in raiz.GetComponentsInChildren<MeshCollider>(true))
            {
                UnityEngine.Object.DestroyImmediate(mc);
            }

            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.isStatic = false;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, (StaticEditorFlags)0);
            }
        }

        private static int ContarEValidarMalhas(GameObject raiz, string tipo)
        {
            int triangulos = 0;
            int malhas = 0;
            foreach (MeshFilter filtro in raiz.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh malha = filtro.sharedMesh;
                if (malha == null) continue;
                if (!malha.isReadable)
                {
                    throw new InvalidOperationException(
                        "[MontarConstrucao3D] Malha de '" + tipo + "' (" + malha.name + ") não ficou isReadable.");
                }
                triangulos += malha.triangles.Length / 3;
                malhas++;
            }

            if (malhas == 0 || triangulos == 0)
            {
                throw new InvalidOperationException("[MontarConstrucao3D] Prefab '" + tipo + "' ficou sem malha.");
            }
            return triangulos;
        }
    }
}
