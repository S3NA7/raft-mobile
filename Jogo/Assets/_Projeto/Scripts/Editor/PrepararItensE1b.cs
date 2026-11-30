using System;
using Jogo.Core;
using Jogo.Itens;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Object = UnityEngine.Object;
namespace Jogo.Ferramentas
{
    /// <summary>Gera o prefab da âncora no editor e persiste os dados v2. Nunca monta modelo no celular.</summary>
    public sealed class PrepararItensE1b : IPreprocessBuildWithReport
    {
        private const string Raiz = "Assets/_Projeto/Resources/";
        private const string PrefabAncora = Raiz + "Modelos/Estacoes/ancora.prefab";
        public int callbackOrder => -100;
        public void OnPreprocessBuild(BuildReport relatorio)
        {
            Preparar();
            string vazio = ItemComEfeitoVazio();
            if (vazio != null)
                throw new BuildFailedException($"[E1b] O item '{vazio}' ficou com um efeito vazio: no celular, ele não faria nada.");
        }

        /// <summary>
        /// Id do primeiro item cujo asset tem um efeito vazio (null = todos certos). Em 30/11/2026, o alforje foi para os
        /// APKs sem o efeito que aumenta a mochila. No editor funcionava, porque o item ainda vinha do código.
        /// </summary>
        public static string ItemComEfeitoVazio()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:ItemDefinicao", new[] { Raiz + "Itens" }))
            {
                var item = AssetDatabase.LoadAssetAtPath<ItemDefinicao>(AssetDatabase.GUIDToAssetPath(guid));
                if (item == null || item.efeitos == null) continue;
                foreach (var efeito in item.efeitos) if (efeito == null) return item.id;
            }
            return null;
        }

        [MenuItem("Jogo/Preparar itens e âncora (E1b)", priority = 48)]
        public static void Preparar()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabAncora) == null) GerarAncora();
            var padroes = BancoItens.CriarItensPadrao();
            foreach (var padrao in padroes)
            {
                string caminho = Raiz + "Itens/" + padrao.id + ".asset";
                var item = AssetDatabase.LoadAssetAtPath<ItemDefinicao>(caminho);
                if (item == null) { item = padrao; AssetDatabase.CreateAsset(item, caminho); }
                else Object.DestroyImmediate(padrao);
                Migrar(item);
            }
            // Inclui assets autorais que não constam nos padrões.
            foreach (var guid in AssetDatabase.FindAssets("t:ItemDefinicao", new[] { Raiz + "Itens" }))
                Migrar(AssetDatabase.LoadAssetAtPath<ItemDefinicao>(AssetDatabase.GUIDToAssetPath(guid)));
            string caminhoReceita = Raiz + "Receitas/receita_ancora.asset";
            if (AssetDatabase.LoadAssetAtPath<ReceitaDefinicao>(caminhoReceita) == null)
            {
                var b = Balanceamento.Atual;
                var receita = ScriptableObject.CreateInstance<ReceitaDefinicao>();
                receita.resultado = "ancora"; receita.quantidade = 1; receita.ordem = 11;
                receita.ingredientes = new[] { new Ingrediente("tabua", b.ancoraTabuas), new Ingrediente("corda", b.ancoraCordas), new Ingrediente("plastico", b.ancoraPlasticos) };
                AssetDatabase.CreateAsset(receita, caminhoReceita);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[E1b] Itens v2, receita e prefab da âncora preparados.");
        }
        private static void Migrar(ItemDefinicao item)
        {
            MigracaoItemV2.Aplicar(item);
            // Também nos itens que já nascem no formato novo: um efeito fora do arquivo vira vazio ao salvar.
            if (item.efeitos != null)
                foreach (var efeito in item.efeitos)
                {
                    if (efeito == null || AssetDatabase.Contains(efeito)) continue;
                    efeito.name = "Efeito " + item.id;
                    AssetDatabase.AddObjectToAsset(efeito, item);
                }
            if (item.icone == null) item.icone = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Projeto/UI/Icones/ic_" + item.id + ".png");
            // Os visuais atuais continuam por ID: não substitui variantes (barril/caixote).
            if (item.id == "ancora") item.prefabVisual = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabAncora);
            EditorUtility.SetDirty(item);
        }
        private static void GerarAncora()
        {
            var raiz = new GameObject("Estacao ancora");
            try
            {
                // Âncora improvisada: balde com pedras, corda enrolada e apoio de madeira na borda.
                Peca(raiz.transform, "Pecas/balde", new Vector3(0f, 0.05f, 0.38f), Vector3.one * 0.8f, Vector3.zero);
                Peca(raiz.transform, "Ilha/pedra_areia_a", new Vector3(-0.13f, 0.29f, 0.36f), Vector3.one * 0.22f, new Vector3(0f, 25f, 0f));
                Peca(raiz.transform, "Ilha/pedra_areia_b", new Vector3(0.12f, 0.34f, 0.4f), Vector3.one * 0.18f, new Vector3(0f, -25f, 0f));
                Peca(raiz.transform, "Itens/corda", new Vector3(0.33f, 0.12f, -0.05f), Vector3.one * 0.6f, Vector3.zero);
                Peca(raiz.transform, "Pecas/remo", new Vector3(-0.32f, 0.12f, 0.1f), Vector3.one * 0.45f, new Vector3(0f, 0f, 82f));
                foreach (var c in raiz.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                var caixa = raiz.AddComponent<BoxCollider>();
                caixa.center = new Vector3(0f, 0.3f, 0.2f); caixa.size = new Vector3(1.1f, 0.6f, 1f);
                if (PrefabUtility.SaveAsPrefabAsset(raiz, PrefabAncora) == null) throw new InvalidOperationException("Não foi possível salvar o prefab da âncora.");
            }
            finally { Object.DestroyImmediate(raiz); }
        }
        private static void Peca(Transform pai, string caminho, Vector3 posicao, Vector3 escala, Vector3 giro)
        {
            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(Raiz + "Modelos/" + caminho + ".prefab");
            if (modelo == null) throw new InvalidOperationException("Falta a peça da âncora: " + caminho);
            var objeto = (GameObject)PrefabUtility.InstantiatePrefab(modelo, pai);
            objeto.transform.localPosition = posicao; objeto.transform.localScale = escala;
            objeto.transform.localRotation = Quaternion.Euler(giro);
        }
    }
}
