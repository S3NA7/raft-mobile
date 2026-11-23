using UnityEngine;

namespace Jogo.Mundo.Pirata
{
    /// <summary>
    /// Avança suavemente a fase de ondulação (<c>_OndulacaoFase</c>) no material compartilhado das algas
    /// submersas (<c>Jogo/Toon</c> com <c>_ONDULAR</c>), dando balanço orgânico com 1 único <c>SetFloat</c>
    /// por quadro e zero alocação de memória.
    /// </summary>
    public class OndulacaoAlgasPirata : MonoBehaviour
    {
        [SerializeField] private Material materialAlgas;
        [SerializeField] private float velocidadeFase = 1.65f;

        private static readonly int IdFase = Shader.PropertyToID("_OndulacaoFase");
        private float fase;

        private void Update()
        {
            if (materialAlgas == null) return;
            fase += Time.deltaTime * velocidadeFase;
            if (fase > 628.3185f) fase -= 628.3185f;
            materialAlgas.SetFloat(IdFase, fase);
        }
    }
}
