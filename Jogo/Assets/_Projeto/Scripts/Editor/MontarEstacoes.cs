using System.Collections.Generic;
using Jogo.Mundo;
using UnityEditor;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Estações refeitas (P3-05) com as peças dos pacotes CC0 (Resources/Modelos/Pecas, criadas pelo
    /// ImportarModelos) e partículas de fogo, fumaça e vapor (P7-03, criadas pelo MontarEfeitos).
    /// Gera Resources/Modelos/Estacoes/&lt;tipo&gt;.prefab mantendo o que o jogo usa:
    /// o colisor (o botão Usar mira nele) e as partes animadas pelo EstacaoVisual
    /// ("Broto" na horta; "Mastro/Bandeira" e "Giratorio/Pano" na vela).
    /// </summary>
    public static class MontarEstacoes
    {
        private const string Pasta = "Assets/_Projeto/Resources/Modelos/Estacoes";

        [MenuItem("Jogo/Montar estações (modelos)", priority = 46)]
        public static void Montar()
        {
            GarantirPasta(Pasta);

            Salvar("purificador", raiz =>
            {
                Peca("fogueira_buraco", raiz, new Vector3(0f, 0f, 0f), 0f, 0.8f);
                Peca("balde", raiz, new Vector3(0f, 0.18f, 0f), 15f, 1f);
                AnexarEfeitosEstacao(raiz,
                    (MontarEfeitos.CaminhoVaporPurificador, new Vector3(0f, 0.48f, 0f)));
            }, new Vector3(0f, 0.35f, 0f), new Vector3(0.8f, 0.7f, 0.8f));

            Salvar("grelha", raiz =>
            {
                Peca("fogueira_suporte", raiz, Vector3.zero, 0f, 0.9f);
                AnexarEfeitosEstacao(raiz,
                    (MontarEfeitos.CaminhoFogoGrelha, new Vector3(0f, 0.22f, 0f)),
                    (MontarEfeitos.CaminhoFumacaGrelha, new Vector3(0f, 0.44f, 0f)));
            }, new Vector3(0f, 0.4f, 0f), new Vector3(0.9f, 0.8f, 0.8f));

            Salvar("horta", raiz =>
            {
                Peca("caixa_aberta", raiz, Vector3.zero, 0f, 1f);
                var broto = new GameObject("Broto").transform;
                broto.SetParent(raiz, false);
                broto.localPosition = new Vector3(0f, 0.32f, 0f);
                for (int i = 0; i < 4; i++)
                {
                    var p = new Vector3((i % 2 - 0.5f) * 0.42f, 0f, (i / 2 - 0.5f) * 0.42f);
                    Peca("capim", broto, p, i * 70f, 0.7f, "Ilha/");
                }
                broto.gameObject.SetActive(false);
            }, new Vector3(0f, 0.3f, 0f), new Vector3(1.1f, 0.6f, 1.1f));

            Salvar("rede", raiz =>
            {
                // Cerca na borda virada para a água (+Z), metade dentro d'água, segurando o que bóia.
                Peca("cerca", raiz, new Vector3(0f, -0.45f, 0.82f), 0f, 1f);
            }, new Vector3(0f, 0.3f, 0.6f), new Vector3(1.4f, 0.9f, 1f));

            Salvar("vela", raiz =>
            {
                var mastro = new GameObject("Mastro").transform;
                mastro.SetParent(raiz, false);
                Peca("mastro", mastro, Vector3.zero, 0f, 1f);
                var bandeira = new GameObject("Bandeira").transform;
                bandeira.SetParent(mastro, false);
                bandeira.localPosition = new Vector3(0f, 3.75f, 0f);
                Peca("bandeira", bandeira, Vector3.zero, 90f, 0.6f);

                var giratorio = new GameObject("Giratorio").transform;
                giratorio.SetParent(raiz, false);
                var pano = new GameObject("Pano").transform;
                pano.SetParent(giratorio, false);
                Peca("lona", pano, new Vector3(0f, 1.0f, -0.15f), 0f, 1.3f);
                pano.gameObject.SetActive(false);
            }, new Vector3(0f, 0.8f, 0f), new Vector3(0.7f, 1.6f, 0.7f));

            // O visual pode passar da célula; o colisor fica dentro dos 1,5 m para não invadir a vizinha.
            Salvar("cama", raiz => Peca("colchonete", raiz, Vector3.zero, 0f, 1.05f), // Frente 2-B3: ~1,8 m (era 1,45 m, pequena para o jogador)
                new Vector3(0f, 0.22f, 0f), new Vector3(1.0f, 0.5f, 1.4f));

            MontarBaus();
            AssetDatabase.SaveAssets();
            Debug.Log("[MontarEstacoes] 8 estações montadas em " + Pasta);
        }

        /// <summary>Baús da V1-03 (KayKit Dungeon, paleta original). Separado para não remontar as estações aprovadas.</summary>
        [MenuItem("Jogo/Montar baús", priority = 47)]
        public static void MontarBaus()
        {
            GarantirPasta(Pasta);
            Salvar(Jogo.Core.BausDaJangada.Pequeno, raiz => PecaKayKit("chest", raiz, 0.85f),
                new Vector3(0f, 0.32f, 0f), new Vector3(0.9f, 0.64f, 0.7f));
            Salvar(Jogo.Core.BausDaJangada.Grande, raiz => PecaKayKit("trunk_large_A", raiz, 1.25f),
                new Vector3(0f, 0.4f, 0f), new Vector3(1.25f, 0.8f, 0.8f));
            AssetDatabase.SaveAssets();
        }

        /// <summary>Modelo do Dungeon apoiado no piso, centrado na célula, com o maior lado da base em <paramref name="lado"/> m.</summary>
        private static void PecaKayKit(string modelo, Transform raiz, float lado)
        {
            ImportarPacotesKayKit.GarantirImportados();
            GameObject fbx = ImportarPacotesKayKit.CarregarFbx(PacoteKayKit.Dungeon, modelo);
            var material = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesKayKit.CaminhoMatItens);
            GameObject objeto = Object.Instantiate(fbx, raiz, false);
            objeto.name = modelo;
            ImportarPacotesKayKit.AplicarMaterial(objeto, material);
            foreach (Collider c in objeto.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            Bounds limites = Limites(objeto);
            objeto.transform.localScale *= lado / Mathf.Max(0.01f, Mathf.Max(limites.size.x, limites.size.z));
            limites = Limites(objeto);
            objeto.transform.position -= new Vector3(limites.center.x, limites.min.y, limites.center.z);
            Debug.Log($"[MontarEstacoes] {modelo}: {limites.size.x:0.00} × {limites.size.y:0.00} × {limites.size.z:0.00} m");
        }

        private static Bounds Limites(GameObject objeto)
        {
            Renderer[] desenhos = objeto.GetComponentsInChildren<Renderer>(true);
            Bounds b = desenhos[0].bounds;
            foreach (Renderer d in desenhos) b.Encapsulate(d.bounds);
            return b;
        }

        /// <summary>Cria a pasta e as que faltarem acima dela (ex.: Resources/Modelos/Estacoes).</summary>
        public static void GarantirPasta(string caminho)
        {
            if (AssetDatabase.IsValidFolder(caminho)) return;
            int barra = caminho.LastIndexOf('/');
            string pai = caminho.Substring(0, barra);
            GarantirPasta(pai);
            AssetDatabase.CreateFolder(pai, caminho.Substring(barra + 1));
        }

        private static void Salvar(string tipo, System.Action<Transform> montar, Vector3 centroColisor, Vector3 tamanhoColisor)
        {
            var raiz = new GameObject("Estacao " + tipo);
            montar(raiz.transform);
            var colisor = raiz.AddComponent<BoxCollider>();
            colisor.center = centroColisor;
            colisor.size = tamanhoColisor;
            PrefabUtility.SaveAsPrefabAsset(raiz, Pasta + "/" + tipo + ".prefab");
            Object.DestroyImmediate(raiz);
        }

        private static void Peca(string nome, Transform pai, Vector3 posicao, float giro, float escala, string pasta = "Pecas/")
        {
            var prefab = Resources.Load<GameObject>("Modelos/" + pasta + nome);
            if (prefab == null)
            {
                Debug.LogWarning("[MontarEstacoes] Falta Modelos/" + pasta + nome + " (rode Jogo > Importar modelos dos pacotes).");
                return;
            }
            var objeto = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pai);
            objeto.transform.localPosition = posicao;
            objeto.transform.localRotation = Quaternion.Euler(0f, giro, 0f);
            objeto.transform.localScale = Vector3.one * escala;
        }

        private static void AnexarEfeitosEstacao(Transform raiz, params (string caminhoPrefab, Vector3 posicao)[] efeitos)
        {
            var sistemas = new List<ParticleSystem>(efeitos.Length);
            for (int i = 0; i < efeitos.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(efeitos[i].caminhoPrefab);
                if (prefab == null)
                {
                    Debug.LogWarning("[MontarEstacoes] Falta " + efeitos[i].caminhoPrefab +
                                     " (rode antes Jogo > Montar efeitos e partículas (P7)).");
                    continue;
                }
                var objeto = (GameObject)PrefabUtility.InstantiatePrefab(prefab, raiz);
                objeto.transform.localPosition = efeitos[i].posicao;
                objeto.transform.localRotation = Quaternion.identity;
                var ps = objeto.GetComponent<ParticleSystem>();
                if (ps != null) sistemas.Add(ps);
            }

            if (sistemas.Count == 0) return;

            var controle = raiz.gameObject.AddComponent<EfeitoEstacao>();
            var serializado = new SerializedObject(controle);
            SerializedProperty prop = serializado.FindProperty("sistemas");
            prop.arraySize = sistemas.Count;
            for (int i = 0; i < sistemas.Count; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = sistemas[i];
            }
            serializado.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
