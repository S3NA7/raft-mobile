using UnityEngine;

namespace Jogo.Itens
{
    /// <summary>Formato do modelo 3D simples usado quando o item aparece no mundo.</summary>
    // Novos formatos sempre no FIM da lista (os assets guardam o número da posição).
    public enum FormaItem { Tabua, Folha, Plastico, Barril, Batata, Corda, Copo, Lanca, Pedra, PecaMotor, Estacao, Vara, Peixe, Carne, Coco }

    /// <summary>Um tipo de item (tábua, plástico, copo...). Fica em Resources/Itens.</summary>
    [CreateAssetMenu(fileName = "Item", menuName = "Jogo/Item")]
    public class ItemDefinicao : ScriptableObject
    {
        [Tooltip("Identificador estável, usado no save. Não mude depois de lançar.")]
        public string id;
        public string nome;
        public Color cor = Color.white;
        public FormaItem forma;

        [Tooltip("Quanto recupera de fome ao usar (0 = não é comida).")]
        public float fome;

        [Tooltip("Quanto recupera de sede ao usar (0 = não é bebida).")]
        public float sede;

        [Tooltip("Item que sobra depois de usar (ex.: o copo de água vira copo vazio).")]
        public string sobraAoUsar;

        public bool Consumivel => fome > 0f || sede > 0f;
    }
}
