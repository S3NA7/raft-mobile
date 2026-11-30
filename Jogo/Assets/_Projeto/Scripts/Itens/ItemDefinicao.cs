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
        // Compatibilidade dos assets antigos e dos modelos de reserva. Retirar somente após migrar todos.
        public FormaItem forma;
        public int versaoDados;
        public CategoriaItem categoria;
        [Min(1)] public int pilhaMaxima = 99;
        public bool equipavel;
        public bool sempreDisponivel;
        [Tooltip("Peça de puzzle ou da campanha: vai para a bolsa à parte, que não tem limite (V1-03).")]
        public bool itemChave;
        [Tooltip("Usos até quebrar (V1-03). 0 = não gasta."), Min(0)]
        public int usosAteQuebrar;
        public int ordemBarra;
        public AcaoPrincipal acaoPrincipal;
        public EfeitoItem[] efeitos = System.Array.Empty<EfeitoItem>();
        public GameObject prefabVisual;
        public Sprite icone;

        [Tooltip("Quanto recupera de fome ao usar (0 = não é comida).")]
        public float fome;

        [Tooltip("Quanto recupera de sede ao usar (0 = não é bebida).")]
        public float sede;

        [Tooltip("Item que sobra depois de usar (ex.: o copo de água vira copo vazio).")]
        public string sobraAoUsar;

        public bool Consumivel
        {
            get
            {
                if (efeitos != null && efeitos.Length > 0)
                { foreach (var efeito in efeitos) if (efeito != null && efeito.ConsomeItem) return true; return false; }
                return fome > 0f || sede > 0f;
            }
        }
    }
}
