using System;
using System.Collections.Generic;
using System.IO;
using Jogo.Audio;
using Jogo.Combate;
using Jogo.Core;
using Jogo.Itens;
using Jogo.UI;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Jogo.Ferramentas
{
    /// <summary>E6: todos os modelos, partículas e dados são preparados antes do build.</summary>
    public static class MontarCombate
    {
        private const string Recursos = "Assets/_Projeto/Resources/";
        private const string Pasta = Recursos + "Combate/";
        private const string Modelos = "Assets/_Projeto/Modelos/Combate/";
        /// <summary>Armas e munições cujo visual (mão, chão e voo) vem do MontarItensMao (A7d).</summary>
        private static readonly string[] IdsKayKit = { "espada_sucata", "arco", "besta", "flecha", "virote" };
        private static Material material;

        [MenuItem("Jogo/Combate E6/Montar armas, canhão e alvo", priority = 54)]
        public static void Montar()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Saia do Play antes de montar o combate.");
            // A7d: espada, arco, besta, flecha e virote vêm dos pacotes KayKit (MontarItensMao); do Blender ficam
            // só a bala, o canhão e o alvo de treino.
            string[] modelos = { "BalaCanhao", "CanhaoBase", "CanhaoTubo", "AlvoTreino" };
            foreach (string nome in modelos)
                if (!File.Exists(Modelos + nome + ".fbx")) throw new FileNotFoundException("Execute modelar_armas.py primeiro: " + nome);
            foreach (string p in new[] { Pasta, Pasta + "Armas", Pasta + "Projeteis", Pasta + "Visuais", Recursos + "Itens", Recursos + "Receitas", Recursos + "Audio", Recursos + "Modelos/Estacoes" }) Directory.CreateDirectory(p);
            AssetDatabase.Refresh();
            material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Projeto/Materiais/CorDeVertice.mat");
            if (material == null) throw new InvalidOperationException("Falta o material CorDeVertice do projeto.");
            foreach (string nome in modelos)
            {
                var importador = (ModelImporter)AssetImporter.GetAtPath(Modelos + nome + ".fbx");
                importador.isReadable = false; importador.importAnimation = false; importador.addCollider = false;
                importador.materialImportMode = ModelImporterMaterialImportMode.None;
                importador.SaveAndReimport();
            }
            var kaykit = MontarItensMao.GarantirPrefabs(IdsKayKit);
            var espada = kaykit["espada_sucata"];
            var arco = kaykit["arco"]; var besta = kaykit["besta"];
            var flecha = kaykit["flecha"]; var virote = kaykit["virote"]; var bala = Visual("BalaCanhao", "bala_canhao");
            var canhao = Canhao();
            var config = Asset<ConfiguracaoCombate>(Pasta + "Configuracao.asset", out _);
            config.prefabImpacto = Impacto(); config.prefabAlvoTeste = Alvo();
            config.armas = new[] {
                Definicao("lanca", TipoArma.CorpoACorpo, Balanceamento.Atual.danoLanca, TipoDano.Perfuracao, 4.5f, .2f, 40f, null, null),
                Definicao("espada_sucata", TipoArma.CorpoACorpo, 35f, TipoDano.Corte, 2.6f, .45f, 28f, null, null),
                Definicao("arco", TipoArma.Distancia, 25f, TipoDano.Perfuracao, 90f, .7f, 0f, "flecha", Projetil(flecha, "flecha")),
                Definicao("besta", TipoArma.Distancia, 45f, TipoDano.Perfuracao, 120f, 1.3f, 0f, "virote", Projetil(virote, "virote")),
                Definicao("canhao", TipoArma.Canhao, 100f, TipoDano.Impacto, 140f, 2f, 0f, "bala_canhao", Projetil(bala, "bala_canhao"))
            };
            Item("espada_sucata", espada, AcaoPrincipal.CorpoACorpo, 30);
            Item("arco", arco, AcaoPrincipal.Distancia, 40); Item("besta", besta, AcaoPrincipal.Distancia, 50);
            Item("flecha", flecha, AcaoPrincipal.Nenhuma, 0); Item("virote", virote, AcaoPrincipal.Nenhuma, 0);
            Item("bala_canhao", bala, AcaoPrincipal.Nenhuma, 0); Item("canhao", canhao, AcaoPrincipal.Nenhuma, 0);
            Receita("espada_sucata", 1, new[] { new Ingrediente("peca_motor", 3), new Ingrediente("corda", 2) });
            Receita("arco", 1, new[] { new Ingrediente("tabua", 4), new Ingrediente("corda", 3) });
            Receita("besta", 1, new[] { new Ingrediente("tabua", 6), new Ingrediente("peca_motor", 6), new Ingrediente("corda", 4) }); // M6-02
            Receita("flecha", 5, new[] { new Ingrediente("tabua", 2), new Ingrediente("pedra", 1) });
            Receita("virote", 5, new[] { new Ingrediente("tabua", 1), new Ingrediente("peca_motor", 1) });
            Receita("bala_canhao", 3, new[] { new Ingrediente("peca_motor", 2), new Ingrediente("pedra", 2) });
            // Fora de Resources/Receitas: só o botão de depuração tem acesso à receita de teste.
            config.receitaCanhaoTeste = Receita("canhao", 1, new[] { new Ingrediente("tabua", 8), new Ingrediente("peca_motor", 6), new Ingrediente("corda", 4) }, true);
            EditorUtility.SetDirty(config);
            AtualizarIcones();
            AssetDatabase.SaveAssets();
            Debug.Log("[E6] Montagem pronta. No Play/APK JOGO_TESTE: DEPURAR > Dar kit de combate E6 > Fabricar canhão E6 > Alvo a 40 m E6. Compilar e testar antes do aceite.");
        }

        private static T Asset<T>(string caminho, out bool novo) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(caminho); novo = asset == null;
            if (novo) { asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, caminho); }
            return asset;
        }
        private static GameObject Modelo(string nome, Transform pai = null)
        {
            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(Modelos + nome + ".fbx");
            if (modelo == null) throw new InvalidOperationException("FBX não importado: " + nome);
            var copia = Object.Instantiate(modelo, pai, false); copia.name = nome;
            foreach (var renderer in copia.GetComponentsInChildren<Renderer>(true))
            {
                var materiais = renderer.sharedMaterials;
                for (int i = 0; i < materiais.Length; i++) materiais[i] = material;
                renderer.sharedMaterials = materiais;
            }
            return copia;
        }
        private static GameObject Salvar(GameObject objeto, string caminho)
        {
            try { return PrefabUtility.SaveAsPrefabAsset(objeto, caminho) ?? throw new InvalidOperationException("Não salvou: " + caminho); }
            finally { Object.DestroyImmediate(objeto); }
        }
        private static GameObject Visual(string nome, string id) => Salvar(Modelo(nome), Pasta + "Visuais/" + id + ".prefab");
        private static Projetil Projetil(GameObject visual, string id)
        {
            var raiz = new GameObject(id);
            Object.Instantiate(visual, raiz.transform, false);
            raiz.AddComponent<Projetil>();
            return Salvar(raiz, Pasta + "Projeteis/" + id + ".prefab").GetComponent<Projetil>();
        }
        private static GameObject Canhao()
        {
            var raiz = new GameObject("Canhao"); Modelo("CanhaoBase", raiz.transform);
            var articulacao = new GameObject("Articulacao").transform;
            articulacao.SetParent(raiz.transform, false); articulacao.localPosition = new Vector3(0f, .43f, 0f);
            Modelo("CanhaoTubo", articulacao);
            var cano = new GameObject("Cano").transform; cano.SetParent(articulacao, false); cano.localPosition = new Vector3(0f, 0f, .73f);
            var colisor = raiz.AddComponent<BoxCollider>(); colisor.center = new Vector3(0f, .3f, .1f); colisor.size = new Vector3(.9f, .6f, 1.25f);
            var componente = raiz.AddComponent<CanhaoJangada>();
            var so = new SerializedObject(componente);
            so.FindProperty("articulacao").objectReferenceValue = articulacao; so.FindProperty("cano").objectReferenceValue = cano;
            so.ApplyModifiedPropertiesWithoutUndo();
            return Salvar(raiz, Recursos + "Modelos/Estacoes/canhao.prefab");
        }
        private static GameObject Alvo()
        {
            var raiz = Modelo("AlvoTreino");
            raiz.AddComponent<SphereCollider>().radius = .85f;
            raiz.AddComponent<Vida>(); raiz.AddComponent<AlvoTreino>();
            return Salvar(raiz, Pasta + "AlvoTreino.prefab");
        }
        private static EfeitoImpacto Impacto()
        {
            var raiz = new GameObject("ImpactoCombate");
            var p = raiz.AddComponent<ParticleSystem>(); p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = p.main; main.duration = .16f; main.loop = false; main.playOnAwake = false;
            main.startLifetime = .22f; main.startSpeed = 1.2f; main.startSize = .035f;
            main.startColor = new Color(1f, .75f, .4f); main.maxParticles = 8;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emissao = p.emission; emissao.rateOverTime = 0; emissao.SetBursts(new[] { new ParticleSystem.Burst(0f, 6) });
            var forma = p.shape; forma.shapeType = ParticleSystemShapeType.Sphere; forma.radius = .04f;
            var desenho = p.GetComponent<ParticleSystemRenderer>();
            desenho.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Recursos + "Efeitos/RastroTubarao.mat");
            if (desenho.sharedMaterial == null) throw new InvalidOperationException("Execute MontarPersonagens antes de MontarCombate: falta RastroTubarao.mat.");
            desenho.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var efeito = raiz.AddComponent<EfeitoImpacto>(); var so = new SerializedObject(efeito);
            so.FindProperty("particulas").objectReferenceValue = p; so.ApplyModifiedPropertiesWithoutUndo();
            return Salvar(raiz, Pasta + "Impacto.prefab").GetComponent<EfeitoImpacto>();
        }
        private static EventoAudio Audio(string id) => Asset<EventoAudio>(Recursos + "Audio/" + id + ".asset", out _);
        private static ArmaDefinicao Definicao(string id, TipoArma tipo, float dano, TipoDano tipoDano, float alcance, float cadencia, float cone, string municao, Projetil prefab)
        {
            var d = Asset<ArmaDefinicao>(Pasta + "Armas/" + id + ".asset", out bool novo);
            if (novo)
            {
                d.itemId = id; d.tipo = tipo; d.dano = dano; d.tipoDano = tipoDano; d.alcance = alcance;
                d.cadencia = cadencia; d.coneGolpe = cone; d.municao = municao;
                d.velocidade = id == "besta" ? 45f : 30f;
            }
            d.prefabProjetil = prefab;
            d.audioDisparo = Audio(tipo == TipoArma.Canhao ? "canhao_tiro" : "flecha_tiro");
            d.audioAcerto = Audio(tipo == TipoArma.CorpoACorpo ? "golpe_acerto" : tipo == TipoArma.Canhao ? "canhao_impacto" : "flecha_acerto");
            d.audioErro = Audio("golpe_erro"); EditorUtility.SetDirty(d); return d;
        }
        private static string ChaveDoItem(string id) => "item." + id;

        private static void Item(string id, GameObject visual, AcaoPrincipal acao, int ordem)
        {
            var item = Asset<ItemDefinicao>(Recursos + "Itens/" + id + ".asset", out bool novo);
            if (novo)
            {
                item.id = id; item.versaoDados = 2;
                item.acaoPrincipal = acao; item.equipavel = acao != AcaoPrincipal.Nenhuma; item.ordemBarra = ordem;
                item.categoria = id == "canhao" ? CategoriaItem.Estacao : item.equipavel ? CategoriaItem.Ferramenta : CategoriaItem.Material;
                item.forma = id == "canhao" ? FormaItem.Estacao : FormaItem.Lanca;
                item.pilhaMaxima = item.equipavel || id == "canhao" ? 1 : 99;
            }
            item.nome = Textos.T(ChaveDoItem(id)); // o nome é o TEXTO da tabela, não a chave
            item.prefabVisual = visual; EditorUtility.SetDirty(item);
        }
        private static ReceitaDefinicao Receita(string id, int quantidade, Ingrediente[] ingredientes, bool teste = false)
        {
            var r = Asset<ReceitaDefinicao>((teste ? Pasta : Recursos + "Receitas/") + "receita_" + id + ".asset", out bool novo);
            if (novo) { r.resultado = id; r.quantidade = quantidade; r.ingredientes = ingredientes; r.ordem = 50; EditorUtility.SetDirty(r); }
            return r;
        }
        private static void AtualizarIcones()
        {
            var tema = AssetDatabase.LoadAssetAtPath<TemaUI>(Recursos + "TemaUI.asset");
            if (tema == null) throw new InvalidOperationException("Falta Resources/TemaUI.asset.");
            var lista = new List<Sprite>(tema.icones ?? Array.Empty<Sprite>());
            foreach (string id in new[] { "espada_sucata", "arco", "besta", "flecha", "virote", "bala_canhao", "canhao" })
            {
                // A7d: o ícone em silhueta do RenderizarIcones (UI/Icones/Itens) vale mais que o render colorido do Blender.
                string caminho = RenderizarIcones.CaminhoIcone(id);
                if (AssetImporter.GetAtPath(caminho) == null) caminho = Pasta + "Icones/ic_" + id + ".png";
                var importador = AssetImporter.GetAtPath(caminho) as TextureImporter;
                if (importador == null) throw new FileNotFoundException("Falta ícone gerado no Blender: " + caminho);
                // Também quando o PNG novo existe mas ainda não foi importado como sprite (geração interrompida).
                if (caminho.StartsWith(Pasta, StringComparison.Ordinal) || importador.textureType != TextureImporterType.Sprite)
                {
                    importador.textureType = TextureImporterType.Sprite; importador.spriteImportMode = SpriteImportMode.Single;
                    importador.alphaIsTransparency = true; importador.mipmapEnabled = false; importador.SaveAndReimport();
                }
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(caminho)
                    ?? throw new InvalidOperationException("Ícone sem sprite depois da importação: " + caminho);
                lista.RemoveAll(s => s != null && s.name == sprite.name); lista.Add(sprite);
                var item = AssetDatabase.LoadAssetAtPath<ItemDefinicao>(Recursos + "Itens/" + id + ".asset");
                item.icone = sprite; EditorUtility.SetDirty(item);
            }
            tema.icones = lista.ToArray(); EditorUtility.SetDirty(tema);
        }
    }
}
