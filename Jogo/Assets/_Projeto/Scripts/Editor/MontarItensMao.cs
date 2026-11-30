using System;
using System.Collections.Generic;
using Jogo.Itens;
using Jogo.Jogador;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// A7d: itens na mão e no chão com os modelos KayKit (RPG Tools, Fantasy Weapons e Adventurers).
    ///
    /// Cada prefab (Resources/Modelos/Itens/KayKit/&lt;id&gt;.prefab) fica na POSE DO CHÃO: deitado, centrado em X/Z
    /// e apoiado em y = 0 (é assim que a FabricaVisual.CriarItem e os projéteis o instanciam). Os itens que vão
    /// para a mão ganham também o filho vazio "Pega" (FerramentasJogador.NomePega): a origem dele é onde a mão
    /// segura, o +Y dele aponta para a cabeça da ferramenta, o +Z para a frente, e a escala dele multiplica a
    /// escala padrão da mão. O FerramentasJogador encaixa a Pega na origem de "Mao" com o giro padrão da
    /// FabricaVisual, o mesmo que os braços (BracosPrimeiraPessoa) usam para fechar os dedos.
    ///
    /// Nos modelos KayKit a origem já é o ponto da mão dos personagens (cabo em +Y, cabeça em +Y, lâmina no
    /// plano XY): por isso quase todas as Pegas ficam na origem e sem giro.
    /// Gancho, vara de pesca, pistola sinalizadora e tocha não passam por aqui (autorais ou de outra frente).
    /// </summary>
    public static class MontarItensMao
    {
        public const string Pasta = "Assets/_Projeto/Resources/Modelos/Itens/KayKit";
        private const string PastaItens = "Assets/_Projeto/Resources/Itens";
        private const string Marca = "[MontarItensMao]";

        /// <summary>Um item trocado por modelo KayKit.</summary>
        public sealed class Especificacao
        {
            public readonly string Id;
            public readonly PacoteKayKit Pacote;
            public readonly string Modelo;
            /// <summary>Maior dimensão no mundo, em metros (na mão vale × 0,55 da FabricaVisual × EscalaMao).</summary>
            public readonly float Tamanho;
            /// <summary>Giro do modelo para ficar deitado no chão (a raiz do prefab fica sem giro).</summary>
            public readonly Vector3 GiroChao;
            /// <summary>Vai para a mão: ganha o filho "Pega".</summary>
            public readonly bool NaMao;
            /// <summary>Ponto da mão no espaço do FBX (unidades do FBX, antes da escala).</summary>
            public readonly Vector3 PontoPega;
            /// <summary>Giro da Pega no espaço do FBX: leva o +Y da Pega para a cabeça e o +Z para a frente.</summary>
            public readonly Vector3 GiroPega;
            public readonly float EscalaMao;

            public Especificacao(string id, PacoteKayKit pacote, string modelo, float tamanho, Vector3 giroChao,
                bool naMao = false, Vector3 pontoPega = default, Vector3 giroPega = default, float escalaMao = 1f)
            {
                Id = id; Pacote = pacote; Modelo = modelo; Tamanho = tamanho; GiroChao = giroChao;
                NaMao = naMao; PontoPega = pontoPega; GiroPega = giroPega; EscalaMao = escalaMao;
            }
        }

        private static readonly Vector3 Deitado = new Vector3(90f, 0f, 0f); // cabo (+Y) para a frente, lâmina virada para baixo

        /// <summary>Tabela item por item (o porquê de cada escolha está no relatório do A7d).</summary>
        public static readonly Especificacao[] Especificacoes =
        {
            // Lâmina larga e dentada: lê como "sucata" melhor que as espadas limpas do Fantasy Weapons.
            new Especificacao("espada_sucata", PacoteKayKit.Adventurers, "sword_1handed", 1.05f, Deitado, naMao: true),
            // Segurada perto da ponta de trás (9% do cabo): pelo meio, metade dela entrava na barra de itens (A8-02).
            new Especificacao("lanca", PacoteKayKit.FantasyWeapons, "spear_A", 2.0f, Deitado, naMao: true,
                pontoPega: new Vector3(0f, -0.75f, 0f)),
            // O arco vem deitado no FBX (braços em X, frente em +Z) e a corda fica do lado do jogador. Na mão ele fica
            // quase deitado, como em outros jogos em 1ª pessoa: em pé, o braço de baixo entrava na barra de itens (A8-02).
            new Especificacao("arco", PacoteKayKit.FantasyWeapons, "bow_A_withString", 1.25f, Vector3.zero, naMao: true,
                giroPega: new Vector3(0f, 0f, 10f)),
            new Especificacao("besta", PacoteKayKit.Adventurers, "crossbow_1handed", 0.8f, Vector3.zero, naMao: true),
            // Pá: segurada logo abaixo da alça em T, com a lâmina para cima (visível em 1ª pessoa).
            new Especificacao("pa", PacoteKayKit.RPGTools, "shovel", 1.1f, Deitado, naMao: true,
                pontoPega: new Vector3(0f, 0.42f, 0f), giroPega: new Vector3(0f, 0f, 180f)),
            // Projéteis: o prefab também é o visual da flecha em voo (ponta em +Z).
            new Especificacao("flecha", PacoteKayKit.FantasyWeapons, "arrow_A", 0.8f, Vector3.zero),
            new Especificacao("virote", PacoteKayKit.Adventurers, "arrow_crossbow", 0.5f, Vector3.zero),
            new Especificacao("copo", PacoteKayKit.Adventurers, "mug_empty", 0.24f, Vector3.zero),
            new Especificacao("copo_agua", PacoteKayKit.Adventurers, "mug_full", 0.246f, Vector3.zero),
            // Diário deitado sobre a capa de trás (a espessura do livro está em X no FBX).
            new Especificacao("diario_capitao", PacoteKayKit.RPGTools, "journal_closed", 0.3f, new Vector3(0f, 0f, 90f)),
        };

        /// <summary>Itens sem modelo próprio que mostram o de outro (o MontarIlhaPirata faz o mesmo com o blueprint).</summary>
        private static readonly string[,] Reaproveitam = { { "blueprint_besta", "besta" } };

        public static string CaminhoPrefab(string id) => Pasta + "/" + id + ".prefab";

        /// <summary>
        /// Visual definitivo do item (A7d) ou, se ele ainda não foi montado, o reserva de quem chama. Os montadores
        /// das ilhas usam isto para não desfazer o visual do item quando rodam depois deste montador.
        /// </summary>
        public static GameObject VisualOu(string id, GameObject reserva)
        {
            var pronto = AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoPrefab(id));
            return pronto != null ? pronto : reserva;
        }

        /// <summary>Ícone em silhueta do item (RenderizarIcones) ou o reserva de quem chama.</summary>
        public static Sprite IconeOu(string id, Sprite reserva)
        {
            var pronto = AssetDatabase.LoadAssetAtPath<Sprite>(RenderizarIcones.CaminhoIcone(id));
            return pronto != null ? pronto : reserva;
        }

        public static Especificacao Buscar(string id)
        {
            foreach (Especificacao e in Especificacoes)
                if (e.Id == id) return e;
            return null;
        }

        [MenuItem("Jogo/KayKit/Montar itens na mão e no chão (A7d)", priority = 61)]
        public static void Montar()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Saia do Play antes de montar os itens.");
            var ids = new string[Especificacoes.Length];
            for (int i = 0; i < ids.Length; i++) ids[i] = Especificacoes[i].Id;
            Dictionary<string, GameObject> prontos = GarantirPrefabs(ids);
            int ligados = 0;
            foreach (KeyValuePair<string, GameObject> par in prontos)
                if (LigarItem(par.Key, par.Value)) ligados++;
            for (int i = 0; i < Reaproveitam.GetLength(0); i++)
                if (prontos.TryGetValue(Reaproveitam[i, 1], out GameObject visual) && LigarItem(Reaproveitam[i, 0], visual)) ligados++;
            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} {prontos.Count} prefabs em {Pasta}; {ligados} itens com prefabVisual novo. "
                + "Depois: RenderizarIcones.Gerar (com -ComGraficos) para os ícones da mochila.");
        }

        /// <summary>Monta (ou remonta) os prefabs pedidos. Usado também pelo MontarCombate.</summary>
        public static Dictionary<string, GameObject> GarantirPrefabs(params string[] ids)
        {
            ImportarPacotesKayKit.GarantirImportados();
            MontarEstacoes.GarantirPasta(Pasta);
            Material itens = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesKayKit.CaminhoMatItens)
                ?? throw new InvalidOperationException($"{Marca} Falta {ImportarPacotesKayKit.CaminhoMatItens}. Rode ImportarPacotesKayKit.GarantirImportados.");
            var prontos = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            foreach (string id in ids)
            {
                Especificacao especificacao = Buscar(id)
                    ?? throw new ArgumentException($"{Marca} Item sem especificação KayKit: {id}", nameof(ids));
                prontos[id] = CriarPrefab(especificacao, itens);
            }
            return prontos;
        }

        private static GameObject CriarPrefab(Especificacao e, Material itens)
        {
            GameObject fbx = ImportarPacotesKayKit.CarregarFbx(e.Pacote, e.Modelo);
            var raiz = new GameObject(e.Id);
            try
            {
                GameObject modelo = Object.Instantiate(fbx, raiz.transform, false);
                modelo.name = "Modelo";
                foreach (Animator animador in modelo.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(animador);
                foreach (Collider colisor in modelo.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(colisor);
                TrocarPeleSemOssos(modelo);
                ImportarPacotesKayKit.AplicarMaterial(modelo, itens);
                foreach (Renderer desenho in modelo.GetComponentsInChildren<Renderer>(true))
                {
                    // Item pequeno e ferramenta em 1ª pessoa: sem sombra projetada (como as ferramentas antigas).
                    desenho.shadowCastingMode = ShadowCastingMode.Off;
                    desenho.receiveShadows = true;
                }

                Transform t = modelo.transform;
                t.localRotation = Quaternion.Euler(e.GiroChao);
                t.localScale = Vector3.one;
                t.localPosition = Vector3.zero;
                Bounds inicial = Limites(raiz);
                float maior = Mathf.Max(inicial.size.x, Mathf.Max(inicial.size.y, inicial.size.z));
                if (maior < 1e-4f) throw new InvalidOperationException($"{Marca} Modelo sem malha visível: {e.Pacote}/{e.Modelo}");
                t.localScale = Vector3.one * (e.Tamanho / maior);
                Bounds escalado = Limites(raiz);
                t.localPosition = new Vector3(-escalado.center.x, -escalado.min.y, -escalado.center.z);

                if (e.NaMao)
                {
                    // Criada no espaço do FBX e levada para a raiz mantendo a pose: a conta fica no próprio Unity.
                    var pega = new GameObject(FerramentasJogador.NomePega).transform;
                    pega.SetParent(t, false);
                    pega.localPosition = e.PontoPega;
                    pega.localRotation = Quaternion.Euler(e.GiroPega);
                    pega.SetParent(raiz.transform, true);
                    pega.localScale = Vector3.one * e.EscalaMao;
                }

                string caminho = CaminhoPrefab(e.Id);
                GameObject salvo = PrefabUtility.SaveAsPrefabAsset(raiz, caminho, out bool ok);
                if (!ok || salvo == null) throw new InvalidOperationException($"{Marca} Falha ao salvar {caminho}");
                return salvo;
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        /// <summary>
        /// FBX com forma de mistura (o arco tem "Draw") vem como SkinnedMeshRenderer sem ossos. No item, a forma
        /// não é usada: vira MeshRenderer comum (sem custo de pele por quadro e medido pelo ItemFlutuante).
        /// </summary>
        private static void TrocarPeleSemOssos(GameObject modelo)
        {
            foreach (SkinnedMeshRenderer pele in modelo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (pele.bones != null && pele.bones.Length > 0) continue;
                GameObject dono = pele.gameObject;
                Mesh malha = pele.sharedMesh;
                Material[] materiais = pele.sharedMaterials;
                Object.DestroyImmediate(pele);
                dono.AddComponent<MeshFilter>().sharedMesh = malha;
                dono.AddComponent<MeshRenderer>().sharedMaterials = materiais;
            }
        }

        private static Bounds Limites(GameObject raiz)
        {
            bool tem = false;
            var limites = new Bounds();
            foreach (Renderer desenho in raiz.GetComponentsInChildren<Renderer>(true))
            {
                if (!tem) { limites = desenho.bounds; tem = true; }
                else limites.Encapsulate(desenho.bounds);
            }
            return limites;
        }

        /// <summary>Liga o prefab ao item que já existe (não cria item novo; a tocha é de outra frente).</summary>
        private static bool LigarItem(string id, GameObject prefab)
        {
            if (id == "tocha") return false;
            var item = AssetDatabase.LoadAssetAtPath<ItemDefinicao>(PastaItens + "/" + id + ".asset");
            if (item == null)
            {
                Debug.LogWarning($"{Marca} Item {id} não existe em {PastaItens}; prefab montado, mas não ligado.");
                return false;
            }
            if (item.prefabVisual == prefab) return false;
            item.prefabVisual = prefab;
            EditorUtility.SetDirty(item);
            return true;
        }
    }
}
