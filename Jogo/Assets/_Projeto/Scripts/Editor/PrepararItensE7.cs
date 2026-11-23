using Jogo.Itens;
using UnityEditor;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// E7 (GDD 13): cria o item kit_reviver (pilha 3, efeito Reviver 50%) em Resources/Itens.
    /// A pistola sinalizadora e o cartucho são criados pela E5 (baú da Savana).
    /// </summary>
    public static class PrepararItensE7
    {
        private const string Caminho = "Assets/_Projeto/Resources/Itens/kit_reviver.asset";

        [MenuItem("Jogo/Preparar itens da E7 (kit de reviver)", priority = 49)]
        public static void Preparar()
        {
            var item = AssetDatabase.LoadAssetAtPath<ItemDefinicao>(Caminho);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemDefinicao>();
                AssetDatabase.CreateAsset(item, Caminho);
            }
            item.id = "kit_reviver";
            item.nome = "Kit de reviver";
            item.cor = new Color(0.86f, 0.25f, 0.22f);
            item.categoria = CategoriaItem.Equipamento;
            item.pilhaMaxima = 3;
            item.equipavel = false;
            item.acaoPrincipal = AcaoPrincipal.Nenhuma;
            item.versaoDados = 2;
            if (item.efeitos == null || item.efeitos.Length == 0 || !(item.efeitos[0] is EfeitoReviver))
            {
                var efeito = ScriptableObject.CreateInstance<EfeitoReviver>();
                efeito.fracaoVida = 0.5f;
                efeito.name = "Efeito kit_reviver";
                AssetDatabase.AddObjectToAsset(efeito, item);
                item.efeitos = new EfeitoItem[] { efeito };
            }
            if (item.icone == null) item.icone = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Projeto/UI/Icones/ic_kit_reviver.png");
            EditorUtility.SetDirty(item);
            AssetDatabase.SaveAssets();
            Debug.Log("[PrepararItensE7] kit_reviver pronto (pilha 3, reviver 50%).");
        }
    }
}
