using System;
using UnityEngine;

namespace Jogo.Itens
{
    [Serializable]
    public struct Ingrediente
    {
        public string id;
        public int quantidade;

        public Ingrediente(string id, int quantidade)
        {
            this.id = id;
            this.quantidade = quantidade;
        }
    }

    /// <summary>Uma receita da mochila. Fica em Resources/Receitas.</summary>
    [CreateAssetMenu(fileName = "Receita", menuName = "Jogo/Receita")]
    public class ReceitaDefinicao : ScriptableObject
    {
        [Tooltip("Id do item que a receita produz.")]
        public string resultado;
        public int quantidade = 1;
        public Ingrediente[] ingredientes = new Ingrediente[0];

        [Tooltip("Posição na lista da mochila (menor aparece primeiro).")]
        public int ordem;
        [Tooltip("E5: só aparece e só fabrica depois de aprender o blueprint (EstadoJogo.receitasConhecidas).")]
        public bool precisaBlueprint;
    }
}
